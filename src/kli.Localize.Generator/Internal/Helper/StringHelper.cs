namespace kli.Localize.Generator.Internal.Helper;

internal static class StringHelper
{
    internal static class Keys
    {
        private const string Separator = "::";
        internal static string NestedKey(string parentKey, string key) => $"{parentKey}{Separator}{key}";

        internal static string ReplaceSeparator(string nestedKey, string replacement) =>
            nestedKey.Replace(Separator, replacement);
    }
}