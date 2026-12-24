using System.Text;
using System.Text.RegularExpressions;

namespace MarkdownViewerPlus.Core;

public enum DocumentKind { Markdown, Html }

/// <summary>A document read from disk: its text, and the encoding it was found to be in.</summary>
public sealed partial record SourceFile(string Path, DocumentKind Kind, string Text, string EncodingName)
{
    public static readonly string[] MarkdownExtensions = [".md", ".markdown"];
    public static readonly string[] HtmlExtensions = [".html", ".htm"];

    /// <summary>The kind a file's extension says it is, or null when this program does not open it.</summary>
    public static DocumentKind? KindOf(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return MarkdownExtensions.Contains(ext) ? DocumentKind.Markdown
            : HtmlExtensions.Contains(ext) ? DocumentKind.Html : null;
    }

    public static SourceFile Read(string path)
    {
        var kind = KindOf(path) ?? throw new NotSupportedException(
            $"MarkdownViewer+ opens .md, .markdown, .html and .htm files, not \"{System.IO.Path.GetFileName(path)}\".");

        // Another program may be saving the file at this moment, so reading must not lock it.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var (text, encoding) = Decode(memory.ToArray(), kind);
        return new SourceFile(path, kind, text, encoding);
    }

    /// <summary>A byte-order mark decides; then UTF-8 if the bytes are valid UTF-8; then what an HTML page
    /// declares; then Windows-1252, which older Windows editors wrote.</summary>
    public static (string Text, string EncodingName) Decode(byte[] bytes, DocumentKind kind = DocumentKind.Markdown)
    {
        if (Starts(bytes, 0xEF, 0xBB, 0xBF)) return (Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), "UTF-8");
        if (Starts(bytes, 0xFF, 0xFE, 0, 0)) return (Encoding.UTF32.GetString(bytes, 4, bytes.Length - 4), "UTF-32");
        if (Starts(bytes, 0xFF, 0xFE)) return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), "UTF-16");
        if (Starts(bytes, 0xFE, 0xFF)) return (Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), "UTF-16 BE");

        try
        {
            return (new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes), "UTF-8");
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var encoding = Encoding.GetEncoding(1252);
            if (kind == DocumentKind.Html)
            {
                var head = Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 2048));
                var declared = Charset().Match(head);
                // Browsers read "iso-8859-1" as Windows-1252, and a false "utf-8" was just disproved.
                if (declared.Success && declared.Groups[1].Value.ToLowerInvariant() is not ("utf-8" or "iso-8859-1"))
                {
                    try { encoding = Encoding.GetEncoding(declared.Groups[1].Value); }
                    catch (ArgumentException) { /* an unknown name: stay with Windows-1252 */ }
                }
            }
            return (encoding.GetString(bytes), encoding.WebName);
        }
    }

    private static bool Starts(byte[] bytes, params ReadOnlySpan<byte> mark) => bytes.AsSpan().StartsWith(mark);

    [GeneratedRegex("""<meta[^>]+charset\s*=\s*["']?([\w-]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Charset();
}
