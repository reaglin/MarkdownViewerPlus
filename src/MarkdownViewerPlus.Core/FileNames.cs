namespace MarkdownViewerPlus.Core;

public static class FileNames
{
    /// <summary>A short name for each file that no other in the list has. CLAUDE.md and docs\DEVELOPMENT-PLAN.md are in
    /// every project, so a shared name gets as much of its folder as it takes: "PLAN.md — PLCPlus\docs".</summary>
    public static IReadOnlyList<string> Distinguish(IReadOnlyList<string> paths)
    {
        var titles = new string[paths.Count];
        foreach (var group in paths.Select((path, index) => (path, index)).GroupBy(p => Path.GetFileName(p.path), StringComparer.OrdinalIgnoreCase))
        {
            var twins = group.ToList();
            foreach (var (path, index) in twins)
            {
                titles[index] = Path.GetFileName(path);
                if (twins.Count == 1) continue;
                var most = Folders(path).Length;
                var parts = 1;
                while (parts < most && twins.Any(t => t.index != index && string.Equals(Tail(t.path, parts), Tail(path, parts), StringComparison.OrdinalIgnoreCase))) parts++;
                titles[index] += $" — {Tail(path, parts)}";
            }
        }
        return titles;
    }

    /// <summary>The folder of each file, short but always with its project. Most files are usually in one place, such as
    /// C:\Users\me\source\repos: those start there ("repos\PLCPlus\docs\release"), and the others show the whole path.</summary>
    public static IReadOnlyList<string> ShortFolders(IReadOnlyList<string> paths)
    {
        var all = paths.Select(Folders).ToList();
        var depth = 0;
        var inside = all;
        while (inside.Where(f => f.Length > depth).GroupBy(f => f[depth], StringComparer.OrdinalIgnoreCase).MaxBy(g => g.Count()) is { } next && next.Count() * 2 > all.Count)
        {
            inside = next.ToList();
            depth++;
        }
        var home = inside.ToHashSet();
        return all.ConvertAll(f => string.Join('\\', home.Contains(f) ? f.Skip(Math.Max(0, depth - 1)) : f));
    }

    /// <summary>The last folders of a file's path: "PLCPlus\docs".</summary>
    public static string Tail(string path, int folders) => string.Join('\\', Folders(path).TakeLast(folders));

    private static string[] Folders(string path) => (Path.GetDirectoryName(path) ?? "").Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
}
