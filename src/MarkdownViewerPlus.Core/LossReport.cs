using AngleSharp.Dom;

namespace MarkdownViewerPlus.Core;

/// <summary>What a conversion cannot carry over, one plain sentence each.</summary>
public static class LossReport
{
    /// <summary>What is left out of every page, whatever it is saved as.</summary>
    public static IEnumerable<string> ActiveContent(IParentNode document)
    {
        var scripts = document.QuerySelectorAll("script").Length;
        if (scripts > 0) yield return $"{Count(scripts, "script was", "scripts were")} left out.";

        var media = document.QuerySelectorAll("iframe,video,audio,object,embed").Length;
        if (media > 0) yield return $"{Count(media, "embedded video, sound or page was", "embedded videos, sounds or pages were")} left out.";

        var fields = document.QuerySelectorAll("input,select,textarea,button")
            .Count(e => !(e.LocalName == "input" && string.Equals(e.GetAttribute("type"), "checkbox", StringComparison.OrdinalIgnoreCase)));
        if (fields > 0) yield return $"{Count(fields, "form field or button was", "form fields or buttons were")} left out.";
    }

    /// <summary>What Markdown has no way to write.</summary>
    public static IEnumerable<string> MarkdownLimits(IParentNode document)
    {
        var merged = document.QuerySelectorAll("td,th").Count(c => Span(c, "colspan") > 1 || Span(c, "rowspan") > 1);
        if (merged > 0) yield return $"{Count(merged, "merged table cell became an ordinary cell", "merged table cells became ordinary cells")}.";

        var nested = document.QuerySelectorAll("table table").Length;
        if (nested > 0) yield return $"{Count(nested, "table inside another table", "tables inside other tables")} may need tidying by hand.";
    }

    internal static int Span(IElement cell, string attribute) => int.TryParse(cell.GetAttribute(attribute), out var n) ? n : 1;

    private static string Count(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";
}
