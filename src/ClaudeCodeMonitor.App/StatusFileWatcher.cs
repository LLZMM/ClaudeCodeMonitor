namespace ClaudeCodeMonitor.App;

using System.ComponentModel;

internal sealed class StatusFileWatcher : IDisposable
{
    private readonly FileSystemWatcher watcher;
    private readonly string watchedFileName;

    public StatusFileWatcher(string statusFilePath, ISynchronizeInvoke? synchronizingObject = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusFilePath);

        var fullPath = Path.GetFullPath(statusFilePath);
        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
        {
            directory = Directory.GetCurrentDirectory();
        }

        Directory.CreateDirectory(directory);
        watchedFileName = Path.GetFileName(fullPath);

        watcher = new FileSystemWatcher(directory, watchedFileName)
        {
            NotifyFilter = NotifyFilters.FileName
                | NotifyFilters.LastWrite
                | NotifyFilters.CreationTime
                | NotifyFilters.Size,
            SynchronizingObject = synchronizingObject,
            EnableRaisingEvents = true
        };

        watcher.Changed += OnStatusFileChanged;
        watcher.Created += OnStatusFileChanged;
        watcher.Deleted += OnStatusFileChanged;
        watcher.Renamed += OnStatusFileRenamed;
    }

    public event EventHandler? StatusFileChanged;

    public void Dispose()
    {
        watcher.Changed -= OnStatusFileChanged;
        watcher.Created -= OnStatusFileChanged;
        watcher.Deleted -= OnStatusFileChanged;
        watcher.Renamed -= OnStatusFileRenamed;
        watcher.Dispose();
    }

    private void OnStatusFileChanged(object sender, FileSystemEventArgs e)
    {
        if (IsWatchedFile(e.Name))
        {
            StatusFileChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnStatusFileRenamed(object sender, RenamedEventArgs e)
    {
        if (IsWatchedFile(e.Name) || IsWatchedFile(e.OldName))
        {
            StatusFileChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool IsWatchedFile(string? fileName)
        => string.Equals(fileName, watchedFileName, StringComparison.OrdinalIgnoreCase);
}
