using System.Windows;

namespace MarkdownViewerPlus.App;

/// <summary>File ▸ Recent files (Ctrl+R): the list, over the document that is open.</summary>
public partial class RecentWindow : Window
{
    public IReadOnlyList<string> Paths { get; private set; } = [];

    public RecentWindow(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        List.Fill();
        List.Chosen += paths => { Paths = paths; DialogResult = true; };
        Loaded += (_, _) => List.FocusSearch();
    }
}
