namespace KvmSwitch;

internal static class Log
{
    private const long MaximumLogSizeBytes = 1_000_000;

    private static readonly Lock writeLock = new();

    public static string FilePath => Path.Combine(AppSettings.DirectoryPath, "kvmswitch.log");

    public static void Write(string message)
    {
        lock (writeLock)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DirectoryPath);

                var logFile = new FileInfo(FilePath);
                if (logFile.Exists && logFile.Length > MaximumLogSizeBytes)
                    logFile.Delete();

                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Logging must never take the switcher down with it.
            }
        }
    }
}
