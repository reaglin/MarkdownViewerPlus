using System.IO;
using System.Text.Json;
using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.App;

/// <summary>What the program remembers: the theme, whether the Contents list shows, and the recent files. On this computer only.</summary>
public sealed class Settings
{
    /// <summary>Tests set MARKDOWNVIEWER_DATA, so that they never touch the person's own list or window.</summary>
    public static string Folder { get; } = Environment.GetEnvironmentVariable("MARKDOWNVIEWER_DATA") is { Length: > 0 } other ? Path.GetFullPath(other) :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarkdownViewerPlus");

    private static string FilePath => Path.Combine(Folder, "settings.json");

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

    public static RecentFiles Recent { get; } = new(Path.Combine(Folder, "recent.json"));

    /// <summary>The program's own help and sample are not files the person chose, so they stay off the list.</summary>
    public static void Remember(string path)
    {
        if (!path.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase)) Recent.Add(path, DateTime.Now);
    }
}
