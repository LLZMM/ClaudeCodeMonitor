namespace ClaudeCodeMonitor.Core;

public sealed class PortablePaths
{
    public PortablePaths(string rootDirectory) => RootDirectory = rootDirectory;

    public string RootDirectory { get; }
    public string DataDirectory => Path.Combine(RootDirectory, "data");
    public string LogsDirectory => Path.Combine(RootDirectory, "logs");
    public string StatusFilePath => Path.Combine(DataDirectory, "claude-status.json");
    public string InstallStatePath => Path.Combine(DataDirectory, "install-state.json");
    public string AppLogPath => Path.Combine(LogsDirectory, "app.log");
    public string HookLogPath => Path.Combine(LogsDirectory, "hook.log");
}
