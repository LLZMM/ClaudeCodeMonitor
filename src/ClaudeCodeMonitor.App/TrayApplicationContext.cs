namespace ClaudeCodeMonitor.App;

using ClaudeCodeMonitor.Core;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    private readonly PortablePaths paths;
    private readonly string dataDirectory;
    private readonly string statusFilePath;
    private readonly NotifyIcon notifyIcon;
    private readonly TrayIconController trayIconController;
    private readonly StatusFileWatcher statusFileWatcher;
    private readonly System.Windows.Forms.Timer refreshTimer;
    private readonly MonitorStatusPolicy statusPolicy = new(StaleAfter);

    private bool disposed;

    public TrayApplicationContext(PortablePaths paths)
    {
        this.paths = paths;
        dataDirectory = paths.DataDirectory;
        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(paths.LogsDirectory);

        statusFilePath = paths.StatusFilePath;

        notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = CreateContextMenu(),
            Visible = true
        };

        trayIconController = new TrayIconController(notifyIcon);
        statusFileWatcher = new StatusFileWatcher(statusFilePath);
        statusFileWatcher.StatusFileChanged += OnStatusFileChanged;
        refreshTimer = new System.Windows.Forms.Timer
        {
            Interval = 1000
        };
        refreshTimer.Tick += OnRefreshTimerTick;
        refreshTimer.Start();

        RefreshStatus();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            refreshTimer.Stop();
            refreshTimer.Tick -= OnRefreshTimerTick;
            refreshTimer.Dispose();
            statusFileWatcher.StatusFileChanged -= OnStatusFileChanged;
            statusFileWatcher.Dispose();
            trayIconController.Dispose();
            notifyIcon.ContextMenuStrip?.Dispose();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip CreateContextMenu()
    {
        var menu = new ContextMenuStrip();

        var installItem = new ToolStripMenuItem("安装/修复 Claude 连接", null, (_, _) => InstallHook());
        var openDataDirectoryItem = new ToolStripMenuItem("打开数据目录", null, (_, _) => OpenDataDirectory());
        var exitItem = new ToolStripMenuItem("退出", null, (_, _) => ExitThread());

        menu.Items.Add(installItem);
        menu.Items.Add(openDataDirectoryItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        return menu;
    }

    private void OnStatusFileChanged(object? sender, EventArgs e)
    {
        // FileSystemWatcher callbacks are not guaranteed to run on the UI thread.
        // The WinForms timer performs the actual tray update on the UI thread.
    }

    private void OnRefreshTimerTick(object? sender, EventArgs e)
    {
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        if (disposed)
        {
            return;
        }

        MonitorStatusSerializer.TryRead(statusFilePath, out var snapshot);
        var kind = statusPolicy.Resolve(snapshot, DateTimeOffset.UtcNow);
        trayIconController.Update(kind, snapshot);
    }

    private void InstallHook()
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = HookInstaller.Install(paths, output, error);
        RefreshStatus();

        if (exitCode == 0)
        {
            MessageBox.Show(
                output.ToString(),
                "Claude Code Monitor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        MessageBox.Show(
            error.ToString(),
            "Claude Code Monitor",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private void OpenDataDirectory()
    {
        Directory.CreateDirectory(dataDirectory);

        try
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dataDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(
                $"无法打开数据目录：{ex.Message}",
                "Claude Code Monitor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
