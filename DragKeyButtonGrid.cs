using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

sealed class DragKeyButtonGrid : UniformGrid
{
    double separatorX;
    double groupGap = Settings.DefaultDragKeyGroupGap;

    public double GroupGap
    {
        get => groupGap;
        set
        {
            double clamped = Math.Max(0, value);
            if (groupGap == clamped) return;
            groupGap = clamped;
            InvalidateMeasure();
            InvalidateArrange();
        }
    }

    public UIElement WindowControlsStart { get; set; }

    bool HasGroupGap => Rows == 1 && groupGap > 0 && WindowControlsStart is { Visibility: not Visibility.Collapsed };

    protected override Size MeasureOverride(Size constraint)
    {
        if (!HasGroupGap) return base.MeasureOverride(constraint);

        var desired = base.MeasureOverride(new Size(Math.Max(0, constraint.Width - groupGap), constraint.Height));
        return new Size(desired.Width + groupGap, desired.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (!HasGroupGap)
        {
            SetSeparator(0);
            return base.ArrangeOverride(size);
        }

        int count = 0;
        foreach (UIElement child in InternalChildren)
            if (child.Visibility != Visibility.Collapsed) count++;

        double gap = Math.Min(groupGap, size.Width);
        double width = (size.Width - gap) / Math.Max(1, count);
        double left = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            if (child == WindowControlsStart)
            {
                SetSeparator(gap >= 3 && left > 0 ? left + gap / 2 : 0);
                left += gap;
            }
            child.Arrange(new Rect(left, 0, width, size.Height));
            left += width;
        }
        return size;
    }

    void SetSeparator(double x)
    {
        if (separatorX == x) return;
        separatorX = x;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        // Keep the divider inside the existing gap, without taking space from the dwell targets.
        if (separatorX <= 0 || RenderSize.Height <= 10) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        dc.DrawRectangle(SoftKeyKeyDesign.Outline, null,
            new Rect(Math.Floor(separatorX * scale) / scale, 5, 1 / scale, RenderSize.Height - 10));
    }
}
