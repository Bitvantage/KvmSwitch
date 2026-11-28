using System.Text;
using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

internal sealed record PhysicalMonitor(IntPtr Handle, string Description)
{
    private const int CapabilitiesReadAttempts = 5;
    private const int CapabilitiesRetryDelayMilliseconds = 250;

    /// <summary>
    /// Asks the monitor for its MCCS capabilities string, such as "(prot(monitor)type(LCD)model(U3425WE)...)".
    /// Slow: a successful read takes around two seconds.
    /// </summary>
    public string? ReadCapabilities()
    {
        // The reply is a long multi-part DDC/CI transfer, and on the U3425WE about a third of them arrive garbled
        // (Dell's own background services poll the monitor over the same bus), so it usually takes a couple of goes.
        for (int attemptNumber = 1; attemptNumber <= CapabilitiesReadAttempts; attemptNumber++)
        {
            if (attemptNumber > 1)
                Thread.Sleep(CapabilitiesRetryDelayMilliseconds);

            if (!GetCapabilitiesStringLength(Handle, out uint capabilitiesLength) || capabilitiesLength == 0)
                continue;

            var capabilities = new StringBuilder((int)capabilitiesLength);
            if (CapabilitiesRequestAndCapabilitiesReply(Handle, capabilities, capabilitiesLength))
                return capabilities.ToString();
        }

        return null;
    }
}

/// <summary>
/// A snapshot of every DDC/CI-addressable monitor. Handles are released on dispose, so take a fresh
/// snapshot for each operation instead of holding one across display changes, sleep or input switches.
/// </summary>
internal sealed class PhysicalMonitorCollection : IDisposable
{
    /// <summary>
    /// DDC/CI is a slow I2C bus and overlapping requests from different threads can corrupt each other,
    /// so hold this lock for the whole time you're talking to monitors.
    /// </summary>
    public static readonly Lock DdcBusLock = new();

    private readonly List<PHYSICAL_MONITOR[]> ownedMonitorArrays = [];
    private readonly List<PhysicalMonitor> monitors = [];

    public IReadOnlyList<PhysicalMonitor> Monitors => monitors;

    public static PhysicalMonitorCollection Enumerate()
    {
        var displayMonitorHandles = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr displayMonitorHandle, IntPtr deviceContextHandle, ref RECT monitorBounds, IntPtr callbackData) =>
        {
            displayMonitorHandles.Add(displayMonitorHandle);
            return true;
        }, IntPtr.Zero);

        var collection = new PhysicalMonitorCollection();
        foreach (var displayMonitorHandle in displayMonitorHandles)
        {
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(displayMonitorHandle, out uint physicalMonitorCount) || physicalMonitorCount == 0)
                continue;

            var physicalMonitorArray = new PHYSICAL_MONITOR[physicalMonitorCount];
            if (!GetPhysicalMonitorsFromHMONITOR(displayMonitorHandle, physicalMonitorCount, physicalMonitorArray))
                continue;

            collection.ownedMonitorArrays.Add(physicalMonitorArray);
            collection.monitors.AddRange(physicalMonitorArray.Select(physicalMonitor => new PhysicalMonitor(physicalMonitor.Handle, physicalMonitor.Description)));
        }

        return collection;
    }

    public void Dispose()
    {
        foreach (var physicalMonitorArray in ownedMonitorArrays)
            DestroyPhysicalMonitors((uint)physicalMonitorArray.Length, physicalMonitorArray);

        ownedMonitorArrays.Clear();
        monitors.Clear();
    }
}
