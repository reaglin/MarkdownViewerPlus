using System.ComponentModel;

namespace MarkdownViewerPlus.App;

/// <summary>What the row of tabs shows for one document.</summary>
public sealed class FileTab(DocumentView document) : INotifyPropertyChanged
{
    public DocumentView Document { get; } = document;
    public string? FilePath => Document.FilePath;
    public string Title { get; private set; } = "";
    public string CloseName => $"Close {Title}";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Rename(string title)
    {
        if (title == Title) return;
        Title = title;
        PropertyChanged?.Invoke(this, new(null));   // everything: the file's path has usually changed too
    }
}
