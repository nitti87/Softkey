using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class ProfileRestoreProgressWindow : Window
{
    const string RestoreSyncGlyph = "M 3.5,9.5 A 6.5,6.5 0 0 1 15,5.2 L 16.8,7 M 16.8,3.2 V 7 H 13 M 16.5,10.5 A 6.5,6.5 0 0 1 5,14.8 L 3.2,13 M 3.2,16.8 V 13 H 7";

    static readonly (ProfileBackupParts Part, string ShortLabel)[] OrderedParts =
    [
        (ProfileBackupParts.Autoclick, "Autoklick"),
        (ProfileBackupParts.KeyboardAndDragKey, "Tangentbord & DragKey"),
        (ProfileBackupParts.StartupAndEdge, "Startup & kantstart"),
        (ProfileBackupParts.Words, "Ordlista"),
        (ProfileBackupParts.SavedTexts, "Lösenord & kontakter")
    ];

    readonly Window keyboard;
    readonly Window ownerDialog;
    readonly Border stepBadge;
    readonly TextBlock titleText = new()
    {
        Text = "Återställer säkerhetskopia…",
        FontSize = 15,
        FontWeight = FontWeights.SemiBold,
        Foreground = SoftKeyPopupDesign.PrimaryText,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };
    readonly TextBlock stepCounterText = new()
    {
        FontSize = 11,
        FontWeight = FontWeights.SemiBold,
        Foreground = SoftKeyPopupDesign.PrimaryText
    };
    readonly TextBlock detailText = new()
    {
        FontSize = 12.5,
        Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 6, 0, 0)
    };
    readonly TextBlock windowsPromptHint = new()
    {
        Text = "Bekräfta i Windows om du får frågan.",
        FontSize = 11.5,
        FontWeight = FontWeights.Medium,
        Foreground = SoftKeyPopupDesign.ActionText,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 4, 0, 0),
        Visibility = Visibility.Collapsed
    };
    readonly ProgressBar progressBar = new()
    {
        Minimum = 0,
        Maximum = 100,
        Height = 6,
        Margin = new Thickness(0, 10, 0, 9),
        Background = SoftKeyPopupDesign.ActionSurface,
        Foreground = SoftKeyPopupDesign.Accent,
        BorderThickness = new Thickness(0),
        Template = SoftKeyPopupDesign.ProgressTemplate
    };
    readonly WrapPanel chipsPanel = new()
    {
        Orientation = Orientation.Horizontal
    };
    readonly Dictionary<ProfileBackupParts, (Border Chip, TextBlock Label)> chips = new();

    UIElement coveredContent;
    double originalOpacity;
    bool closed;

    public ProfileRestoreProgressWindow(Window dialog, ProfileBackupParts selectedParts)
    {
        ownerDialog = dialog;
        keyboard = dialog?.Owner ?? dialog;
        Title = "Återställer säkerhetskopia…";
        Owner = keyboard;
        Topmost = keyboard?.Topmost == true;
        ShowActivated = ShowInTaskbar = Focusable = false;
        SoftKeyPopupDesign.ConfigureWindow(this);
        AllowsTransparency = false;
        Background = SoftKeyPopupDesign.DialogSurface;
        SizeToContent = SizeToContent.Manual;
        WindowStartupLocation = WindowStartupLocation.Manual;
        if (keyboard != null)
        {
            Left = keyboard.Left;
            Top = keyboard.Top;
            Width = Math.Max(320, keyboard.ActualWidth);
            Height = Math.Max(180, keyboard.ActualHeight);
        }
        SourceInitialized += (_, _) => Native.NoActivate(new WindowInteropHelper(this).Handle);

        AutomationProperties.SetLiveSetting(detailText, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(progressBar, Title);

        var icon = new Path
        {
            Data = Geometry.Parse(RestoreSyncGlyph),
            Stroke = SoftKeyPopupDesign.ActionText,
            StrokeThickness = 1.6,
            Width = 17, Height = 17, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var iconTile = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(8),
            Background = SoftKeyPopupDesign.ActionSurface,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = icon
        };
        DockPanel.SetDock(iconTile, Dock.Left);

        stepBadge = new Border
        {
            Background = SoftKeyPopupDesign.DialogFooter,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 1.5, 8, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Child = stepCounterText
        };
        DockPanel.SetDock(stepBadge, Dock.Right);

        var headerRow = new DockPanel
        {
            Children = { iconTile, stepBadge, titleText }
        };

        foreach (var (part, shortLabel) in OrderedParts)
        {
            if (!selectedParts.HasFlag(part)) continue;
            var chipText = new TextBlock
            {
                Text = "○ " + shortLabel,
                FontSize = 11,
                Foreground = SoftKeyPopupDesign.SecondaryText
            };
            var chip = new Border
            {
                Background = SoftKeyPopupDesign.DialogSurface,
                BorderBrush = SoftKeyPopupDesign.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2.5),
                Margin = new Thickness(0, 0, 6, 5),
                Child = chipText
            };
            chips.Add(part, (chip, chipText));
            chipsPanel.Children.Add(chip);
        }

        var card = new Border
        {
            MaxWidth = 472,
            Margin = new Thickness(18, 12, 18, 12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = SoftKeyPopupDesign.CardSurface,
            BorderBrush = SoftKeyPopupDesign.CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SoftKeyPopupDesign.CardCornerRadius),
            Padding = new Thickness(16, 13, 16, 10),
            Child = new StackPanel
            {
                Children = { headerRow, detailText, windowsPromptHint, progressBar, chipsPanel }
            }
        };

        Content = new Grid { Children = { card } };

        Loaded += (_, _) =>
        {
            if (keyboard != null)
            {
                keyboard.SizeChanged += KeyboardResized;
                keyboard.LocationChanged += KeyboardMoved;
                PositionCover();
                coveredContent = keyboard.Content as UIElement;
                if (coveredContent != null)
                {
                    originalOpacity = coveredContent.Opacity;
                    coveredContent.SetCurrentValue(OpacityProperty, 0.0);
                }
            }
            if (ownerDialog != null) ownerDialog.Closed += OwnerDialogClosed;
        };
        Closed += (_, _) =>
        {
            closed = true;
            if (keyboard != null)
            {
                keyboard.SizeChanged -= KeyboardResized;
                keyboard.LocationChanged -= KeyboardMoved;
            }
            if (ownerDialog != null) ownerDialog.Closed -= OwnerDialogClosed;
            RestoreKeyboardContent();
        };
    }

    void SetStepBadge(string text)
    {
        stepCounterText.Text = text ?? "";
        stepBadge.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void ReportStep(int stepNumber, int totalSteps, ProfileBackupParts activePart,
        ProfileBackupParts completedParts, string message, bool showWindowsHint = false)
    {
        SetStepBadge(totalSteps > 0 ? $"Steg {Math.Clamp(stepNumber, 1, totalSteps)} av {totalSteps}" : "");
        detailText.Text = message;
        windowsPromptHint.Visibility = showWindowsHint ? Visibility.Visible : Visibility.Collapsed;
        progressBar.IsIndeterminate = false;
        double completedRatio = totalSteps > 0 ? ((stepNumber - 1) + 0.35) / totalSteps * 100.0 : 50;
        progressBar.Value = Math.Clamp(completedRatio, 8, 96);
        UpdateChipStates(activePart, completedParts);
        PositionCover();
    }

    internal void ReportSignIn(ProfileBackupParts completedParts)
    {
        titleText.Text = "Sparar för Windows-inloggningen…";
        SetStepBadge("Inloggning");
        detailText.Text = "Kontrollerar att Windows har sparat inställningarna.";
        windowsPromptHint.Visibility = Visibility.Visible;
        progressBar.IsIndeterminate = true;
        UpdateChipStates(ProfileBackupParts.None, completedParts);
        PositionCover();
    }

    internal void ReportCompleted(int totalSteps, ProfileBackupParts completedParts, ProfileRestoreResult result)
    {
        var pending = result.PendingSignInParts;
        bool partial = pending != ProfileBackupParts.None;
        titleText.Text = partial ? "Säkerhetskopian är delvis återställd" : "Säkerhetskopian är återställd";
        SetStepBadge(partial ? "Inloggning kvar" : totalSteps > 0 ? $"{totalSteps} av {totalSteps} klara" : "");
        detailText.Text = partial ? "Se vilka inloggningsinställningar Windows behöver bekräfta." : result.Summary;
        windowsPromptHint.Visibility = Visibility.Collapsed;
        progressBar.IsIndeterminate = false;
        progressBar.Value = 100;
        UpdateChipStates(ProfileBackupParts.None, completedParts, pending);
        PositionCover();
    }

    void UpdateChipStates(ProfileBackupParts activePart, ProfileBackupParts completedParts,
        ProfileBackupParts pendingSignInParts = ProfileBackupParts.None)
    {
        foreach (var (part, shortLabel) in OrderedParts)
        {
            if (!chips.TryGetValue(part, out var entry)) continue;
            bool done = completedParts.HasFlag(part);
            bool active = !done && activePart == part;
            bool pending = pendingSignInParts.HasFlag(part);
            entry.Label.Text = (pending ? "! " : done ? "✓ " : active ? "● " : "○ ") + shortLabel;
            entry.Label.FontWeight = done || active ? FontWeights.SemiBold : FontWeights.Normal;
            entry.Label.Foreground = pending ? SoftKeyPopupDesign.ErrorText
                : done || active ? SoftKeyPopupDesign.ActionText : SoftKeyPopupDesign.SecondaryText;
            entry.Chip.Background = pending ? SoftKeyPopupDesign.ErrorSurface : done ? SoftKeyPopupDesign.ActionSurface
                : active ? SoftKeyPopupDesign.CardSurface
                : SoftKeyPopupDesign.DialogSurface;
            entry.Chip.BorderBrush = pending ? SoftKeyPopupDesign.ErrorBorder
                : done || active ? SoftKeyPopupDesign.ActionBorder : SoftKeyPopupDesign.CardBorder;
        }
    }

    internal async Task FinishAsync()
    {
        if (closed) return;
        keyboard?.UpdateLayout();
        PositionCover();
        RestoreKeyboardContent();
        await Dispatcher.Yield(DispatcherPriority.Background);
        if (!closed) Close();
    }

    void RestoreKeyboardContent()
    {
        if (coveredContent == null) return;
        coveredContent.SetCurrentValue(OpacityProperty, originalOpacity);
        coveredContent = null;
    }

    void KeyboardResized(object sender, SizeChangedEventArgs e) => PositionCover();
    void KeyboardMoved(object sender, EventArgs e) => PositionCover();
    void OwnerDialogClosed(object sender, EventArgs e) { if (!closed) Close(); }

    public void PositionCover()
    {
        if (keyboard == null) return;
        Left = keyboard.Left;
        Top = keyboard.Top;
        Width = Math.Max(320, keyboard.ActualWidth);
        Height = Math.Max(180, keyboard.ActualHeight);
        var thisHandle = new WindowInteropHelper(this).Handle;
        var keyboardHandle = new WindowInteropHelper(keyboard).Handle;
        if (thisHandle != IntPtr.Zero && keyboardHandle != IntPtr.Zero)
            Native.CoverWithoutActivation(thisHandle, keyboardHandle);
    }
}
