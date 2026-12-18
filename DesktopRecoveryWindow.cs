using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

// Runs in the signed startup helper and remains usable with a stalled keyboard dispatcher.
sealed partial class DesktopRecoveryWindow : Window
{
    const string RestartOutline = "M 3.5,10 A 6.5,6.5 0 1 1 10,16.5 M 3.5,5.5 V 10 H 8";
    readonly DwellTracker dwell = new();
    readonly ProgressBar dwellBar = new()
    {
        Height = 5, Minimum = 0, Maximum = 1, Value = 0,
        Foreground = SoftKeyPopupDesign.Accent, Background = SoftKeyPopupDesign.ActionSurface,
        Template = SoftKeyPopupDesign.ProgressTemplate, BorderThickness = new Thickness(0),
        Margin = new Thickness(0, 10, 0, 0)
    };
    bool armed;
    internal bool OpenedWindowsKeyboard { get; private set; }

    public DesktopRecoveryWindow(Func<bool> stillUnresponsive, Func<bool> restart, int dwellMs, int jitterPx,
        Func<bool> openWindowsKeyboard = null)
    {
        Title = "Starta om SoftKey?";
        SoftKeyPopupDesign.ConfigureWindow(this);
        ShowInTaskbar = false;
        Topmost = true;

        var heading = new TextBlock
        {
            Text = "SoftKey svarar inte",
            FontSize = 14, FontWeight = FontWeights.SemiBold,
            Foreground = SoftKeyPopupDesign.PrimaryText, TextWrapping = TextWrapping.Wrap
        };
        var description = SoftKeyPopupDesign.PromptCard(SoftKeyPopupDesign.ActionSurface, SoftKeyPopupDesign.Accent,
            RestartOutline, heading, openWindowsKeyboard == null
                ? "Vila pekaren på OK för att starta om. Osparade ändringar i SoftKey kan försvinna."
                : "SoftKey har låst sig igen. Öppna Windows skärmtangentbord eller välj OK för att starta om SoftKey. Vid omstart kan osparade ändringar försvinna.");
        var error = new TextBlock
        {
            Foreground = SoftKeyPopupDesign.ErrorText,
            TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0)
        };
        var content = new StackPanel();
        content.Children.Add(description);
        content.Children.Add(dwellBar);
        content.Children.Add(error);

        var cancel = SoftKeyButtonDesign.Action("Avbryt");
        cancel.IsCancel = cancel.IsDefault = true;
        var confirm = SoftKeyButtonDesign.Action("OK", true);
        confirm.MinHeight = cancel.MinHeight = 42;
        cancel.Click += (_, _) => Close();
        confirm.Click += (_, _) => Confirm();
        var actions = SoftKeyButtonDesign.Row(cancel, confirm);
        Button fallback = null;
        if (openWindowsKeyboard != null)
        {
            fallback = SoftKeyButtonDesign.Action("Windows skärmtangentbord");
            fallback.Width = 178;
            fallback.MinHeight = 42;
            fallback.Click += (_, _) => OpenFallback();
            actions.Children.Insert(1, fallback);
        }
        Content = SoftKeyPopupDesign.Frame(Title,
            SoftKeyPopupDesign.Sections(430, content, actions), Close, () => DragMove());

        MonitorButtons(stillUnresponsive, dwellMs, jitterPx, confirm, fallback, cancel);

        void Confirm()
        {
            if (!stillUnresponsive()) { Close(); return; }
            if (restart()) DialogResult = true;
            else ShowError("SoftKey kunde inte startas om. Försök igen.");
        }

        void OpenFallback()
        {
            if (!stillUnresponsive()) { Close(); return; }
            OpenedWindowsKeyboard = openWindowsKeyboard();
            if (OpenedWindowsKeyboard) Close();
            else ShowError("Windows skärmtangentbord kunde inte öppnas. Försök igen eller välj OK för att starta om SoftKey.");
        }

        void ShowError(string message)
        {
            error.Text = message;
            error.Visibility = Visibility.Visible;
        }
    }

    void Disarm()
    {
        armed = false;
        dwell.Reset();
        dwellBar.Value = 0;
    }

    void MonitorButtons(Func<bool> needed, int dwellMs, int jitterPx, params Button[] buttons)
    {
        var resilience = new SoftKeyResilience(_ => Disarm());
        void OnDispatcherException(object _, DispatcherUnhandledExceptionEventArgs args)
        {
            if (resilience.TryRecover(args.Exception)) args.Handled = true;
        }

        var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(120) };
        timer.Tick += (_, _) =>
        {
            try
            {
                if (!needed()) { Close(); return; }
                if (!Native.GetCursorPos(out var point) || Native.LeftMouseButtonDown) { Disarm(); return; }
                Button over = null;
                if (Native.IsWindowAt(point, new WindowInteropHelper(this).Handle))
                {
                    foreach (var button in buttons)
                    {
                        if (button is not { IsVisible: true, IsEnabled: true } || !Contains(button, point)) continue;
                        over = button;
                        break;
                    }
                }
                ObserveDwell(over, point, Environment.TickCount64, dwellMs, jitterPx);
            }
            catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
            {
                Disarm();
            }
        };
        Loaded += (_, _) =>
        {
            Dispatcher.UnhandledException += OnDispatcherException;
            timer.Start();
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            Dispatcher.UnhandledException -= OnDispatcherException;
        };
    }

    internal void ObserveDwell(Button over, Native.POINT point, double now, int dwellMs, int jitterPx)
    {
        // Require a fresh entry onto a button after the prompt appears.
        if (dwell.ResetIfPointerSamplesPaused(now)) Disarm();
        if (over == null)
        {
            armed = true;
            dwell.ObserveMovement(point.X, point.Y, jitterPx, now);
            dwell.Reset();
            dwellBar.Value = 0;
            return;
        }
        if (!armed || !over.IsEnabled || !over.IsVisible) return;
        int requiredDwellMs = Math.Max(1500, dwellMs);
        if (!dwell.Update(point.X, point.Y, DwellTarget.SoftKeyControl, now, requiredDwellMs, jitterPx, false, over))
        {
            dwellBar.Value = dwell.Progress(now, requiredDwellMs);
            return;
        }
        dwellBar.Value = 1;
        dwell.Complete(now, false);
        over.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static bool Contains(Button button, Native.POINT point)
        => new Rect(button.RenderSize).Contains(button.PointFromScreen(new Point(point.X, point.Y)));
}
