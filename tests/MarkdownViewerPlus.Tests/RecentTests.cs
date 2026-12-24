using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.Tests;

public class RecentTests
{
    [Fact]
    public void SameNamesShowTheirProjects() => Assert.Equal(
        ["PLAN.md — PLCPlus\\docs", "PLAN.md — AuthorPlus\\docs", "CLAUDE.md — repos", "claude.md — PLCPlus", "README.md"],
        FileNames.Distinguish([@"C:\repos\PLCPlus\docs\PLAN.md", @"C:\repos\AuthorPlus\docs\PLAN.md", @"C:\repos\CLAUDE.md", @"C:\repos\PLCPlus\claude.md", @"C:\repos\README.md"]));

    [Fact]
    public void FoldersAlwaysNameTheProject()
    {
        Assert.Equal(["repos\\PLCPlus\\docs\\release", "repos\\AuthorPlus", "repos", "D:\\other"],
            FileNames.ShortFolders([@"C:\me\repos\PLCPlus\docs\release\N.md", @"C:\me\repos\AuthorPlus\C.md", @"C:\me\repos\C.md", @"D:\other\C.md"]));
        Assert.Equal(["PLCPlus", "PLCPlus\\docs"], FileNames.ShortFolders([@"C:\repos\PLCPlus\A.md", @"C:\repos\PLCPlus\docs\B.md"]));
        Assert.Empty(FileNames.ShortFolders([]));
    }

    [Fact]
    public void HundredsAreKeptNewestFirstWithoutRepeats()
    {
        var folder = Directory.CreateTempSubdirectory("mdv");
        try
        {
            var recent = new RecentFiles(Path.Combine(folder.FullName, "in", "recent.json"));
            Assert.Empty(recent.Load());
            for (var i = 0; i < RecentFiles.Most + 20; i++) recent.Add($@"C:\p{i}\CLAUDE.md", new DateTime(2026, 12, 24));
            recent.Add(@"c:\P300\claude.md", new DateTime(2026, 12, 25));
            var files = recent.Load();
            Assert.Equal(RecentFiles.Most, files.Count);
            Assert.Equal(@"c:\P300\claude.md", files[0].Path);
            Assert.Single(files, f => f.Path.Contains("p300", StringComparison.OrdinalIgnoreCase));
            recent.Remove([@"C:\p300\CLAUDE.md"]);
            Assert.Equal(RecentFiles.Most - 1, recent.Load().Count);
            File.WriteAllText(Path.Combine(folder.FullName, "in", "recent.json"), "damaged");
            Assert.Empty(recent.Load());
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void SearchTakesWordsInAnyOrder()
    {
        RecentFile[] files = [new(@"C:\repos\PLCPlus\docs\DEVELOPMENT-PLAN.md", default), new(@"C:\repos\PLCPlus\CLAUDE.md", default)];
        Assert.Equal([files[0]], RecentFiles.Search(files, "plan  plc"));
        Assert.Equal(2, RecentFiles.Search(files, " ").Count());
        Assert.Empty(RecentFiles.Search(files, "plc author"));
    }
}
