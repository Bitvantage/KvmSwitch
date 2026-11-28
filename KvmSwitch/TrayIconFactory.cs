using System.Drawing.Drawing2D;
using static KvmSwitch.NativeMethods;

namespace KvmSwitch;

internal static class TrayIconFactory
{
    /// <summary>Draws a small monitor glyph so the app doesn't need to ship an .ico file.</summary>
    public static Icon Create()
    {
        var iconSize = SystemInformation.SmallIconSize;
        float unit = iconSize.Width / 16f;

        using var bitmap = new Bitmap(iconSize.Width, iconSize.Height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var screenBrush = new SolidBrush(Color.FromArgb(0, 120, 215));
            using var framePen = new Pen(Color.White, unit);

            graphics.FillRectangle(screenBrush, 1 * unit, 2 * unit, 14 * unit, 9 * unit);
            graphics.DrawRectangle(framePen, 1 * unit, 2 * unit, 14 * unit, 9 * unit);
            graphics.FillRectangle(Brushes.White, 7 * unit, 11 * unit, 2 * unit, 2 * unit);
            graphics.FillRectangle(Brushes.White, 4 * unit, 13 * unit, 8 * unit, 1.5f * unit);
        }

        var iconHandle = bitmap.GetHicon();
        using var borrowedIcon = Icon.FromHandle(iconHandle);
        var ownedIcon = (Icon)borrowedIcon.Clone();
        DestroyIcon(iconHandle);
        return ownedIcon;
    }
}
