using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace ModelKitManager.Desktop.Services;

internal static class LocalFolderService
{
    internal static bool TryOpen(string path, ILogger logger)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not open the local log folder.");
            return false;
        }
    }
}
