using ClaudeCodeMonitor.Core;

namespace ClaudeCodeMonitor.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var paths = new PortablePaths(AppContext.BaseDirectory);

        if (args.Contains("--hook", StringComparer.OrdinalIgnoreCase))
        {
            using var input = Console.OpenStandardInput();
            return HookModeRunner.Run(input, Console.Error, paths);
        }

        if (args.Contains("--install-hook", StringComparer.OrdinalIgnoreCase))
        {
            return HookInstaller.Install(paths, Console.Out, Console.Error);
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext(paths));
        return 0;
    }
}
