using Microsoft.Win32;

namespace KvmSwitch;

internal static class StartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "KvmSwitch";

    public static bool IsEnabled
    {
        get
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return runKey?.GetValue(RunValueName) is string;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
            runKey.SetValue(RunValueName, $"\"{Environment.ProcessPath}\"");
        else
            runKey.DeleteValue(RunValueName, throwOnMissingValue: false);
    }
}
