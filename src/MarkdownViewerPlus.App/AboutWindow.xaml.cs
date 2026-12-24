using System.Windows;
using System.Windows.Navigation;

namespace MarkdownViewerPlus.App;

/// <summary>Help ▸ About: the version, "Created by Dr. Ron Eaglin" with his picture, and the links every program has.</summary>
public partial class AboutWindow : Window
{
    public AboutWindow(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        VersionText.Text = $"Version {StoreUpdates.CurrentVersion}";
    }

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        DocumentView.OpenInBrowser(this, e.Uri.AbsoluteUri);
    }

    public bool ShowParts { get; private set; }

    private void Parts_Click(object sender, RoutedEventArgs e)
    {
        ShowParts = true;
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
