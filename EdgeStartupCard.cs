using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

// Both processes render this same surface. Only the keyboard reports actual startup steps.
sealed class EdgeStartupCard : Grid
{
    internal const int SmallWidth = 224, SmallHeight = 62, FullWidth = 432, FullHeight = 164, Shadow = 12;
    static readonly Brush Petrol = SoftKeyKeyDesign.FrozenBrush(0x32, 0x71, 0x82);
    static readonly Brush Amber = SoftKeyKeyDesign.FrozenBrush(0x99, 0x58, 0x10);
    static readonly Brush Warm = SoftKeyKeyDesign.FrozenBrush(0xFB, 0xEF, 0xDB);
    readonly Image keyboard = new() { Width = 32, Height = 32, Source = DragKeySymbols.KeyboardImage(32, SoftKeyPopupDesign.PrimaryText) };
    readonly Viewbox retryIcon = SoftKeyPopupDesign.TitleIcon(Geometry.Parse(
        "M 3.5,10 A 6.5,6.5 0 1 1 10,16.5 M 3.5,5.5 V 10 H 8"));
    readonly Border tile = new() { CornerRadius = new CornerRadius(11) };
    readonly TextBlock detail = new() { FontSize = 15, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock phase = new() { FontSize = 14, Foreground = SoftKeyPopupDesign.SecondaryText };
    readonly TextBlock percent = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
    internal readonly TextBlock Heading = new() { FontWeight = FontWeights.SemiBold };
    internal readonly TextBlock Remaining = new()
    {
        FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.Accent,
        HorizontalAlignment = HorizontalAlignment.Right
    };
    internal readonly ProgressBar Progress = new()
    {
        Minimum = 0, Maximum = 1, Template = SoftKeyPopupDesign.ProgressTemplate,
        BorderThickness = new Thickness(0), Background = SoftKeyKeyDesign.TraySurface
    };

    internal EdgeStartupCard()
    {
        retryIcon.Width = retryIcon.Height = 26;
        ((System.Windows.Shapes.Path)retryIcon.Child).Stroke = Amber;
        var shadow = new Border
        {
            Background = SoftKeyPopupDesign.CardSurface, CornerRadius = new CornerRadius(14),
            Effect = new DropShadowEffect
            {
                Color = ((SolidColorBrush)SoftKeyPopupDesign.PrimaryText).Color,
                BlurRadius = 12, ShadowDepth = 2, Direction = 270, Opacity = 0.22
            }
        };
        Children.Add(shadow);
        Children.Add(new Border
        {
            Background = shadow.Background, CornerRadius = shadow.CornerRadius,
            BorderBrush = SoftKeyPopupDesign.CardBorder, BorderThickness = new Thickness(1)
        });
        Typography.SetNumeralAlignment(Remaining, FontNumeralAlignment.Tabular);
        foreach (var child in new FrameworkElement[] { tile, Heading, Remaining, detail, Progress, phase, percent })
        {
            child.VerticalAlignment = VerticalAlignment.Top;
            Children.Add(child);
        }
        tile.HorizontalAlignment = HorizontalAlignment.Left;
        Expand(1);
        Starting();
    }

    internal void Expand(double k)
    {
        Width = SmallWidth + (FullWidth - SmallWidth) * k;
        Height = SmallHeight + (FullHeight - SmallHeight) * k;
        double inset = 12 + 12 * k;
        tile.Width = tile.Height = 38 + 18 * k;
        tile.Margin = new Thickness(inset, inset, 0, 0);
        keyboard.Width = keyboard.Height = 24 + 8 * k;
        Heading.Margin = new Thickness(60 + 32 * k, 13 + 9 * k, 0, 0);
        Heading.FontSize = 14 + 8 * k;
        Remaining.Margin = new Thickness(0, 15, 12, 0);
        detail.Margin = new Thickness(92, 54, 8, 0);
        Progress.Height = 5 + 2 * k;
        Progress.Margin = new Thickness(60 + 28 * k - 64 * Math.Max(0, (k - .5) * 2), 39 + 59 * k, inset, 0);
        phase.Margin = percent.Margin = new Thickness(24, 121, 24, 0);
        detail.Opacity = phase.Opacity = percent.Opacity = Math.Max(0, (k - .75) * 4);
    }

    void SetTone(bool warning)
    {
        tile.Background = warning ? Warm : SoftKeyPopupDesign.TitleBarSurface;
        tile.Child = warning ? retryIcon : keyboard;
        Progress.Foreground = percent.Foreground = warning ? Amber : Petrol;
    }

    internal void Countdown()
    {
        Stop();
        Expand(0);
        SetTone(false);
        Progress.Foreground = SoftKeyPopupDesign.Accent;
        Remaining.Visibility = Visibility.Visible;
        Heading.Text = "Starta SoftKey";
        detail.Text = phase.Text = percent.Text = "";
        Progress.Value = 0;
    }

    internal void Stop()
    {
        Progress.BeginAnimation(OpacityProperty, null);
        Progress.BeginAnimation(RangeBase.ValueProperty, null);
    }

    internal void Starting(int retry = 0, bool timedOut = false)
    {
        Stop();
        phase.Visibility = percent.Visibility = Visibility.Visible;
        SetTone(retry > 0);
        Remaining.Visibility = Visibility.Collapsed;
        Heading.Text = retry > 0 ? "SoftKey försöker igen…" : "SoftKey startar…";
        detail.Text = retry == 0 ? "Förbereder tangentbordet" :
            timedOut ? "Starten tar längre tid än väntat." : "Föregående startförsök misslyckades.";
        phase.Text = retry > 0 ? "Automatisk reservstart" : "Väntar på SoftKey";
        percent.Text = retry > 0 ? $"Försök {retry} av {DesktopCrashRecovery.MaxRestarts}" : "";
        Progress.Value = 1;
        if (SystemParameters.ClientAreaAnimation)
            Progress.BeginAnimation(OpacityProperty, new DoubleAnimation(1, .32, TimeSpan.FromMilliseconds(550))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
    }

    internal void SafeMode()
    {
        Starting(1);
        Heading.Text = "Felsäkert läge";
        detail.Text = "Öppnar SoftKey utan personlig profil…";
        percent.Text = "";
    }

    internal void Rebuilding()
    {
        Starting(1);
        detail.Text = "Tangentbordet kunde inte öppnas.";
        percent.Text = "";
    }

    internal void Problem(bool timedOut)
    {
        Stop();
        SetTone(true);
        Heading.Text = timedOut ? "Starten dröjer" : "Kunde inte starta SoftKey";
        detail.Text = timedOut ? "SoftKey har ännu inte svarat." : "Inga fler automatiska försök görs.";
        phase.Text = "Kantstart";
        percent.Text = "";
    }

    internal void Report(double value, int step, string message, bool ready, bool lag)
    {
        Stop();
        SetTone(lag);
        phase.Visibility = percent.Visibility = lag ? Visibility.Hidden : Visibility.Visible;
        Heading.Text = ready ? "SoftKey är redo" : lag ? "Reservplanen är aktiv" : "SoftKey startar…";
        detail.Text = message;
        phase.Text = ready ? "Öppnar tangentbordet" : $"Steg {step} av 4";
        percent.Text = $"{value:0} %";
        Progress.Value = value / 100;
    }
}
