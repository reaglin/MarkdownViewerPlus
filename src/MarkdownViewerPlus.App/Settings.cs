using System.IO;
using System.Text.Json;

namespace MarkdownViewerPlus.App;

/// <summary>What the program remembers: recent files, the theme, and whether the Contents list shows. On this computer only.</summary>
public sealed class Settings
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarkdownViewerPlus");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    public List<string> Recent { get; set; } = [];
    public string Theme { get; set; } = "System";
    public bool ShowContents { get; set; } = true;

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    /// <summary>Reads the file again first: another window may have changed it.</summary>
    public static void Change(Action<Settings> change)
    {
        var settings = Load();
        change(settings);
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* only a convenience is lost */ }
    }

    public static void Remember(string path) => Change(s =>
    {
        s.Recent.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        s.Recent.Insert(0, path);
        if (s.Recent.Count > 10) s.Recent.RemoveRange(10, s.Recent.Count - 10);
    });
}
