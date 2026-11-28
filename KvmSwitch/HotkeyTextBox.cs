using System.ComponentModel;
using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

/// <summary>A text box that records the key combination pressed in it instead of typing text.</summary>
internal sealed class HotkeyTextBox : TextBox
{
    private string? hotkey;

    public HotkeyTextBox()
    {
        ReadOnly = true;
        BackColor = SystemColors.Window;
        ShortcutsEnabled = false;
        PlaceholderText = "None";
    }

    public event EventHandler? HotkeyChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Hotkey
    {
        get => hotkey;
        set
        {
            var normalizedHotkey = string.IsNullOrWhiteSpace(value) ? null : value;
            if (normalizedHotkey == hotkey)
                return;

            hotkey = normalizedHotkey;
            Text = hotkey ?? "";
            HotkeyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    // ProcessCmdKey sees key presses, including Alt combinations, before mnemonics and the dialog's Enter/Escape handling.
    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var modifiers = keyData & Keys.Modifiers;
        bool windowsKeyDown = IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin);
        bool anyModifierDown = modifiers != Keys.None || windowsKeyDown;

        // Leave plain Tab, Enter and Escape alone so focus still moves and Save/Cancel still work from the keyboard.
        if (!anyModifierDown && key is Keys.Tab or Keys.Enter or Keys.Escape)
            return base.ProcessCmdKey(ref message, keyData);

        if (!anyModifierDown && key is Keys.Back or Keys.Delete)
            Hotkey = null;
        else if (IsCompleteHotkey(key, modifiers, windowsKeyDown))
            Hotkey = new HotkeyBinding(ToNativeModifiers(modifiers, windowsKeyDown), key).ToString();

        // Swallow everything else so stray keys don't beep or trigger the dialog's buttons.
        return true;
    }

    private static bool IsCompleteHotkey(Keys key, Keys modifiers, bool windowsKeyDown)
    {
        // A modifier on its own isn't a hotkey yet; wait for the rest of the combination.
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
            return false;

        // Function keys are rare enough to work alone; anything else needs Ctrl, Alt or Win so normal typing isn't hijacked.
        return (modifiers & (Keys.Control | Keys.Alt)) != 0
            || windowsKeyDown
            || key is >= Keys.F1 and <= Keys.F24 or Keys.Pause or Keys.Scroll;
    }

    private static uint ToNativeModifiers(Keys modifiers, bool windowsKeyDown)
    {
        uint nativeModifiers = 0;
        if (modifiers.HasFlag(Keys.Control))
            nativeModifiers |= MOD_CONTROL;
        if (modifiers.HasFlag(Keys.Alt))
            nativeModifiers |= MOD_ALT;
        if (modifiers.HasFlag(Keys.Shift))
            nativeModifiers |= MOD_SHIFT;
        if (windowsKeyDown)
            nativeModifiers |= MOD_WIN;

        return nativeModifiers;
    }

    private static bool IsKeyDown(Keys key) => (GetKeyState((int)key) & 0x8000) != 0;
}
