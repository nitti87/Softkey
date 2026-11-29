using System;

enum EdgeLaunchPosition
{
    TopLeft = 0, Top = 1, TopRight = 2, Left = 3,
    Right = 4, BottomLeft = 5, Bottom = 6, BottomRight = 7
}

sealed record EdgeLaunchSettings(EdgeLaunchPosition Position, int SizePercent)
{
    public const int MinSize = 1, MaxSize = 20;
    public static readonly EdgeLaunchSettings Default = new(EdgeLaunchPosition.TopRight, 6);

    public EdgeLaunchSettings Normalize() => new(
        Enum.IsDefined(Position) ? Position : Default.Position,
        Math.Clamp(SizePercent, MinSize, MaxSize));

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

    public static bool Contains(Native.RECT target, Native.POINT point) =>
        point.X >= target.Left && point.X < target.Right && point.Y >= target.Top && point.Y < target.Bottom;
}

sealed record EdgeLaunchConfiguration(bool Enabled, EdgeLaunchSettings Settings);
