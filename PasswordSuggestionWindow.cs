using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

sealed class PasswordSuggestionWindow : Window
{
    public const string ChooseLabel = "Välj sparat lösenord";
    const string MaskedPreview = "\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022";
    readonly Func<Guid, Task<string>> fill;
    readonly SavedSuggestionPickerChrome chrome;
    readonly StackPanel body = new();
    readonly Border loadingCard;
    readonly StackPanel unlockedPanel = new() { Visibility = Visibility.Collapsed };
    readonly TextBox search = new()
    {
        FontSize = 13, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
        Padding = new Thickness(2, 6, 4, 6), VerticalContentAlignment = VerticalAlignment.Center,
        MaxLength = 512
    };
    readonly StackPanel rows = new();
    readonly ScrollViewer results;
    readonly TextBlock status = new()
    {
        FontSize = 12, Foreground = SoftKeyPopupDesign.SecondaryText,
        TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
    };
    (Guid Id, string Name)[] allEntries = Array.Empty<(Guid, string)>();
    bool inserting;

    public event Action InputAvailabilityChanged;
    public bool IsUnlocked { get; private set; }
    public bool CanType => IsVisible && IsUnlocked && allEntries.Length > 0 && !inserting;

    public PasswordSuggestionWindow(Func<Guid, Task<string>> fill)
    {
        this.fill = fill;
        Title = "Sparade lösenord";
        loadingCard = SavedSuggestionPickerDesign.LoadingCard(
            LockIcon(18),
            "Öppnar lösenordslistan…",
            "Bekräfta med Windows Hello för att visa sparade namn.");
        results = SavedSuggestionPickerDesign.ScrollCards(rows);
        unlockedPanel.Children.Add(SavedSuggestionPickerDesign.SecurityBanner("Upplåst med Windows Hello · Klicka för att fylla i"));
        unlockedPanel.Children.Add(SavedSuggestionPickerDesign.SearchField(search, "Sök bland sparade lösenord"));
        unlockedPanel.Children.Add(results);

        body.Children.Add(loadingCard);
        body.Children.Add(unlockedPanel);
        body.Children.Add(status);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        search.TextChanged += (_, _) => RefreshResults();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };
        chrome = SavedSuggestionPickerDesign.Configure(this, body, LockIcon(16));
        chrome.AttachList(results, rows);
    }

    public bool FocusSearchInput() => CanType && (search.IsKeyboardFocusWithin || (Activate() && search.Focus()));

    public void ShowEntries((Guid Id, string Name)[] entries)
    {
        IsUnlocked = true;
        allEntries = entries ?? Array.Empty<(Guid, string)>();
        loadingCard.Visibility = Visibility.Collapsed;
        chrome.SetBadgeCount(allEntries.Length);
        if (allEntries.Length == 0)
        {
            unlockedPanel.Visibility = Visibility.Collapsed;
            chrome.SetResultCount(0);
            SetStatus("Inga sparade lösenord. Lägg till ett under Tangentbord → Ordlista → Specifika förslag.");
            InputAvailabilityChanged?.Invoke();
            Recenter();
            return;
        }
        unlockedPanel.Visibility = Visibility.Visible;
        RefreshResults();
        InputAvailabilityChanged?.Invoke();
        Recenter();
    }

    public void SetStatus(string message)
    {
        if (!IsUnlocked && message != null) loadingCard.Visibility = Visibility.Collapsed;
        status.Text = message ?? "";
        status.Margin = new Thickness(9, 8, 9, 4);
        status.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
    }

    void RefreshResults()
    {
        if (!IsUnlocked || allEntries.Length == 0) return;
        rows.Children.Clear();
        SetStatus(null);
        string query = search.Text.Trim();
        var matches = query.Length == 0
            ? allEntries
            : allEntries.Where(entry => CultureInfo.CurrentCulture.CompareInfo.IndexOf(entry.Name, query, CompareOptions.IgnoreCase) >= 0).ToArray();

        foreach (var (id, name) in matches)
        {
            string initial = StringInfo.GetNextTextElement(name.Trim()).ToUpper(CultureInfo.CurrentCulture);
            var row = SavedSuggestionPickerDesign.Card(
                name,
                new TextBlock
                {
                    Text = initial, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = SoftKeyPopupDesign.ActionText,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                },
                detail: MaskedPreview,
                showLockDot: true,
                subtleDetail: true,
                accessibleName: name);
            row.Click += async (_, _) => await FillEntry(id);
            rows.Children.Add(row);
        }
        results.ScrollToTop();
        results.Visibility = rows.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        chrome.SetResultCount(rows.Children.Count);
        if (rows.Children.Count == 0)
            SetStatus("Inga lösenord matchar sökningen.");
    }

    async Task FillEntry(Guid id)
    {
        if (inserting || !rows.IsEnabled || !IsVisible) return;
        inserting = true;
        rows.IsEnabled = false;
        InputAvailabilityChanged?.Invoke();
        SetStatus(null);
        try
        {
            string error = await fill(id);
            if (!IsVisible) return;
            if (error == null) Close();
            else SetStatus(error);
        }
        finally
        {
            inserting = false;
            rows.IsEnabled = true;
            InputAvailabilityChanged?.Invoke();
        }
    }

    void Recenter()
    {
        if (!IsLoaded || !IsVisible || WindowStartupLocation != WindowStartupLocation.CenterScreen) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (IsVisible) SoftKeyPopupDesign.CenterOnOwnerMonitor(this);
        }));
    }

    internal static Path LockIcon(double size, Brush stroke = null) => new()
    {
        Width = size, Height = size, Stretch = Stretch.Uniform, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Stroke = stroke ?? SoftKeyPopupDesign.ActionText, StrokeThickness = 1.7,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        Data = Geometry.Parse("M 5,9 V 6 A 5,5 0 0 1 15,6 V 9 M 3,9 H 17 V 19 H 3 Z M 10,13 V 15")
    };
}
