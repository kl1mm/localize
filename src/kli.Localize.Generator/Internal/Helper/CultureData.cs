using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace kli.Localize.Generator.Internal.Helper
{
    internal class CultureData
    {
        public const string InvariantKeyName = "invariant";
        
        public string Key { get; private set; }
        public string NormalizedKey { get; private set; }
        public TranslationData Translations { get; private set; }

        private CultureData() { }

        public static IReadOnlyList<CultureData> Initialize(string neutralCulture, IReadOnlyList<AdditionalText> additionalTexts, ITranslationReader translationReader)
        {
            return additionalTexts.Select(at => ResolveCulture(neutralCulture, at, translationReader)).ToList();
        }
        
        private static CultureData ResolveCulture(string neutralCulture, AdditionalText additionalText, ITranslationReader translationReader)
        {
            var cultureId = GetCultureId(additionalText.Path);

            if (string.Equals(cultureId, neutralCulture, StringComparison.OrdinalIgnoreCase))
                cultureId = InvariantKeyName;

            return new()
            {
                Key = cultureId,
                NormalizedKey = NormalizeCultureIdentifier(cultureId),
                Translations = translationReader.Read(additionalText)
            };
        }

        /// <summary>The culture suffix of the file name, e.g. <c>de-DE</c> for <c>Texts_de-DE.json</c>.</summary>
        public static string GetCultureId(string path)
        {
            var fileName = Path.GetFileNameWithoutExtension(path);
            return fileName.Substring(fileName.LastIndexOf('_') + 1);
        }

        /// <summary>Field name for the culture; escapes keywords such as <c>is</c> (Icelandic) or <c>as</c> (Assamese).</summary>
        private static string NormalizeCultureIdentifier(string cultureId)
            => IdentifierHelper.ToIdentifier(cultureId.ToLowerInvariant().Replace('-', '_'));
    }
}
