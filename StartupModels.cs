using System;
using System.Threading.Tasks;

sealed record StartupChoices(bool Login, bool Automatic, bool AfterUnlock = false, SignInStartView? StartView = null)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool StartsOnDesktop => Automatic || AfterUnlock;

    // Older backups and requests omit the view and leave the installed preference in place.
    public bool Matches(StartupChoices actual) => actual != null
        && this == (StartView.HasValue ? actual : actual with { StartView = null });
}
sealed record StartupProgress(int Percent, string Message, bool Complete = false, bool Success = false, StartupChoices State = null);
sealed class StartupRequest
{
    public bool Login { get; set; }
    public bool Automatic { get; set; }
    public bool AfterUnlock { get; set; }
    public SignInStartView? StartView { get; set; }
    public int DwellMs { get; set; } = Settings.DefaultDwellMs;
    public int JitterPx { get; set; } = Settings.DefaultJitterPx;
    public double WindowWidth { get; set; } = 860;
    public double WindowHeight { get; set; } = 330;
    public KeyboardLayoutSettings? KeyboardLayout { get; set; }
    public KeyboardAreaSize? KeyboardArea { get; set; }
    public SecondaryKeyLegendsSettings? SecondaryKeyLegends { get; set; }
    public SignInThemeSettings? Theme { get; set; }
    public AutoclickTimingSettings? AutoclickTiming { get; set; }
    public bool? SmallDragKeyIcons { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public StartupChoices Choices => new(Login, Automatic, AfterUnlock, StartView);
}

interface ISoftKeyStartupService
{
    StartupChoices Read();
    Task<StartupChoices> ApplyAsync(StartupChoices choices, IProgress<StartupProgress> progress);
}
