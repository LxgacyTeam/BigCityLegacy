using System.IO;

internal static class PluginManagerMetadata
{
    internal const string Receipt = ".manager.json", Manifest = ".manifest.json", Preview = ".preview.png";
    internal static readonly string[] Suffixes = { Receipt, Manifest, Preview, ".readme-ru.md", ".readme-en.md" };

    internal static string PathFor(string dll, string suffix) =>
        Path.Combine(Path.GetDirectoryName(dll) ?? "", "manager", Path.GetFileName(dll) + suffix);

    internal static string Existing(string dll, string suffix)
    {
        string path = PathFor(dll, suffix);
        return File.Exists(path) ? path : dll + suffix;
    }

    internal static string Relative(string dll, string suffix) => PathFor(dll, suffix).Replace('\\', '/');
}
