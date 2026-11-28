using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

internal static class CommandLine
{
    public static int Run(string[] arguments)
    {
        // This is a GUI-subsystem exe, so borrow the console of whatever launched it to print results.
        AttachConsole(ATTACH_PARENT_PROCESS);

        var settings = AppSettings.Load(out var loadErrors);
        foreach (var loadError in loadErrors)
            Console.Error.WriteLine(loadError);

        var switcher = new MonitorInputSwitcher(settings);
        var command = arguments[0];

        if (command is "--help" or "-h" or "/?")
        {
            PrintUsage(settings);
            return 0;
        }

        if (command is "--status")
        {
            byte? currentInputValue = switcher.ReadCurrentInput();
            if (currentInputValue is null)
            {
                Console.Error.WriteLine($"Couldn't read the input source from a monitor matching \"{settings.MonitorModel}\"");
                return 1;
            }

            Console.WriteLine($"{settings.DescribeInputValue(currentInputValue.Value)} (0x{currentInputValue:X2})");
            return 0;
        }

        var input = settings.FindInput(command);
        if (input is null)
        {
            Console.Error.WriteLine($"Unknown input \"{command}\"");
            PrintUsage(settings);
            return 2;
        }

        var outcome = switcher.SwitchTo(input);
        (outcome.Succeeded ? Console.Out : Console.Error).WriteLine(outcome.Message);
        return outcome.Succeeded ? 0 : 1;
    }

    private static void PrintUsage(AppSettings settings)
    {
        Console.WriteLine("""
            Usage:
              KvmSwitch              Run in the system tray with global hotkeys
              KvmSwitch <input>      Switch input by name, part of a name, or VCP value (e.g. home, hdmi, 0x11)
              KvmSwitch --status     Show the current input

            Inputs:
            """);

        foreach (var input in settings.Inputs)
            Console.WriteLine($"  {input.Name,-24} 0x{input.VcpValue:X2}  {input.Hotkey}");

        Console.WriteLine($"{Environment.NewLine}Settings: {AppSettings.FilePath}");
    }
}
