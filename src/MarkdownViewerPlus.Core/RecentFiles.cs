using System.Text.Json;

namespace MarkdownViewerPlus.Core;

public sealed record RecentFile(string Path, DateTime Opened);

/// <summary>The files opened before, newest first, kept in one file on this computer.</summary>
public sealed class RecentFiles(string file)
{
    /// <summary>Ron asked for at least 100 (2026-12-24).</summary>
    public const int Most = 500;

    public IReadOnlyList<RecentFile> Load()
    {
        try { return (JsonSerializer.Deserialize<List<RecentFile?>>(File.ReadAllText(file)) ?? []).Where(r => !string.IsNullOrEmpty(r?.Path)).Select(r => r!).ToList(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    public void Add(string path, DateTime opened) =>
        Save([new RecentFile(path, opened), .. Load().Where(r => !Same(r.Path, path)).Take(Most - 1)]);

    public void Remove(IEnumerable<string> paths)
    {
        var gone = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Save(Load().Where(r => !gone.Contains(r.Path)));
    }

    public void Clear() => Save([]);

    /// <summary>The files whose path holds every word typed, in any order: "plc plan" finds PLCPlus\docs\DEVELOPMENT-PLAN.md.</summary>
    public static IEnumerable<RecentFile> Search(IEnumerable<RecentFile> files, string typed)
    {
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return files.Where(f => words.All(w => f.Path.Contains(w, StringComparison.CurrentCultureIgnoreCase)));
    }

    private void Save(IEnumerable<RecentFile> files)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // Written beside and then moved, so that a crash in between cannot lose the list.
            File.WriteAllText(file + ".new", JsonSerializer.Serialize(files.ToList()));
            File.Move(file + ".new", file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* only a convenience is lost */ }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
