using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// Both placement previews use the desktop rows, without labels or real input controls.
static class PlacementKeyboard
{
    static readonly Brush Face = SoftKeyTheme.Paint(0xFFFEFB, 0x384352);
    static readonly Brush Function = SoftKeyTheme.Paint(0xEFEDE9, 0x293340);
    static readonly Brush Edge = SoftKeyTheme.Paint(0x9C9E9B, 0x64768A);
    static readonly Brush EnterEdge = SoftKeyTheme.Paint(0x224665, 0x76B9ED, ThemeInk.Accent);

    internal static DrawingGroup Draw(double width, double height, bool compact)
    {
        double inset = compact ? 4 : 5, gap = compact ? 2 : 4;
        double radius = compact ? 2 : 4;
        var rows = KeyboardLayout.DesktopRows;
        double rowPitch = (height - 2 * inset + gap) / rows.Length;
        double navigationX = width - inset - (compact ? 17 : 40);
        double mainWidth = navigationX - (compact ? 5 : 14) - inset;
        var outline = new Pen(Edge, compact ? .8 : 1);
        var enterOutline = new Pen(EnterEdge, 1);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRoundedRectangle(SoftKeyKeyDesign.TraySurface, new Pen(SoftKeyKeyDesign.Outline, 1),
                new Rect(.5, .5, width - 1, height - 1), 6, 6);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                double unit = (mainWidth + gap) / row.Sum(key => key.W);
                double x = inset, y = inset + i * rowPitch;
                foreach (var key in row)
                {
                    double next = x + unit * key.W;
                    DrawKey(Math.Round(x), Math.Round(next) - gap, key);
                    x = next;
                }
                DrawKey(navigationX, width - inset, KeyboardLayout.NavigationKeys[i]);

                void DrawKey(double left, double right, KeyDef key)
                {
                    bool enter = key.Label == "Enter";
                    Brush face = enter ? SoftKeyKeyDesign.EnterFace
                        : KeyboardLayout.IsPrintable(key) || key.Label == "Space" ? Face : Function;
                    var rect = new Rect(left + .5, y + .5, right - left - 1, rowPitch - gap - 1);
                    dc.DrawRoundedRectangle(face, enter ? enterOutline : outline, rect, radius, radius);
                }
            }
        }
        if (drawing.CanFreeze) drawing.Freeze();
        return drawing;
    }
}
