using System.Globalization;
using System.Text.RegularExpressions;

namespace KvmSwitch;

internal sealed record DiscoveredMonitor(string Description, string? Model, IReadOnlyList<byte> SupportedInputValues);

internal static partial class MonitorDiscovery
{
    // Input source values defined by the VESA MCCS standard. Anything else is the manufacturer's own.
    private static readonly Dictionary<int, string> standardInputNames = new()
    {
        [0x01] = "VGA 1",
        [0x02] = "VGA 2",
        [0x03] = "DVI 1",
        [0x04] = "DVI 2",
        [0x05] = "Composite 1",
        [0x06] = "Composite 2",
        [0x07] = "S-Video 1",
        [0x08] = "S-Video 2",
        [0x09] = "Tuner 1",
        [0x0A] = "Tuner 2",
        [0x0B] = "Tuner 3",
        [0x0C] = "Component 1",
        [0x0D] = "Component 2",
        [0x0E] = "Component 3",
        [0x0F] = "DisplayPort 1",
        [0x10] = "DisplayPort 2",
        [0x11] = "HDMI 1",
        [0x12] = "HDMI 2",
    };

    public static string StandardInputName(int vcpValue) =>
        standardInputNames.TryGetValue(vcpValue, out var inputName) ? inputName : "Vendor-specific";

    /// <summary>Reads the model and supported inputs from every connected monitor. Slow, so call it off the UI thread.</summary>
    public static List<DiscoveredMonitor> Discover()
    {
        lock (PhysicalMonitorCollection.DdcBusLock)
        {
            using var physicalMonitors = PhysicalMonitorCollection.Enumerate();
            return physicalMonitors.Monitors.Select(Describe).ToList();
        }
    }

    private static DiscoveredMonitor Describe(PhysicalMonitor monitor)
    {
        var capabilities = monitor.ReadCapabilities() ?? "";
        var modelMatch = ModelPattern().Match(capabilities);

        return new DiscoveredMonitor(
            monitor.Description,
            modelMatch.Success ? modelMatch.Groups[1].Value.Trim() : null,
            ParseSupportedInputValues(capabilities));
    }

    private static List<byte> ParseSupportedInputValues(string capabilities)
    {
        var inputListMatch = InputSourceValuesPattern().Match(capabilities);
        if (!inputListMatch.Success)
            return [];

        return inputListMatch.Groups[1].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(token => byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            .Select(token => byte.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
            .ToList();
    }

    [GeneratedRegex(@"model\(([^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex ModelPattern();

    // The input source entry inside vcp(...), e.g. "60(19 0F 11 )".
    [GeneratedRegex(@"(?<=[\s(])60\(([0-9A-Fa-f\s]*)\)")]
    private static partial Regex InputSourceValuesPattern();
}
