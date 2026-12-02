using System;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Newtonsoft.Json;

namespace kli.Localize.Generator.Internal.Helper
{
    internal static class DiagnosticsExtensions
    {
        public static void ReportInvalidFileFormat(this Action<Diagnostic> reporter, string filePath, JsonReaderException ex)
        {
            reporter.Report(1, ex.Message, filePath, 
                new LinePosition(ex.LineNumber-1, ex.LinePosition), DiagnosticSeverity.Error);
        }
        
        public static void ReportMissingNeutralCulture(Action<Diagnostic> reporter, AdditionalText additionalText) 
            => reporter.Report(4, $"Localize element is missing NeutralCulture attribute for files: \"{Path.GetFileName(additionalText.Path)}\".");


        public static void ReportInvalidKey(this Action<Diagnostic> reporter, string filePath, JsonTextReader reader)
        {
            var message = $"Json property key must be a valid C# identifier: '{reader.Value}'";
            reporter.Report(2, message, filePath, 
                new LinePosition(reader.LineNumber-1, reader.LinePosition), DiagnosticSeverity.Warning);
        } 
        
        public static void ReportInvalidTokenType(this Action<Diagnostic> reporter, string filePath, JsonTextReader reader)
        {
            var message = $"Json property value must be an object or a string: '{reader.TokenType} - {reader.Value} ({reader.ValueType})'";
            reporter.Report(3, message, filePath,
                new LinePosition(reader.LineNumber-1, reader.LinePosition), DiagnosticSeverity.Warning);
        }

        public static void ReportMissingCultureSuffix(this Action<Diagnostic> reporter, string filePath)
            => reporter.Report(5,
                $"The file name of \"{Path.GetFileName(filePath)}\" has no culture suffix; name it like \"{Path.GetFileNameWithoutExtension(filePath)}_de{Path.GetExtension(filePath)}\". No code was generated for it.",
                filePath, new LinePosition(0, 0), DiagnosticSeverity.Error);

        public static void ReportMissingNeutralCultureFile(this Action<Diagnostic> reporter, string filePath, string neutralCulture)
            => reporter.Report(6,
                $"There is no file for the neutral culture '{neutralCulture}' next to \"{Path.GetFileName(filePath)}\" (expected \"{PathHelper.FileNameWithoutCulture(filePath)}_{neutralCulture}{Path.GetExtension(filePath)}\"). No code was generated for it.",
                filePath, new LinePosition(0, 0), DiagnosticSeverity.Error);

        public static void ReportDuplicateKey(this Action<Diagnostic> reporter, string filePath, JsonTextReader reader, string key)
            => reporter.Report(7, $"Json property key '{key}' is defined more than once; the last value is used", filePath,
                new LinePosition(reader.LineNumber - 1, reader.LinePosition), DiagnosticSeverity.Warning);

        public static void ReportReservedKey(this Action<Diagnostic> reporter, string filePath, string key, string className)
            => reporter.Report(8,
                $"Json property key '{key}' collides with a member of the generated class '{className}'; no property was generated, use GetString(\"{key}\") instead",
                filePath, new LinePosition(0, 0), DiagnosticSeverity.Warning);

        private static void Report(this Action<Diagnostic> reporter, int id, string message)
        {
            var diagnostic = Diagnostic.Create(new DiagnosticDescriptor($"SGL000{id}", "kli.Localize.Generator",
                message, "Source Generators",
                DiagnosticSeverity.Error, true), Location.None);
            reporter(diagnostic);
        }
        private static void Report(this Action<Diagnostic> reporter, int id, string message,
            string filePath, LinePosition linePosition, DiagnosticSeverity severity)
        {
            var diagnostic = Diagnostic.Create(
                new DiagnosticDescriptor($"SGL000{id}", "kli.Localize.Generator", message, "Source Generators", severity, true),
                Location.Create(filePath, new TextSpan(), new LinePositionSpan(linePosition, linePosition)));
            reporter(diagnostic);
        }
    }
}