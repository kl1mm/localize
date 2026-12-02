using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using kli.Localize.Generator.Internal;
using kli.Localize.Generator.Internal.Helper;
using kli.Localize.Generator.Internal.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace kli.Localize.Generator
{
    [Generator(LanguageNames.CSharp)]
    public class LocalizeCodeGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext ctx)
        {
            // #if DEBUG
            //             if (!System.Diagnostics.Debugger.IsAttached)
            //                 System.Diagnostics.Debugger.Launch();
            // #endif
            var assemblyNameProvider = ctx.CompilationProvider.Select(static (c, _) => c.AssemblyName);
            var configOptionsProvider = ctx.AnalyzerConfigOptionsProvider;
            var additionalTextsWithOptionsAndAssemblyName =
                ctx.AdditionalTextsProvider
                    .Where(static at => Path.GetExtension(at.Path) == ".json")
                    .Combine(configOptionsProvider)
                    .Where(static pair =>
                    {
                        var additionalText = pair.Left;
                        var options = pair.Right;
                        var isLocalizeFile = options.GetOptions(additionalText)
                            .TryGetValue($"build_metadata.AdditionalFiles.{NamesResolver.LocalizeGroupName}",
                                out var localizeFileMetaData) && localizeFileMetaData == "true";
                        return isLocalizeFile;
                    })
                    .Select(static (pair, _) =>
                    {
                        var additionalText = pair.Left;
                        var options = pair.Right;
                        var hasNeutralCulture = options.GetOptions(additionalText)
                            .TryGetValue($"build_metadata.{NamesResolver.LocalizePropertyName}.{NamesResolver.MetaDataNeutralCulture}",
                                out var neutralCulture);
                        ;
                        return (additionalText: pair.Left, hasNeutralCulture: hasNeutralCulture && !string.IsNullOrWhiteSpace(neutralCulture));
                    })
                    .Collect()
                    .Combine(configOptionsProvider)
                    .Combine(assemblyNameProvider);

            ctx.RegisterSourceOutput(additionalTextsWithOptionsAndAssemblyName, static (spc, pipeline) =>
            {
                var assemblyName = pipeline.Right;
                var optionsProvider = pipeline.Left.Right;
                var files = pipeline.Left.Left;

                foreach (var file in files.Where(static f => !PathHelper.TryGetFileNameWithoutCulture(f.additionalText.Path, out _)))
                    DiagnosticsExtensions.ReportMissingCultureSuffix(spc.ReportDiagnostic, file.additionalText.Path);

                // one class per folder and file name; equally named files in different folders stay separate
                var localizations = files
                    .Where(static f => PathHelper.TryGetFileNameWithoutCulture(f.additionalText.Path, out _))
                    .GroupBy(static f => PathHelper.GroupKey(f.additionalText.Path), StringComparer.OrdinalIgnoreCase);

                foreach (var additionalTexts in localizations)
                {
                    spc.CancellationToken.ThrowIfCancellationRequested();

                    var firstFile = additionalTexts.First().additionalText;
                    if (!additionalTexts.First().hasNeutralCulture)
                    {
                        DiagnosticsExtensions.ReportMissingNeutralCulture(spc.ReportDiagnostic, firstFile);
                        continue;
                    }

                    var namesResolver = new NamesResolver(firstFile, assemblyName, optionsProvider);
                    var neutralCulture = namesResolver.ResolveNeutralCulture();
                    if (!additionalTexts.Any(f => string.Equals(CultureData.GetCultureId(f.additionalText.Path), neutralCulture, StringComparison.OrdinalIgnoreCase)))
                    {
                        DiagnosticsExtensions.ReportMissingNeutralCultureFile(spc.ReportDiagnostic, firstFile.Path, neutralCulture);
                        continue;
                    }

                    var codeGenerator = new LocalizeCodeGeneratorCore(spc.ReportDiagnostic);
                    var translationReader = new JsonTranslationReader(spc.ReportDiagnostic);
                    var generatorData = new GeneratorDataBuilder(additionalTexts.Select(t => t.additionalText).ToList(), namesResolver, translationReader).Build();
                    spc.AddSource(generatorData.GeneratedFileName, codeGenerator.CreateClass(generatorData));
                }
            });
        }
    }
}
