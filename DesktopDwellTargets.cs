using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;

// Synchronous hit testing for SoftKey's own WPF controls across desktop and sign-in.
static class DesktopDwellTargets
{
    public static object FindLocal(Native.POINT point, FrameworkElement wordMenuAnchor)
    {
        var handle = Native.WindowFromPoint(point);
        if (HwndSource.FromHwnd(handle)?.RootVisual is not UIElement root) return handle;
        var hit = root.InputHitTest(root.PointFromScreen(new Point(point.X, point.Y))) as DependencyObject;
        for (var node = hit; node != null; node = Parent(node))
        {
            if (node == wordMenuAnchor) return node;
            if (node is ButtonBase or TextBoxBase or PasswordBox or ListBoxItem or ComboBox or ComboBoxItem or MenuItem or TabItem or Thumb)
                return (node, ((FrameworkElement)node).DataContext);
        }
        // Distinguish the native caption buttons as well as the empty part of each WPF window.
        return (handle, hit == null ? Native.HitTestAt(point, handle) : 1);
    }

    static DependencyObject Parent(DependencyObject node)
    {
        if (node is Visual or Visual3D) return VisualTreeHelper.GetParent(node);
        return (node is ContentElement content ? ContentOperations.GetParent(content) : null)
            ?? LogicalTreeHelper.GetParent(node);
    }
}
