using System.IO;
using System.Security;
using Microsoft.Win32;

namespace PiCompanion.Desktop.Settings;

internal static class DevelopmentStartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PiCompanion";
    private const string PackagedAliasFileName = "PiCompanion.exe";

    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true) ??
            throw new InvalidOperationException("无法打开当前用户的 Windows 启动项。");
        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var executable = ResolveStartupExecutablePath();
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new InvalidOperationException("无法确定 Pi Companion 可执行文件路径。");
        }

        key.SetValue(ValueName, $"\"{executable}\" --background", RegistryValueKind.String);
    }

    public static void Sync(bool enabled)
    {
        try
        {
            Apply(enabled);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
        }
    }

    internal static string? ResolveStartupExecutablePath() =>
        ResolveStartupExecutablePath(
            Environment.ProcessPath,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            File.Exists);

    internal static string? ResolveStartupExecutablePath(
        string? processPath,
        string? localAppDataPath,
        Func<string, bool> fileExists)
    {
        if (!string.IsNullOrWhiteSpace(processPath) &&
            !string.IsNullOrWhiteSpace(localAppDataPath) &&
            IsPackagedWindowsAppsPath(processPath))
        {
            var aliasPath = Path.Combine(localAppDataPath, "Microsoft", "WindowsApps", PackagedAliasFileName);
            if (fileExists(aliasPath))
            {
                return aliasPath;
            }
        }

        return processPath;
    }

    private static bool IsPackagedWindowsAppsPath(string executablePath) =>
        executablePath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);
}
