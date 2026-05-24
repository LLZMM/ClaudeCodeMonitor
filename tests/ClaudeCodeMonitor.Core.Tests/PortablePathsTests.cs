using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class PortablePathsTests
{
    [Fact]
    public void ResolvesFoldersUnderThePortableRoot()
    {
        var paths = new PortablePaths(@"D:\Tools\ClaudeCodeMonitor");

        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor", paths.RootDirectory);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\data", paths.DataDirectory);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\logs", paths.LogsDirectory);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\data\claude-status.json", paths.StatusFilePath);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\data\install-state.json", paths.InstallStatePath);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\logs\app.log", paths.AppLogPath);
        Assert.Equal(@"D:\Tools\ClaudeCodeMonitor\logs\hook.log", paths.HookLogPath);
    }
}
