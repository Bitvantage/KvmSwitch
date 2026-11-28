using System.Runtime.InteropServices;
using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

internal sealed record SwitchOutcome(bool Succeeded, string Message);

internal sealed class MonitorInputSwitcher(AppSettings settings)
{
    private const byte InputSourceVcpCode = 0x60;

    public SwitchOutcome SwitchTo(InputSourceSetting input)
    {
        var targetValue = (byte)input.VcpValue;
        var lastFailure = "no attempts were made";

        lock (PhysicalMonitorCollection.DdcBusLock)
        {
            for (int attemptNumber = 1; attemptNumber <= settings.MaximumAttempts; attemptNumber++)
            {
                if (attemptNumber > 1)
                    Thread.Sleep(settings.RetryDelayMilliseconds);

                using var physicalMonitors = PhysicalMonitorCollection.Enumerate();
                var matchingMonitors = FindMatchingMonitors(physicalMonitors.Monitors);
                if (matchingMonitors.Count == 0)
                {
                    lastFailure = $"no monitor matching \"{settings.MonitorModel}\" was found";
                    Log.Write($"Switch to {input.Name}, attempt {attemptNumber}: {lastFailure}");
                    continue;
                }

                var failures = matchingMonitors
                    .Select(monitor => TrySwitchMonitor(monitor, targetValue))
                    .OfType<string>()
                    .ToList();

                if (failures.Count == 0)
                {
                    Log.Write($"Switched to {input.Name} (0x{targetValue:X2}) on attempt {attemptNumber}");
                    return new SwitchOutcome(true, $"Switched to {input.Name}");
                }

                lastFailure = string.Join("; ", failures);
                Log.Write($"Switch to {input.Name}, attempt {attemptNumber}: {lastFailure}");
            }
        }

        return new SwitchOutcome(false, $"Couldn't switch to {input.Name}: {lastFailure}");
    }

    public byte? ReadCurrentInput()
    {
        lock (PhysicalMonitorCollection.DdcBusLock)
        {
            for (int attemptNumber = 1; attemptNumber <= settings.MaximumAttempts; attemptNumber++)
            {
                if (attemptNumber > 1)
                    Thread.Sleep(settings.RetryDelayMilliseconds);

                using var physicalMonitors = PhysicalMonitorCollection.Enumerate();
                var monitor = FindMatchingMonitors(physicalMonitors.Monitors).FirstOrDefault();
                if (monitor is not null && TryReadInputSource(monitor.Handle, out byte currentValue))
                    return currentValue;
            }
        }

        return null;
    }

    /// <summary>Returns null on success, otherwise a description of what went wrong.</summary>
    private string? TrySwitchMonitor(PhysicalMonitor monitor, byte targetValue)
    {
        if (!SetVCPFeature(monitor.Handle, InputSourceVcpCode, targetValue))
            return $"{monitor.Description} didn't accept the command (Win32 error {Marshal.GetLastWin32Error()})";

        // Give the monitor time to act before checking, otherwise it still reports the old input.
        Thread.Sleep(settings.VerificationDelayMilliseconds);

        // Monitors commonly stop answering DDC/CI on an input they are no longer showing, which means the switch worked.
        if (!TryReadInputSource(monitor.Handle, out byte reportedValue))
            return null;

        if (reportedValue == targetValue)
            return null;

        return $"{monitor.Description} is still on input 0x{reportedValue:X2}";
    }

    private List<PhysicalMonitor> FindMatchingMonitors(IReadOnlyList<PhysicalMonitor> monitors)
    {
        if (string.IsNullOrWhiteSpace(settings.MonitorModel))
            return [.. monitors];

        var matchedByDescription = monitors
            .Where(monitor => monitor.Description.Contains(settings.MonitorModel, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matchedByDescription.Count > 0)
            return matchedByDescription;

        // Without the vendor driver Windows calls it "Generic PnP Monitor", so ask the monitor for its model instead.
        return monitors
            .Where(monitor => monitor.ReadCapabilities()?.Contains(settings.MonitorModel, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
    }

    private static bool TryReadInputSource(IntPtr physicalMonitorHandle, out byte inputValue)
    {
        if (!GetVCPFeatureAndVCPFeatureReply(physicalMonitorHandle, InputSourceVcpCode, IntPtr.Zero, out uint currentValue, out _))
        {
            inputValue = 0;
            return false;
        }

        // Dell mirrors the input into the high byte (DisplayPort reads back as 0x0F0F), so only the low byte matters.
        inputValue = (byte)(currentValue & 0xFF);
        return true;
    }
}
