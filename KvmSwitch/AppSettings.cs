using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KvmSwitch;

internal sealed class InputSourceSetting
{
    public string Name { get; set; } = "";

    /// <summary>Value written to VCP code 0x60 (Input Source).</summary>
    public int VcpValue { get; set; }

    /// <summary>Global hotkey such as "Ctrl+Alt+1". Leave empty for no hotkey.</summary>
    public string? Hotkey { get; set; }
}

internal sealed class AppSettings
{
    private static readonly JsonSerializerOptions serializerOptions = new()
    {
        WriteIndented = true,
        // Keep "Ctrl+Alt+1" readable instead of "Ctrl+Alt+1"; this file is only ever read by this app.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Matched against the monitor's name, or its DDC/CI model if Windows only knows it as a generic monitor.</summary>
    public string MonitorModel { get; set; } = "U3425WE";

    public int MaximumAttempts { get; set; } = 3;

    public int VerificationDelayMilliseconds { get; set; } = 1000;

    public int RetryDelayMilliseconds { get; set; } = 250;

    // Values come from the U3425WE capabilities string: 60(19 0F 11). Thunderbolt (0x19) isn't used for video here.
    public List<InputSourceSetting> Inputs { get; set; } =
    [
        new() { Name = "DisplayPort - Home", VcpValue = 0x0F, Hotkey = "Ctrl+Alt+1" },
        new() { Name = "HDMI - Work", VcpValue = 0x11, Hotkey = "Ctrl+Alt+2" },
    ];

    public static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KvmSwitch");

    public static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    /// <summary>Loads the settings file, creating it with defaults on first run. Problems are reported rather than thrown.</summary>
    public static AppSettings Load(out List<string> loadErrors)
    {
        loadErrors = [];

        if (!File.Exists(FilePath))
        {
            var defaultSettings = new AppSettings();
            try
            {
                defaultSettings.Save();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                loadErrors.Add($"Couldn't create {FilePath}: {exception.Message}");
            }

            return defaultSettings;
        }

        AppSettings? loadedSettings;
        try
        {
            loadedSettings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), serializerOptions);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            loadErrors.Add($"Couldn't read {FilePath}, using defaults: {exception.Message}");
            return new AppSettings();
        }

        if (loadedSettings is null)
        {
            loadErrors.Add($"{FilePath} is empty, using defaults");
            return new AppSettings();
        }

        var invalidInputs = loadedSettings.Inputs.Where(input => input.VcpValue is < 1 or > 0xFF).ToList();
        foreach (var invalidInput in invalidInputs)
            loadErrors.Add($"Ignoring \"{invalidInput.Name}\": VcpValue {invalidInput.VcpValue} isn't between 1 and 255");

        loadedSettings.Inputs.RemoveAll(invalidInputs.Contains);
        loadedSettings.MaximumAttempts = Math.Max(1, loadedSettings.MaximumAttempts);
        return loadedSettings;
    }

    /// <summary>Finds an input by exact name, VCP value (decimal or 0x hex), or a unique part of its name.</summary>
    public InputSourceSetting? FindInput(string nameOrValue)
    {
        var exactMatch = Inputs.FirstOrDefault(input => input.Name.Equals(nameOrValue, StringComparison.OrdinalIgnoreCase));
        if (exactMatch is not null)
            return exactMatch;

        if (TryParseVcpValue(nameOrValue, out int vcpValue))
            return Inputs.FirstOrDefault(input => input.VcpValue == vcpValue) ?? new InputSourceSetting { Name = $"input 0x{vcpValue:X2}", VcpValue = vcpValue };

        var partialMatches = Inputs.Where(input => input.Name.Contains(nameOrValue, StringComparison.OrdinalIgnoreCase)).ToList();
        return partialMatches.Count == 1 ? partialMatches[0] : null;
    }

    public string DescribeInputValue(byte vcpValue) =>
        Inputs.FirstOrDefault(input => input.VcpValue == vcpValue)?.Name ?? MonitorDiscovery.StandardInputName(vcpValue);

    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, serializerOptions));
    }

    private static bool TryParseVcpValue(string text, out int vcpValue)
    {
        bool parsed = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out vcpValue)
            : int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out vcpValue);

        return parsed && vcpValue is >= 1 and <= 0xFF;
    }
}
