using System;
using System.Windows;

static class SignInPlacement
{
    // Windows owns the sign-in surface. Reserve a middle zone when the field's
    // actual bounds are unavailable, including space for the options below it.
    internal static Rect ReservedArea(Rect screen) => new(
        screen.Left + Math.Floor(screen.Width * 0.18), screen.Top + Math.Floor(screen.Height * 0.30),
        Math.Ceiling(screen.Width * 0.64), Math.Ceiling(screen.Height * 0.33));

    internal static Rect Fit(Rect screen, Size keys, Size frame, Size minimum, bool reserveMiddle = true)
    {
        if (screen.Width <= 0 || screen.Height <= 0 || keys.Width <= 0 || keys.Height <= 0) return Rect.Empty;
        var reserved = ReservedArea(screen);
        // Prefer the bottom edge when two positions keep the same key size.
        var slots = reserveMiddle ? new[]
        {
            new Rect(screen.Left, reserved.Bottom, screen.Width, screen.Bottom - reserved.Bottom),
            new Rect(screen.Left, screen.Top, screen.Width, reserved.Top - screen.Top),
            new Rect(screen.Left, screen.Top, reserved.Left - screen.Left, screen.Height),
            new Rect(reserved.Right, screen.Top, screen.Right - reserved.Right, screen.Height)
        } : new[] { screen };

        Rect best = Rect.Empty;
        double bestScale = 0;
        foreach (var slot in slots)
        {
            if (slot.Width < minimum.Width || slot.Height < minimum.Height) continue;
            double scale = Math.Min(1, Math.Min((slot.Width - frame.Width) / keys.Width, (slot.Height - frame.Height) / keys.Height));
            if (scale <= bestScale) continue;
            double width = Math.Max(minimum.Width, Math.Round(frame.Width + keys.Width * scale));
            double height = Math.Max(minimum.Height, Math.Round(frame.Height + keys.Height * scale));
            best = new Rect(slot.Left + Math.Floor((slot.Width - width) / 2), slot.Bottom - height, width, height);
            bestScale = scale;
        }
        return best;
    }
}
