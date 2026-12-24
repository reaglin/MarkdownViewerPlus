namespace MarkdownViewerPlus.App;

public static class Tasks
{
    /// <summary>Starts work without waiting for it. If it fails, the error reaches the program's error message
    /// (App.xaml.cs) instead of being lost.</summary>
    public static async void Run(this Task? task)
    {
        if (task is not null) await task;
    }
}
