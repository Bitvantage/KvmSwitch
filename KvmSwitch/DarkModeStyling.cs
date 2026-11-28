namespace KvmSwitch;

/// <summary>
/// WinForms' dark mode still draws classic 3D borders in near-white, which glare against a dark window.
/// This swaps them for single-pixel borders and flat buttons that sit quietly on the background.
/// </summary>
internal static class DarkModeStyling
{
    private static readonly Color buttonBackColor = Color.FromArgb(55, 55, 55);
    private static readonly Color buttonBorderColor = Color.FromArgb(80, 80, 80);
    private static readonly Color buttonHoverBackColor = Color.FromArgb(68, 68, 68);
    private static readonly Color buttonPressedBackColor = Color.FromArgb(45, 45, 45);

    public static void Apply(Control root)
    {
        if (Application.IsDarkModeEnabled)
            ApplyToChildren(root);
    }

    private static void ApplyToChildren(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            switch (control)
            {
                case TextBox textBox:
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ListView listView:
                    listView.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox comboBox:
                    comboBox.FlatStyle = FlatStyle.Flat;
                    break;
                case Button button:
                    StyleButton(button);
                    break;
            }

            // Only walk into layout containers, not composite controls that manage their own children.
            if (control is Panel)
                ApplyToChildren(control);
        }
    }

    private static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = buttonBackColor;
        button.FlatAppearance.BorderColor = buttonBorderColor;
        button.FlatAppearance.MouseOverBackColor = buttonHoverBackColor;
        button.FlatAppearance.MouseDownBackColor = buttonPressedBackColor;
    }
}
