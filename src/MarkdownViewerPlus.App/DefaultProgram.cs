using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace MarkdownViewerPlus.App;

/// <summary>Makes it possible to open .md files here with a double-click. Windows lets only the person choose a default
/// program, so this gets the program onto Windows' list and opens the page of Settings where it is chosen. The Store
/// package is on the list already, through its manifest; a copy that is just an .exe adds itself, for this Windows user.</summary>
public static class DefaultProgram
{
    private const string ProgId = "MarkdownViewerPlus.md";
    private const string WebProgId = "MarkdownViewerPlus.html";
    private const string Capabilities = @"Software\MarkdownViewerPlus\Capabilities";
    private const string StoreAppId = "DeanEaglin.MarkdownViewer_xs303fgqvwdg8!MarkdownViewerPlus";

    /// <summary>True when a double-click on a .md file opens this program.</summary>
    public static bool IsDefault() => StoreUpdates.IsFromStore()
        ? string.Equals(Ask(AppId), StoreAppId, StringComparison.OrdinalIgnoreCase)
        : string.Equals(Ask(Executable), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);

    /// <summary>Puts the program on Windows' list, and returns the address of the Settings page.</summary>
    public static string Offer()
    {
        if (StoreUpdates.IsFromStore()) return $"ms-settings:defaultapps?registeredAUMID={Uri.EscapeDataString(StoreAppId)}";

        var exe = Environment.ProcessPath!;
        Describe(ProgId, "Markdown file", exe);
        Describe(WebProgId, "Web page file", exe);
        foreach (var type in Core.SourceFile.MarkdownExtensions) Set($@"Software\Classes\{type}\OpenWithProgids", ProgId, "");
        // Web pages: only in "Open with". The browser stays their default.
        foreach (var type in Core.SourceFile.HtmlExtensions) Set($@"Software\Classes\{type}\OpenWithProgids", WebProgId, "");
        Set(Capabilities, "ApplicationName", DocumentView.Program);
        Set(Capabilities, "ApplicationDescription", "Reads Markdown files as finished pages, and saves them as HTML or PDF");
        Set(Capabilities, "ApplicationIcon", $"\"{exe}\",0");
        foreach (var type in Core.SourceFile.MarkdownExtensions) Set(Capabilities + @"\FileAssociations", type, ProgId);
        Set(@"Software\RegisteredApplications", DocumentView.Program, Capabilities);
        SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, 0, 0);
        return $"ms-settings:defaultapps?registeredAppUser={Uri.EscapeDataString(DocumentView.Program)}";
    }

    private static void Describe(string id, string name, string exe)
    {
        Set($@"Software\Classes\{id}", "", name);
        Set($@"Software\Classes\{id}\DefaultIcon", "", $"\"{exe}\",0");
        Set($@"Software\Classes\{id}\shell\open\command", "", $"\"{exe}\" \"%1\"");
    }

    private static void Set(string key, string name, string value)
    {
        using var opened = Registry.CurrentUser.CreateSubKey(key);
        opened.SetValue(name, value);
    }

    private const int Executable = 2;   // ASSOCSTR_EXECUTABLE
    private const int AppId = 21;       // ASSOCSTR_APPID

    private static string Ask(int what)
    {
        var length = 1024;
        var answer = new StringBuilder(length);
        return AssocQueryString(0, what, ".md", null, answer, ref length) == 0 ? answer.ToString() : "";
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(int flags, int what, string type, string? verb, StringBuilder answer, ref int length);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int change, int flags, nint first, nint second);
}
