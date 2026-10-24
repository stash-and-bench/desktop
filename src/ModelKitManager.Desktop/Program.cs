using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Fonts.Inter;
using Microsoft.Extensions.Logging;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop;

internal static class Program
{
    internal static LocalDiagnostics? Diagnostics { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        using var diagnostics = LocalDiagnostics.CreateDefault();
        Diagnostics = diagnostics;
        var logger = diagnostics.CreateLogger("ModelKitManager.Process");
        void OnUnhandled(object sender, UnhandledExceptionEventArgs e) =>
            logger.LogCritical(e.ExceptionObject as Exception, "Unhandled process failure.");
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs e) =>
            logger.LogError(e.Exception, "Unobserved background operation failure.");
        AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception exception)
        {
            logger.LogCritical(exception, "Desktop lifetime failed.");
            // The Avalonia recovery window cannot run if the windowing platform itself fails.
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    MessageBox(IntPtr.Zero,
                        $"Model Kit Manager could not start or continue. Close and reopen the application.\n\n{diagnostics.LocationMessage}",
                        "Model Kit Manager — Application error", 0x10);
                }
                catch (Exception dialogFailure) { logger.LogError(dialogFailure, "Could not display native failure recovery."); }
            }
            return 1;
        }
        finally
        {
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandled;
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
            Diagnostics = null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }
}
