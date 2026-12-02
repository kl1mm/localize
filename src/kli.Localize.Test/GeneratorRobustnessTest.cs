#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using System.Threading;
using kli.Localize.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Shouldly;
using Xunit;

namespace kli.Localize.Test;

/// <summary>
/// Runs the generator on in-memory json files and compiles (partly executes) the generated code.
/// </summary>
public class GeneratorRobustnessTest
{
    private static readonly string ProjectDir = Path.Combine(Path.GetTempPath(), "LocalizeProject");
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    [Fact]
    public void FileWithoutCultureSuffixReportsError()
    {
        var result = Run(("Texts.json", """{ "Hello": "Hallo" }"""));

        result.GeneratorException.ShouldBeNull();
        result.DiagnosticIds.ShouldBe(["SGL0005"]);
    }

    [Fact]
    public void MissingNeutralCultureFileReportsError()
    {
        var result = Run(("Texts_en.json", """{ "Hello": "Hello" }"""));

        result.GeneratorException.ShouldBeNull();
        result.DiagnosticIds.ShouldBe(["SGL0006"]);
    }

    [Fact]
    public void DuplicateKeyReportsWarningAndLastValueWins()
    {
        var result = Run(("Texts_de.json", """{ "Hello": "Erster", "Hello": "Letzter" }"""));

        result.GeneratorException.ShouldBeNull();
        result.DiagnosticIds.ShouldBe(["SGL0007"]);
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke("Probe.Texts", "GetString", "Hello").ShouldBe("Letzter");
    }

    [Fact]
    public void EquallyNamedFilesInDifferentFoldersGenerateSeparateClasses()
    {
        var result = Run(
            (Path.Combine("Feature1", "Texts_de.json"), """{ "A": "Eins" }"""),
            (Path.Combine("Feature2", "Texts_de.json"), """{ "B": "Zwei" }"""));

        result.GeneratorException.ShouldBeNull();
        result.DiagnosticIds.ShouldBeEmpty();
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke("Probe.Feature1.Texts", "GetString", "A").ShouldBe("Eins");
        result.Invoke("Probe.Feature2.Texts", "GetString", "B").ShouldBe("Zwei");
    }

    [Theory]
    [InlineData("my-texts", "Texts", "Probe.my_texts.Texts")]
    [InlineData("2024", "Texts", "Probe._2024.Texts")]
    [InlineData("v1.2", "Texts", "Probe.v1._2.Texts")]
    [InlineData("class", "Texts", "Probe.class.Texts")]
    [InlineData("Shared", "my-locale", "Probe.Shared.my_locale")]
    [InlineData("Shared", "1st", "Probe.Shared._1st")]
    public void FolderAndFileNamesBecomeValidIdentifiers(string folder, string fileName, string expectedType)
    {
        var result = Run((Path.Combine(folder, $"{fileName}_de.json"), """{ "Hello": "Hallo" }"""));

        result.DiagnosticIds.ShouldBeEmpty();
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke(expectedType, "GetString", "Hello").ShouldBe("Hallo");
    }

    [Fact]
    public void ValuesAreEscaped()
    {
        var value = "Quote " + '"' + " Backslash " + (char)92 + " Line" + (char)0x2028 + "Separator " + (char)0 + " Tab" + (char)9 + " <xml> & {0}";
        var json = $$"""{ "Text": {{Newtonsoft.Json.JsonConvert.ToString(value)}} }""";

        var result = Run(("Texts_de.json", json));

        result.DiagnosticIds.ShouldBeEmpty();
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke("Probe.Texts", "GetString", "Text").ShouldBe(value);
    }

    [Fact]
    public void KeysCollidingWithGeneratedMembersReportWarning()
    {
        var result = Run(("Texts_de.json", """
            {
                "GetString": "a", "GetAll": "b", "provider": "c", "LocalizationProvider": "d", "Texts": "e",
                "Section": { "Section": "f", "GetString": "g", "Fine": "h" }
            }
            """));

        result.GeneratorException.ShouldBeNull();
        result.DiagnosticIds.ShouldAllBe(id => id == "SGL0008");
        result.DiagnosticIds.Count.ShouldBe(7);
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke("Probe.Texts", "GetString", "GetAll").ShouldBe("b");
        result.Invoke("Probe.Texts", "GetString", "Section::Section").ShouldBe("f");
    }

    [Fact]
    public void CultureNamesThatAreKeywordsCompile()
    {
        // "is" = Icelandic, "as" = Assamese
        var result = Run(
            ("Texts_de.json", """{ "Hello": "Hallo" }"""),
            ("Texts_is.json", """{ "Hello": "Halló" }"""),
            ("Texts_as.json", """{ "Hello": "নমস্কাৰ" }"""));

        result.DiagnosticIds.ShouldBeEmpty();
        result.CompilationErrors.ShouldBeEmpty();
        result.Invoke("Probe.Texts", "GetString", "Hello", new CultureInfo("is-IS")).ShouldBe("Halló");
    }

    [Fact]
    public void GeneratedCodeDoesNotCreateCultureInfos()
    {
        // new CultureInfo("…") throws when the app runs with InvariantGlobalization
        var result = Run(("Texts_de.json", """{ "Hello": "Hallo" }"""), ("Texts_en.json", """{ "Hello": "Hello" }"""));

        result.CompilationErrors.ShouldBeEmpty();
        result.GeneratedSource.ShouldNotContain("new CultureInfo");
    }

    private static GeneratorResult Run(params (string RelativePath, string Json)[] files)
    {
        var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("Probe", [], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var additionalTexts = files
            .Select(f => (AdditionalText)new InMemoryAdditionalText(Path.Combine(ProjectDir, f.RelativePath), f.Json))
            .ToImmutableArray();

        var driver = CSharpGeneratorDriver.Create([new LocalizeCodeGenerator().AsSourceGenerator()], additionalTexts,
                optionsProvider: new TestOptionsProvider(ProjectDir, "Probe", neutralCulture: "de"))
            .RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics, CT);

        return new GeneratorResult(diagnostics, outputCompilation, driver.GetRunResult().Results[0]);
    }

    private sealed record GeneratorResult(ImmutableArray<Diagnostic> Diagnostics, Compilation OutputCompilation, GeneratorRunResult RunResult)
    {
        public Exception? GeneratorException => RunResult.Exception;
        public IReadOnlyList<string> DiagnosticIds => Diagnostics.Select(d => d.Id).ToList();
        public string GeneratedSource => string.Join("\n", RunResult.GeneratedSources.Select(s => s.SourceText.ToString()));

        public IReadOnlyList<Diagnostic> CompilationErrors => OutputCompilation.GetDiagnostics(CT)
            .Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        public object? Invoke(string typeName, string method, string key, CultureInfo? culture = null)
        {
            using var stream = new MemoryStream();
            OutputCompilation.Emit(stream, cancellationToken: CT).Success.ShouldBeTrue();
            stream.Position = 0;
            var loadContext = new AssemblyLoadContext(typeName, isCollectible: true);
            try
            {
                var type = loadContext.LoadFromStream(stream).GetType(typeName, throwOnError: true)!;
                return type.GetMethod(method)!.Invoke(null, [key, culture ?? new CultureInfo("de")]);
            }
            finally
            {
                loadContext.Unload();
            }
        }
    }

    private sealed class InMemoryAdditionalText(string path, string text) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }

    private sealed class TestOptionsProvider(string projectDir, string rootNamespace, string neutralCulture) : AnalyzerConfigOptionsProvider
    {
        private readonly TestOptions global = new(new Dictionary<string, string>
        {
            ["build_property.projectdir"] = projectDir,
            ["build_property.rootnamespace"] = rootNamespace,
        });

        private readonly TestOptions file = new(new Dictionary<string, string>
        {
            ["build_metadata.AdditionalFiles.LocalizeFile"] = "true",
            ["build_metadata.Localize.NeutralCulture"] = neutralCulture,
        });

        public override AnalyzerConfigOptions GlobalOptions => global;
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => global;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => file;
    }

    private sealed class TestOptions(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
    }
}
