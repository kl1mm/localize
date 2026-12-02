using System;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace kli.Localize.Generator.Internal.Helper
{
    internal class NamesResolver(
        AdditionalText originFile,
        string fallBackRootNamespace,
        AnalyzerConfigOptionsProvider optionsProvider)
    {
        public const string MetaDataNeutralCulture = "NeutralCulture";
        public const string MetaDataClassName = "ClassName";
        public const string MetaDataNamespaceName = "NamespaceName";        
        public const string PropertyRootNamespace = "rootnamespace";
        public const string PropertyProjectDir = "projectdir";
        public const string LocalizePropertyName = "Localize";
        public const string LocalizeGroupName = "LocalizeFile";

        public string ResolveNeutralCulture()
        {
            optionsProvider.GetOptions(originFile)
                .TryGetValue($"build_metadata.{LocalizePropertyName}.{MetaDataNeutralCulture}", out var neutralCulture);
            return neutralCulture; 
        }
        public string ResolveGeneratedClassName()
        {
            if (optionsProvider.GetOptions(originFile).TryGetValue($"build_metadata.{LocalizePropertyName}.{MetaDataClassName}", out var className) && !string.IsNullOrWhiteSpace(className))
                return className;
            return IdentifierHelper.ToIdentifier(PathHelper.FileNameWithoutCulture(originFile.Path));
        }

        public string ResolveFileName() => Path.GetFileName(originFile.Path);

        /// <summary>Namespace and class name keep the hint name unique for equally named files in different folders.</summary>
        public string ResolveGeneratedFileName()
            => $"{this.ResolveNamespace()}.{this.ResolveGeneratedClassName()}.g.cs".Replace("@", string.Empty);

        public string ResolveNamespace()
        {
            if (optionsProvider.GetOptions(originFile).TryGetValue($"build_metadata.{LocalizePropertyName}.{MetaDataNamespaceName}", out var namespaceName) 
                && !string.IsNullOrWhiteSpace(namespaceName))
                return namespaceName;

            if (!optionsProvider.GlobalOptions.TryGetValue($"build_property.{PropertyRootNamespace}", out var rootNamespace))
                rootNamespace = fallBackRootNamespace;

            if (optionsProvider.GlobalOptions.TryGetValue($"build_property.{PropertyProjectDir}", out var projectDir))
            {
                var fromPath = this.EnsurePathEndsWithDirectorySeparator(projectDir);
                var toPath = this.EnsurePathEndsWithDirectorySeparator(Path.GetDirectoryName(originFile.Path));
                var relativePath = this.GetRelativePath(fromPath, toPath);
                var folders = relativePath.Split([Path.DirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                // files outside of the project directory get the root namespace
                if (folders.Length == 0 || Array.Exists(folders, static folder => folder == ".."))
                    return rootNamespace;

                return $"{rootNamespace}.{string.Join(".", Array.ConvertAll(folders, IdentifierHelper.ToNamespace))}";
            }

            return rootNamespace;
        }

        private string GetRelativePath(string fromPath, string toPath)
        {
            var relativeUri = new Uri(fromPath).MakeRelativeUri(new(toPath));
            return Uri.UnescapeDataString(relativeUri.ToString())
                .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        }

        private string EnsurePathEndsWithDirectorySeparator(string path) 
            => path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }
}
