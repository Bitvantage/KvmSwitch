using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

internal readonly record struct HotkeyBinding(uint Modifiers, Keys Key)
{
    /// <summary>Parses text such as "Ctrl+Alt+1", "Win+Shift+F9" or "Ctrl+Alt+Home".</summary>
    public static bool TryParse(string text, out HotkeyBinding binding)
    {
        binding = default;
        uint modifiers = 0;
        Keys? key = null;

        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= MOD_CONTROL;
                    break;
                case "alt":
                    modifiers |= MOD_ALT;
                    break;
                case "shift":
                    modifiers |= MOD_SHIFT;
                    break;
                case "win" or "windows":
                    modifiers |= MOD_WIN;
                    break;
                default:
                    if (key is not null)
                        return false;

                    // Keys names the number row D0-D9, but people write "1".
                    var keyName = part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part;
                    if (!Enum.TryParse(keyName, ignoreCase: true, out Keys parsedKey) || !Enum.IsDefined(parsedKey))
                        return false;

                    key = parsedKey;
                    break;
            }
        }

        if (key is null)
            return false;

        binding = new HotkeyBinding(modifiers, key.Value);
        return true;
    }

    /// <summary>Formats the binding so that <see cref="TryParse"/> can read it back, e.g. "Ctrl+Alt+1".</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if ((Modifiers & MOD_CONTROL) != 0)
            parts.Add("Ctrl");
        if ((Modifiers & MOD_ALT) != 0)
            parts.Add("Alt");
        if ((Modifiers & MOD_SHIFT) != 0)
            parts.Add("Shift");
        if ((Modifiers & MOD_WIN) != 0)
            parts.Add("Win");

        parts.Add(Key is >= Keys.D0 and <= Keys.D9 ? ((char)('0' + (Key - Keys.D0))).ToString() : Key.ToString());
        return string.Join("+", parts);
    }
}

/// <summary>
/// Registers system-wide hotkeys with RegisterHotKey, which Windows delivers straight to this window as WM_HOTKEY
/// rather than relying on a keyboard hook that can be silently dropped.
/// </summary>
internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    private readonly Dictionary<int, Action> handlersByHotkeyId = [];
    private int nextHotkeyId = 1;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams());
    }

    public bool Register(HotkeyBinding binding, Action handler)
    {
        int hotkeyId = nextHotkeyId++;

        // MOD_NOREPEAT stops a held-down key from firing a stream of switches.
        if (!RegisterHotKey(Handle, hotkeyId, binding.Modifiers | MOD_NOREPEAT, (uint)binding.Key))
            return false;

        handlersByHotkeyId[hotkeyId] = handler;
        return true;
    }

    /// <summary>Checks whether another app already owns a hotkey by briefly registering it ourselves.</summary>
    public static bool IsAvailable(HotkeyBinding binding)
    {
        const int probeHotkeyId = 0xBFFF;

        if (!RegisterHotKey(IntPtr.Zero, probeHotkeyId, binding.Modifiers | MOD_NOREPEAT, (uint)binding.Key))
            return false;

        UnregisterHotKey(IntPtr.Zero, probeHotkeyId);
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var hotkeyId in handlersByHotkeyId.Keys)
            UnregisterHotKey(Handle, hotkeyId);

        handlersByHotkeyId.Clear();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WM_HOTKEY && handlersByHotkeyId.TryGetValue((int)message.WParam, out var handler))
            handler();

        base.WndProc(ref message);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
