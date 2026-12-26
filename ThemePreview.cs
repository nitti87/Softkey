using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// A fixed Swedish example with Shift held. It never reads typed words or sends input.
static class ThemePreview
{
    internal static DrawingImage Draw(ThemeChoice choice, Settings settings)
    {
        Brush Ink(Brush brush) => SoftKeyTheme.Sample(brush, choice);
        var surface = Ink(SoftKeyKeyDesign.ChassisSurface);
        var title = Ink(SoftKeyKeyDesign.FunctionFace);
        var face = Ink(SoftKeyKeyDesign.LetterFace);
        var letterKey = Ink(SoftKeyKeyDesign.LetterKey);
        var letterText = Ink(SoftKeyKeyDesign.LetterKeyText);
        var letterHover = Ink(SoftKeyKeyDesign.LetterKeyHover);
        var letterHoverText = Ink(SoftKeyKeyDesign.LetterKeyHoverText);
        var letterHoverLine = new Pen(Ink(SoftKeyKeyDesign.LetterKeyHoverBorder), 1.5);
        var letterHoverSkirt = Ink(SoftKeyKeyDesign.LetterKeyHoverShadow);
        var letterPress = Ink(SoftKeyKeyDesign.LetterKeyFlash);
        var letterPressText = Ink(SoftKeyKeyDesign.LetterKeyPressedText);
        var letterPressLine = new Pen(Ink(SoftKeyKeyDesign.LetterKeyPressedBorder), 1.3);
        var functionKey = Ink(SoftKeyKeyDesign.FunctionKey);
        var modifierKey = Ink(SoftKeyKeyDesign.ModifierKey);
        var modText = Ink(SoftKeyKeyDesign.ModKeyText);
        var modKeyLine = new Pen(Ink(SoftKeyKeyDesign.ModKeyOutline), 1.15);
        var keySkirt = Ink(SoftKeyKeyDesign.KeySkirt);
        var modSkirt = Ink(SoftKeyKeyDesign.KeyModSkirt);
        var baseRim = new Pen(Ink(SoftKeyKeyDesign.KeyBaseRim), 1.0);
        var escFace = Ink(SoftKeyKeyDesign.EscFace);
        var escSkirt = Ink(SoftKeyKeyDesign.EscSkirt);
        var homing = Ink(SoftKeyKeyDesign.HomingMark);
        var keyLine = new Pen(Ink(SoftKeyKeyDesign.KeyOutline), 1.15);
        var tray = Ink(SoftKeyKeyDesign.KeyWellSurface);
        var suggestionFace = Ink(SoftKeyKeyDesign.EmptySuggestionFace);
        var suggestionLine = new Pen(Ink(SoftKeyKeyDesign.EmptySuggestionBorder), 1.15);
        var cornerAltGr = Ink(SoftKeyKeyDesign.LetterCornerLegendAltGrStandard);
        bool lightLetters = ThemePalette.HasLightLetterKeys(choice);
        bool accentEsc = choice.Options.EffectiveAccentEsc;
        bool homingMarks = choice.Options.EffectiveHomingMarks;
        bool boldLegends = choice.Options.Details.BoldLegends;
        bool topLeftLegends = choice.Options.Details.TopLeftLegends;
        var depth = Key3DMetrics.For(choice.Options);
        double baseH = MechanicalKey.Depth(choice.Options, 38, depth.BasePx);
        double baseTop = MechanicalKey.Active(choice.Options) ? 0 : Math.Min(2, baseH);
        var dishLight = SoftKeyKeyDesign.KeyFaceDishLight;
        var dishDark = SoftKeyKeyDesign.KeyFaceDishDark;
        var text = Ink(SoftKeyKeyDesign.PrimaryText);
        var secondary = Ink(SoftKeyKeyDesign.SecondaryText);
        var accent = Ink(SoftKeyKeyDesign.SlateAccentText);
        var pressIndicator = Ink(lightLetters ? SoftKeyKeyDesign.LetterKeyPressedText : SoftKeyKeyDesign.KeyActiveIndicator);
        var selected = Ink(SoftKeyKeyDesign.KeyHeld);
        var enter = Ink(SoftKeyKeyDesign.EnterFace);
        var enterSkirt = Ink(SoftKeyKeyDesign.EnterShadow);
        var dot = Ink(SoftKeyKeyDesign.StatusReadyDot);
        var line = new Pen(Ink(SoftKeyKeyDesign.Outline), 1.15);
        var active = new Pen(Ink(SoftKeyKeyDesign.SlateOutline), 1.5);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            void Box(Brush fill, Rect r, double radius, Pen outline = null)
                => dc.DrawRoundedRectangle(fill, outline, r, radius, radius);
            void KeyBox(Brush fill, Rect r, double radius, Pen outline, bool wall = false, bool emphasized = false)
            {
                if (MechanicalKey.Active(choice.Options))
                {
                    MechanicalKey.Draw(dc, r, choice.Options, wall, fill, outline?.Brush, !wall && emphasized);
                    return;
                }
                radius = KeyCapBorder.Radius(choice.Options, radius);
                Box(fill, r, radius, outline);
                KeyCapBorder.Paint(dc, r, radius, choice.Options, wall);
                if (!wall && emphasized && outline != null)
                {
                    var strokeRect = r;
                    strokeRect.Inflate(-0.75, -0.75);
                    double strokeRadius = Math.Max(0, radius - 0.75);
                    dc.DrawRoundedRectangle(null, new Pen(outline.Brush, 1.5), strokeRect, strokeRadius, strokeRadius);
                }
            }
            double sheen = KeyCapBorder.Sheen(choice.Options);
            void Label(string value, Rect r, double size, Brush ink, bool bold = false, bool topLeft = false)
            {
                var type = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                    bold || boldLegends ? FontWeights.Bold : FontWeights.SemiBold, FontStretches.Normal);
                var run = new FormattedText(value, CultureInfo.GetCultureInfo("sv-SE"), FlowDirection.LeftToRight,
                    type, topLeft ? size * 0.85 : size, ink, 1);
                if (run.Width > r.Width - 3) run.SetFontSize(size * (r.Width - 3) / run.Width);
                double xPos = topLeft ? r.X + 6 : r.X + (r.Width - run.Width) / 2;
                double yPos = topLeft ? r.Y + 3 : r.Y + (r.Height - run.Height) / 2;
                dc.DrawText(run, new Point(xPos, yPos));
            }
            Box(surface, new Rect(0, 0, 940, 408), 12, line);
            Box(title, new Rect(1, 1, 938, 40), 11);
            Label("SoftKey", new Rect(12, 0, 78, 40), 16, text, true);
            Box(selected, new Rect(97, 8, 177, 24), 12);
            dc.DrawEllipse(dot, null, new Point(110, 20), 4, 4);
            Label(settings.AutoClick ? $"Autoklick · {settings.DwellMs} ms" : "Autoklick av",
                new Rect(117, 6, 148, 28), 14, accent);
            Box(line.Brush, new Rect(445, 18, 50, 5), 2);
            Label("−       ×", new Rect(847, 0, 84, 40), 20, secondary);
            Label("Arkiv      Tangentbord      Visa      Mus", new Rect(13, 47, 318, 44), 16, text);
            var symbols = new[] { DragKeySymbol.AutoClick, DragKeySymbol.RightClick, DragKeySymbol.DoubleClick,
                DragKeySymbol.LeftDrag, DragKeySymbol.RightDrag, DragKeySymbol.MiddleDrag, DragKeySymbol.Keyboard,
                DragKeySymbol.WindowHeader, DragKeySymbol.KeyboardToTop, DragKeySymbol.Undock, DragKeySymbol.Power }
                .Where(s => (s != DragKeySymbol.RightDrag || settings.RightDragEnabled)
                    && (s != DragKeySymbol.MiddleDrag || settings.MiddleDragEnabled)).ToArray();
            double x = 925 - symbols.Length * 39;
            Box(tray, new Rect(x - 5, 48, 935 - x, 43), 9);
            foreach (var symbol in symbols)
            {
                bool on = symbol == DragKeySymbol.AutoClick && settings.AutoClick;
                Box(on ? selected : face, new Rect(x, 53, 34, 33), 6, on ? active : line);
                dc.DrawImage(DragKeySymbols.Draw(symbol, false, preview: choice), new Rect(x + 6, 58, 22, 22));
                x += 39;
            }
            Box(suggestionFace, new Rect(12, 101, 125, 265), 10, suggestionLine);
            dc.DrawGeometry(null, new Pen(accent, 2), Geometry.Parse("M65,202 V208 M62,205 H68 M72,205 H86 M62,213 H86 M62,221 H80"));
            Label("Ordförslag", new Rect(12, 232, 125, 34), 16, secondary);
            Box(tray, new Rect(147, 101, 780, 265), 9);
            var rows = KeyboardLayout.DesktopRows;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                double unit = 710 / row.Sum(k => k.W);
                x = 153;
                double y = 107 + 43 * i;
                foreach (var key in row)
                {
                    bool shift = key.Label == "Sft", primary = key.Label == "Enter", esc = key.Label == "Esc" && accentEsc;
                    bool hoverDemo = key.Label == "g", pressDemo = key.Label == "h";
                    bool letter = KeyboardLayout.IsPrintable(key) || key.Label == "Space";
                    var r = new Rect(x, y, unit * key.W - 5, 38);
                    if (baseH > 0)
                        KeyBox(primary ? enterSkirt : esc ? escSkirt : hoverDemo ? letterHoverSkirt : letter ? keySkirt : modSkirt,
                            new Rect(r.X, r.Y + baseTop, r.Width, r.Height - baseTop), 6, baseH >= 2 ? baseRim : null, wall: true);
                    double travel = shift ? depth.LatchTravelY : pressDemo ? depth.PressTravelY : 0;
                    var capRect = new Rect(r.X, r.Y + travel, r.Width, r.Height - baseH);
                    var capFill = primary ? enter : esc ? escFace : shift ? selected
                        : pressDemo ? letterPress : hoverDemo ? letterHover
                        : letter ? letterKey : key.Mod ? modifierKey : functionKey;
                    var capPen = shift ? active : esc ? null : pressDemo ? letterPressLine : hoverDemo ? letterHoverLine : letter ? keyLine : modKeyLine;
                    KeyBox(capFill, capRect, 5.5, capPen, emphasized: shift || pressDemo || hoverDemo);
                    if (sheen > 0 && !pressDemo)
                    {
                        dc.PushOpacity(sheen);
                        Box(primary || esc || (!letter && choice.Dark) || (letter && !lightLetters) ? dishDark : dishLight, capRect, 5);
                        dc.Pop();
                    }
                    string name = key.Label switch
                    {
                        "Sft" => "Shift", "Ctl" => "Ctrl", "Cap" => "Caps", "Win" => "⊞", "Menu" => "☰",
                        "Pse" => "Pause", "BkSp" => "⌫", "§" => "½", "+" => "?", "´" => "`", "¨" => "^",
                        "'" => "*", "<" => ">", "," => ";", "." => ":", "-" => "_",
                        _ => key.Label.Length == 1 ? key.Label.ToUpperInvariant() : key.Label
                    };
                    if (i == 1 && key.Label.Length == 1 && key.Label[0] is >= '0' and <= '9')
                        name = "=!\"#¤%&/()"[key.Label[0] - '0'].ToString();
                    string corner = key.Label switch
                    {
                        "2" => "@", "3" => "£", "4" => "$", "5" or "e" => "€", "7" => "{", "8" => "[",
                        "9" => "]", "0" => "}", "+" => "\\", "¨" => "~", "<" => "|", "m" => "µ", _ => null
                    };
                    if (corner != null && settings.SecondaryKeyLegendsEnabled && settings.SecondaryAltGrLegendsEnabled)
                        Label(corner, new Rect(capRect.Right - 15, capRect.Bottom - 15, 15, 15), 11, cornerAltGr);
                    var capInk = primary || esc ? Brushes.White : shift ? accent
                        : pressDemo ? letterPressText : hoverDemo ? letterHoverText
                        : letter ? letterText : modText;
                    bool hasShiftNum = i == 1 && key.Label.Length == 1 && key.Label[0] is >= '0' and <= '9';
                    bool alignTopLeft = topLeftLegends && letter && name.Length == 1 && key.Label != "Space" && !hasShiftNum;
                    Label(name, capRect, letter ? 16 : 13, capInk, letter || primary || esc, alignTopLeft);
                    if (homingMarks && key.Label is "f" or "j") Box(homing, new Rect(capRect.X + capRect.Width / 2 - 6, capRect.Bottom - 5, 12, 2), 1);
                    if (shift) Box(accent, new Rect(capRect.X + capRect.Width / 2 - 9, capRect.Bottom - 4.5, 18, 2), 1);
                    if (pressDemo) Box(pressIndicator, new Rect(capRect.X + capRect.Width / 2 - 8, capRect.Bottom - 5, 16, 2), 1);
                    x += unit * key.W;
                }
                var nav = new Rect(865, y, 56, 38);
                if (baseH > 0)
                    KeyBox(modSkirt, new Rect(nav.X, nav.Y + baseTop, nav.Width, nav.Height - baseTop), 6, baseH >= 2 ? baseRim : null, wall: true);
                var navCap = new Rect(nav.X, nav.Y, nav.Width, nav.Height - baseH);
                KeyBox(functionKey, navCap, 5.5, modKeyLine);
                if (sheen > 0)
                {
                    dc.PushOpacity(sheen);
                    Box(choice.Dark ? dishDark : dishLight, navCap, 5);
                    dc.Pop();
                }
                Label(new[] { "Ins", "Del", "Home", "End", "PgUp", "PgDn" }[i], navCap, 13, modText);
            }
            dc.DrawEllipse(dot, null, new Point(23, 386), 5, 5);
            Label("Redo", new Rect(31, 369, 51, 34), 15, text);
            Label("Svensk ISO", new Rect(822, 369, 106, 34), 14, secondary);
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
