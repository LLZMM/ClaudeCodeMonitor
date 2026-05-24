namespace ClaudeCodeMonitor.App;

using ClaudeCodeMonitor.Core;

internal sealed class TrayIconController : IDisposable
{
    private const int BlinkIntervalMilliseconds = 500;

    private readonly NotifyIcon notifyIcon;
    private readonly System.Windows.Forms.Timer blinkTimer;

    private MonitorStatusKind currentKind;
    private int blinkTick;
    private bool disposed;

    public TrayIconController(NotifyIcon notifyIcon)
    {
        this.notifyIcon = notifyIcon ?? throw new ArgumentNullException(nameof(notifyIcon));
        blinkTimer = new System.Windows.Forms.Timer
        {
            Interval = BlinkIntervalMilliseconds
        };
        blinkTimer.Tick += OnBlinkTimerTick;
    }

    public void Update(MonitorStatusKind kind, MonitorStatusSnapshot? snapshot)
    {
        ThrowIfDisposed();

        currentKind = kind;
        notifyIcon.Text = DisplayTextBuilder.Build(kind, snapshot);

        if (kind == MonitorStatusKind.WaitingPermission)
        {
            if (!blinkTimer.Enabled)
            {
                blinkTick = 0;
                blinkTimer.Start();
            }

            ApplyIcon(BlinkFrameSelector.SelectFrame(kind, blinkTick));
            return;
        }

        if (blinkTimer.Enabled)
        {
            blinkTimer.Stop();
        }

        blinkTick = 0;
        ApplyIcon(frame: 0);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        blinkTimer.Stop();
        blinkTimer.Tick -= OnBlinkTimerTick;
        blinkTimer.Dispose();
        ReplaceIcon(null);
    }

    private void OnBlinkTimerTick(object? sender, EventArgs e)
    {
        blinkTick++;
        ApplyIcon(BlinkFrameSelector.SelectFrame(currentKind, blinkTick));
    }

    private void ApplyIcon(int frame)
    {
        var icon = IconFactory.Create(currentKind, frame);
        ReplaceIcon(icon);
    }

    private void ReplaceIcon(Icon? icon)
    {
        var previousIcon = notifyIcon.Icon;
        notifyIcon.Icon = icon;
        previousIcon?.Dispose();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }
}
