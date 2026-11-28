namespace KvmSwitch;

internal static class Program
{
    [STAThread]
    private static int Main(string[] arguments)
    {
        if (arguments.Length > 0)
            return CommandLine.Run(arguments);

        // A second tray instance couldn't register the hotkeys anyway, so refuse to start one.
        using var singleInstanceMutex = new Mutex(initiallyOwned: true, @"Local\KvmSwitch.Tray", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show("KVM Switch is already running in the system tray.", "KVM Switch", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.System);
        Application.Run(new TrayApplicationContext());
        return 0;
    }
}
