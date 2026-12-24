using System.IO;
using System.Windows;
using MarkdownViewerPlus.Core;

namespace MarkdownViewerPlus.App;

/// <summary>Shows the Markdown made from a web page before it is saved: Markdown cannot hold a page's layout, so look first.</summary>
public partial class PreviewWindow : Window
{
    public PreviewWindow(Window owner, MarkdownResult result, string path)
    {
        InitializeComponent();
        Owner = owner;
        Lead.Text = $"Markdown keeps the words, links, pictures and tables, but not the page's layout. Save writes it to {Path.GetFileName(path)}.";
        Text.Text = result.Markdown;
    }

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
