using System.Reflection;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace StashAndBench.Desktop.Services;

internal static class BugReportLink
{
    private const string FormUrl = "https://github.com/stash-and-bench/desktop/issues/new?template=bug_report.yml";

    public static Uri Create()
    {
        var assembly = typeof(BugReportLink).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString(3);
        return Create(version, GetWindowsVersion());
    }

    internal static Uri Create(string? appVersion, string? windowsVersion)
    {
        var url = FormUrl;
        // The SDK appends build metadata, including the source commit, after '+'.
        var version = appVersion?.Split('+', 2)[0].Trim();
        if (!string.IsNullOrEmpty(version))
            url += "&app-version=" + Uri.EscapeDataString(version.StartsWith('v') ? version : "v" + version);
        if (!string.IsNullOrWhiteSpace(windowsVersion))
            url += "&windows-version=" + Uri.EscapeDataString(windowsVersion);
        return new Uri(url);
    }

    private static string? GetWindowsVersion()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var version = Environment.OSVersion.Version;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            return FormatWindowsVersion(version, key?.GetValue("InstallationType") as string,
                key?.GetValue("DisplayVersion") as string);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            // The OS build is still available when registry access is restricted.
            return FormatWindowsVersion(version, null, null);
        }
    }

    internal static string FormatWindowsVersion(Version version, string? installationType, string? displayVersion)
    {
        // Windows 10 and 11 both report NT 10.0. Server builds share client build numbers.
        var name = installationType switch
        {
            "Client" when version.Major == 10 => version.Build >= 22000 ? "Windows 11" : "Windows 10",
            "Server" or "Server Core" => "Windows Server",
            _ => "Windows"
        };
        if (displayVersion is not null && Regex.IsMatch(displayVersion, @"\A[0-9]{2}(H[12]|[0-9]{2})\z"))
            name += " " + displayVersion;
        return $"{name} (build {version.Build})";
    }
}
