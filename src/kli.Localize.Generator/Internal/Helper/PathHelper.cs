using System;
using System.IO;

namespace kli.Localize.Generator.Internal.Helper;

public static class PathHelper
{
    /// <summary>
    /// Returns the file name without culture suffix and extension (<c>Texts_de-DE.json</c> → <c>Texts</c>).
    /// </summary>
    public static string FileNameWithoutCulture(string path)
        => TryGetFileNameWithoutCulture(path, out var fileName)
            ? fileName
            : throw new ArgumentException($"The file name '{Path.GetFileName(path)}' has no culture suffix like '_de'.", nameof(path));

    /// <summary>
    /// Returns <c>false</c> if the file name has no culture suffix (<c>Texts.json</c>, <c>_de.json</c> or <c>Texts_.json</c>).
    /// </summary>
    public static bool TryGetFileNameWithoutCulture(string path, out string fileName)
    {
        fileName = Path.GetFileNameWithoutExtension(path);
        var separatorIndex = fileName.LastIndexOf('_');
        if (separatorIndex <= 0 || separatorIndex == fileName.Length - 1)
            return false;

        fileName = fileName.Substring(0, separatorIndex);
        return true;
    }

    /// <summary>
    /// Key for all culture files of one localization: directory plus file name without culture,
    /// so equally named files in different folders stay separate.
    /// </summary>
    public static string GroupKey(string path)
        => Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, FileNameWithoutCulture(path));
}
