namespace MarkdownViewerPlus.Core;

public enum LinkKind
{
    /// <summary>A place in this document.</summary>
    Place,
    /// <summary>A web or email address, for the person's own browser or mail program.</summary>
    Web,
    /// <summary>A document this program opens.</summary>
    Document,
    /// <summary>A file or folder on this computer that it does not open. It is never started: it could be a program.</summary>
    OtherFile,
    Missing,
    Refused,
}

/// <summary>What a link in a document means. The document is untrusted, so anything not recognised is refused.</summary>
public sealed record LinkTarget(LinkKind Kind, string Value, string? Place = null)
{
    public static LinkTarget Resolve(string href, string? folder)
    {
        href = href.Trim();
        if (href.StartsWith('#')) return new(LinkKind.Place, Unescape(href[1..]));
        if (href.StartsWith("//", StringComparison.Ordinal)) href = "https:" + href;
        if (Uri.TryCreate(href, UriKind.Absolute, out var uri) && !uri.IsFile)
            return uri.Scheme is "http" or "https" or "mailto" ? new(LinkKind.Web, uri.AbsoluteUri) : new(LinkKind.Refused, href);
        if (folder is null || href.Length == 0) return new(LinkKind.Refused, href);

        var parts = href.Split('#', 2);
        var place = parts.Length == 2 && parts[1].Length > 0 ? Unescape(parts[1]) : null;
        try
        {
            var name = Unescape(parts[0].Split('?')[0]);
            // Opening a network share would send the person's Windows sign-in to it.
            if (SavedPage.IsShare(name) || name.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return new(LinkKind.Refused, href);
            var path = Path.GetFullPath(Path.Combine(folder, name));
            if (SavedPage.IsShare(path) && !SavedPage.IsShare(folder)) return new(LinkKind.Refused, href);
            if (Directory.Exists(path)) return new(LinkKind.OtherFile, path);
            if (!File.Exists(path)) return new(LinkKind.Missing, path);
            return SourceFile.KindOf(path) is null ? new(LinkKind.OtherFile, path) : new(LinkKind.Document, path, place);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return new(LinkKind.Refused, href);
        }
    }

    private static string Unescape(string text) => Uri.UnescapeDataString(text);
}
