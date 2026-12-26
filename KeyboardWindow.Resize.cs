using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

partial class KeyboardWindow
{
    WindowResizeEdges windowResizeEdges;
    Size windowResizeMinimum;
    Rect windowResizePosition;
    Size dragKeyReferenceSize;
    double dragKeyScale = 1;
    bool keyboardTextResizePending;
    readonly ResizePreview resizePreview = new();

    // Keep the live deck (including hit testing) at its measured size while
    // dragging. The menu, suggestions and dock still lay out independently.
    sealed class ResizePreview : Decorator
    {
        Size original;
        ScaleTransform scale;

        public void Begin()
        {
            if (scale != null || Child is not { IsVisible: true } deck ||
                deck.RenderSize.Width <= 0 || deck.RenderSize.Height <= 0) return;
            original = deck.RenderSize;
            scale = new ScaleTransform();
        }

        public void End()
        {
            if (scale == null) return;
            bool scaled = Child.RenderTransform == scale;
            scale = null;
            if (!scaled) return;
            Child.ClearValue(RenderTransformProperty);
            InvalidateMeasure();
            // Finish before the caller persists the keyboard area.
            UpdateLayout();
        }

        protected override Size MeasureOverride(Size constraint)
        {
            if (scale == null) return base.MeasureOverride(constraint);
            Child.Measure(original);
            return new Size(Math.Min(original.Width, constraint.Width), Math.Min(original.Height, constraint.Height));
        }

        protected override Size ArrangeOverride(Size size)
        {
            if (scale == null) return base.ArrangeOverride(size);
            Child.Arrange(new Rect(original));
            scale.ScaleX = size.Width / original.Width;
            scale.ScaleY = size.Height / original.Height;
            if (Child.RenderTransform != scale) Child.RenderTransform = scale;
            return size;
        }
    }

    void RestoreDragKeyResizeReference()
    {
        dragKeyReferenceSize = new Size(Width, Height + hiddenHeaderHeight);
        if (secureMode) return;
        // A restart must use the same reference as the previous resize, or the dock
        // returns to 100% and the space left for the keys changes.
        if (cfg.DragKeyResizeReference is { } saved)
            dragKeyReferenceSize = new Size(saved.Width, saved.Height);
        else
            cfg.DragKeyResizeReference = new DragKeyResizeReference(dragKeyReferenceSize.Width, dragKeyReferenceSize.Height);
    }

    void UpdateKeyboardTextForSize()
    {
        // Key legends still fit to the available space. Reapply their shared base
        // size after the gesture to avoid a second layout pass on every step.
        keyboardTextResizePending = nativeWindowMove || windowResizeEdges != WindowResizeEdges.None;
        if (!keyboardTextResizePending) ScaleText(keyboardKeyGrid);
    }

    void CompleteKeyboardTextResize()
    {
        if (!nativeWindowMove && windowResizeEdges == WindowResizeEdges.None) resizePreview.End();
        if (keyboardTextResizePending) UpdateKeyboardTextForSize();
    }

    bool BeginWindowResize(WindowResizeEdges edges, Native.POINT point)
    {
        if (WindowResizeGeometry.Target(edges) == DwellTarget.None || !BeginWindowDragCore(this, point, resizing: true)) return false;
        windowResizeEdges = edges;
        resizePreview.Begin();
        var transform = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
        Vector minimum = transform.Transform(new Vector(MinWidth, MinHeight));
        windowResizeMinimum = new Size(Math.Ceiling(minimum.X), Math.Ceiling(minimum.Y));
        windowResizePosition = new Rect(windowDragBounds.Left, windowDragBounds.Top,
            windowDragBounds.Right - windowDragBounds.Left, windowDragBounds.Bottom - windowDragBounds.Top);
        RefreshDragKey();
        return true;
    }

    bool UpdateWindowResize(Native.POINT point)
    {
        var original = new Rect(windowDragBounds.Left, windowDragBounds.Top,
            windowDragBounds.Right - windowDragBounds.Left, windowDragBounds.Bottom - windowDragBounds.Top);
        Rect bounds = WindowResizeGeometry.Resize(original, windowResizeEdges,
            new Vector(point.X - windowDragPointer.X, point.Y - windowDragPointer.Y), windowResizeMinimum);
        if (bounds == windowResizePosition) return true;
        bool changed = Native.ResizeWithoutActivation(windowDragHandle, (int)bounds.X, (int)bounds.Y,
            (int)bounds.Width, (int)bounds.Height);
        if (changed) windowResizePosition = bounds;
        else { CancelMouseAction(); ReportInputResult(false); }
        return changed;
    }

    void RememberKeyboardSize()
    {
        if (WindowState != WindowState.Normal || changingDragKeyDock || bottomPreview != null || changingKeyboardHeader || signInParked || signInPinMode) return;
        RefreshDragKeyScale();
        cfg.WindowWidth = ActualWidth - DockWidth(cfg.DragKeyPlacement);
        cfg.WindowHeight = NormalKeyboardHeight - DockHeight(cfg.DragKeyPlacement);
    }

    void RefreshDragKeyScale()
    {
        if (signInParked || signInPinMode) return;
        double scale = WindowResizeGeometry.PanelScale(new Size(ActualWidth, NormalKeyboardHeight), dragKeyReferenceSize);
        if (Math.Abs(dragKeyScale - scale) < 0.00001) return;
        dragKeyScale = scale;
        dragKeyWin?.SetDockScale(scale);
        if (IsDragKeyDocked) PlaceDragKeyHost(dragKeyDockHost, cfg.DragKeyPlacement, SavedDockPosition(cfg.DragKeyPlacement));
        if (dragKeyDockPreview?.IsVisible == true)
        {
            dragKeyDockPreview.SetDockScale(ToolbarDockScale);
            PlaceDragKeyHost(dragKeyDockPreview, dragKeyPreviewPlacement, dragKeyPreviewPosition);
        }
    }
}
