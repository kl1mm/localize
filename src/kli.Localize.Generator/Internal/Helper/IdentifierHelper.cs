using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace kli.Localize.Generator.Internal.Helper;

/// <summary>Turns file and folder names into valid C# identifiers.</summary>
internal static class IdentifierHelper
{
    /// <summary>
    /// Replaces invalid characters with '_', prefixes a leading digit with '_' and escapes keywords with '@',
    /// e.g. <c>my-texts</c> → <c>my_texts</c>, <c>2024</c> → <c>_2024</c>, <c>class</c> → <c>@class</c>.
    /// </summary>
    internal static string ToIdentifier(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "_";

        var builder = new StringBuilder(name.Length + 1);
        if (!SyntaxFacts.IsIdentifierStartCharacter(name[0]))
            builder.Append('_');

        foreach (var c in name)
            builder.Append(SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_');

        var identifier = builder.ToString();
        return IsKeyword(identifier) ? $"@{identifier}" : identifier;
    }

    /// <summary>Converts every dot-separated part of a (sub-)namespace into a valid identifier.</summary>
    internal static string ToNamespace(string name)
        => string.Join(".", name.Split('.').Where(static part => part.Length > 0).Select(ToIdentifier));

    private static bool IsKeyword(string identifier)
        => SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None
           || SyntaxFacts.GetContextualKeywordKind(identifier) != SyntaxKind.None;
}
