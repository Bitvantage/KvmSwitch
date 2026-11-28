using System.ComponentModel;
using System.Globalization;

namespace KvmSwitch;

/// <summary>
/// A plain text box for whole numbers, used instead of NumericUpDown because its spin buttons keep bright borders in
/// dark mode. The Up/Down arrow keys and the mouse wheel still step the value.
/// </summary>
internal sealed class NumberTextBox : TextBox
{
    private int currentValue;

    public NumberTextBox(int minimum, int maximum, int increment, bool hexadecimal = false)
    {
        Minimum = minimum;
        Maximum = maximum;
        Increment = increment;
        Hexadecimal = hexadecimal;
        currentValue = minimum;
        CharacterCasing = CharacterCasing.Upper;

        // Hex values sit straight after a "0x" label, so keep them against it.
        TextAlign = hexadecimal ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Text = Format(currentValue);
    }

    public event EventHandler? ValueChanged;

    public int Minimum { get; }

    public int Maximum { get; }

    public int Increment { get; }

    public bool Hexadecimal { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => currentValue;
        set
        {
            ApplyValue(value);
            Text = Format(currentValue);
        }
    }

    protected override void OnKeyPress(KeyPressEventArgs eventArguments)
    {
        char typedCharacter = eventArguments.KeyChar;
        bool isAllowed = char.IsControl(typedCharacter) || (Hexadecimal ? char.IsAsciiHexDigit(typedCharacter) : char.IsAsciiDigit(typedCharacter));
        eventArguments.Handled = !isAllowed;
        base.OnKeyPress(eventArguments);
    }

    protected override void OnTextChanged(EventArgs eventArguments)
    {
        base.OnTextChanged(eventArguments);

        // Apply in-range values as they're typed so the rest of the form updates live; anything else is fixed up on leaving.
        if (TryParse(Text, out int typedValue) && typedValue >= Minimum && typedValue <= Maximum)
            ApplyValue(typedValue);
    }

    protected override void OnLeave(EventArgs eventArguments)
    {
        if (TryParse(Text, out int typedValue))
            ApplyValue(typedValue);

        Text = Format(currentValue);
        base.OnLeave(eventArguments);
    }

    protected override void OnKeyDown(KeyEventArgs eventArguments)
    {
        if (eventArguments.KeyCode is Keys.Up or Keys.Down)
        {
            StepBy(eventArguments.KeyCode == Keys.Up ? Increment : -Increment);
            eventArguments.Handled = true;
        }

        base.OnKeyDown(eventArguments);
    }

    protected override void OnMouseWheel(MouseEventArgs eventArguments)
    {
        StepBy(Math.Sign(eventArguments.Delta) * Increment);
        if (eventArguments is HandledMouseEventArgs handledEventArguments)
            handledEventArguments.Handled = true;

        base.OnMouseWheel(eventArguments);
    }

    private void StepBy(int amount)
    {
        Value = currentValue + amount;
        SelectionStart = Text.Length;
    }

    private void ApplyValue(int newValue)
    {
        int clampedValue = Math.Clamp(newValue, Minimum, Maximum);
        if (clampedValue == currentValue)
            return;

        currentValue = clampedValue;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private string Format(int number) =>
        Hexadecimal ? number.ToString("X2", CultureInfo.InvariantCulture) : number.ToString(CultureInfo.InvariantCulture);

    private bool TryParse(string text, out int number) =>
        int.TryParse(text, Hexadecimal ? NumberStyles.HexNumber : NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
