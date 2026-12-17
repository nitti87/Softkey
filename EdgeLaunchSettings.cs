using System;
using System.Globalization;

enum EdgeLaunchPosition
{
    TopLeft = 0, Top = 1, TopRight = 2, Left = 3,
    Right = 4, BottomLeft = 5, Bottom = 6, BottomRight = 7
}

sealed record EdgeLaunchSettings(EdgeLaunchPosition Position, int SizePercent)
{
    public const int MinSize = 1, MaxSize = 20;
    public const int MinHold = 1000, MaxHold = 4000, HoldStep = 250;
    public int HoldMilliseconds { get; init; } = 2000;
    public bool MovementTolerance { get; init; } = true;
    public bool PlayStartupSound { get; init; }
    public static readonly EdgeLaunchSettings Default = new(EdgeLaunchPosition.TopRight, 6);

    public EdgeLaunchSettings Normalize() => this with
    {
        Position = Enum.IsDefined(Position) ? Position : Default.Position,
        SizePercent = Math.Clamp(SizePercent, MinSize, MaxSize),
        HoldMilliseconds = (Math.Clamp(HoldMilliseconds, MinHold, MaxHold) + HoldStep / 2) / HoldStep * HoldStep
    };

    internal static string Seconds(int ms) =>
        (ms / 1000.0).ToString("0.0#", CultureInfo.GetCultureInfo("sv-SE")) + " s";

    public Native.RECT Target(Native.RECT area)
    {
        int width = area.Right - area.Left, height = area.Bottom - area.Top;
        int depth = Math.Max(1, (int)Math.Round(Math.Min(width, height) * SizePercent / 100.0));
        return Position switch
        {
            EdgeLaunchPosition.Top or EdgeLaunchPosition.Bottom => Align(area, Math.Min(width, depth * 4), depth),
            EdgeLaunchPosition.Left or EdgeLaunchPosition.Right => Align(area, depth, Math.Min(height, depth * 4)),
            _ => Align(area, depth, depth)
        };
    }

    public Native.RECT Align(Native.RECT area, int width, int height)
    {
        int x = Position switch
        {
            EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.Left or EdgeLaunchPosition.BottomLeft => area.Left,
            EdgeLaunchPosition.TopRight or EdgeLaunchPosition.Right or EdgeLaunchPosition.BottomRight => area.Right - width,
            _ => area.Left + (area.Right - area.Left - width) / 2
        };
        int y = Position switch
        {
            EdgeLaunchPosition.TopLeft or EdgeLaunchPosition.Top or EdgeLaunchPosition.TopRight => area.Top,
            EdgeLaunchPosition.BottomLeft or EdgeLaunchPosition.Bottom or EdgeLaunchPosition.BottomRight => area.Bottom - height,
            _ => area.Top + (area.Bottom - area.Top - height) / 2
        };
        return new Native.RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
    }

    public static bool Contains(Native.RECT target, Native.POINT point, int margin = 0) =>
        point.X >= target.Left - margin && point.X < target.Right + margin
        && point.Y >= target.Top - margin && point.Y < target.Bottom + margin;
}

sealed record EdgeLaunchConfiguration(bool Enabled, EdgeLaunchSettings Settings);
