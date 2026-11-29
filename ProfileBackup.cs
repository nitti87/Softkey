using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

[Flags]
enum ProfileBackupParts
{
    None = 0,
    Autoclick = 1 << 0,
    KeyboardAndDragKey = 1 << 1,
    StartupAndEdge = 1 << 2,
    Words = 1 << 3,
    SavedTexts = 1 << 4,
    DefaultExport = Autoclick | KeyboardAndDragKey | StartupAndEdge | Words,
    All = DefaultExport | SavedTexts
}

sealed record AutoclickBackupSection(
    bool AutoClick,
    int DwellMs,
    int JitterPx,
    bool Repeat,
    DwellMotionFilter MotionFilter,
    DwellMotionTuning? CustomMotion)
{
    public static AutoclickBackupSection From(Settings s) => new(
        s.AutoClick, s.DwellMs, s.JitterPx, s.Repeat, s.MotionFilter, s.CustomMotion);

    public void ApplyTo(Settings target)
    {
        target.AutoClick = AutoClick;
        target.DwellMs = DwellMs;
        target.JitterPx = JitterPx;
        target.Repeat = Repeat;
        target.MotionFilter = MotionFilter;
        target.CustomMotion = CustomMotion;
        target.Normalize();
    }
}

sealed record KeyboardBackupSection(
    int HorizontalKeyGap,
    int VerticalKeyGap,
    int KeyFontSizePercent,
    bool HasPersonalKeyboardLayout,
    bool ShareKeyboardLayoutAtSignIn,
    bool HideKeyboardTitleBar,
    bool MenuAboveDragKey,
    bool AlwaysOnTop,
    bool SpecificSuggestionsEnabled,
    bool RightDragEnabled,
    bool MiddleDragEnabled,
    bool SmallDragKeyIcons,
    DragKeyPlacement DragKeyPlacement,
    double DragKeyTopPosition,
    double DragKeyLeftPosition,
    double DragKeyRightPosition,
    WindowPosition DragKeyPosition,
    WindowPosition KeyboardPosition,
    double WindowWidth,
    double WindowHeight,
    KeyboardAreaSize? KeyboardArea)
{
    public static KeyboardBackupSection From(Settings s) => new(
        s.HorizontalKeyGap,
        s.VerticalKeyGap,
        s.KeyFontSizePercent,
        s.HasPersonalKeyboardLayout,
        s.ShareKeyboardLayoutAtSignIn,
        s.HideKeyboardTitleBar,
        s.MenuAboveDragKey,
        s.AlwaysOnTop,
        s.SpecificSuggestionsEnabled,
        s.RightDragEnabled,
        s.MiddleDragEnabled,
        s.SmallDragKeyIcons,
        s.DragKeyPlacement,
        s.DragKeyTopPosition,
        s.DragKeyLeftPosition,
        s.DragKeyRightPosition,
        s.DragKeyPosition,
        s.KeyboardPosition,
        s.WindowWidth,
        s.WindowHeight,
        s.KeyboardArea);

    public void ApplyTo(Settings target)
    {
        target.HorizontalKeyGap = HorizontalKeyGap;
        target.VerticalKeyGap = VerticalKeyGap;
        target.KeyFontSizePercent = KeyFontSizePercent;
        target.HasPersonalKeyboardLayout = true;
        target.ShareKeyboardLayoutAtSignIn = ShareKeyboardLayoutAtSignIn;
        target.HideKeyboardTitleBar = HideKeyboardTitleBar;
        target.MenuAboveDragKey = MenuAboveDragKey;
        target.AlwaysOnTop = AlwaysOnTop;
        target.SpecificSuggestionsEnabled = SpecificSuggestionsEnabled;
        target.RightDragEnabled = RightDragEnabled;
        target.MiddleDragEnabled = MiddleDragEnabled;
        target.SmallDragKeyIcons = SmallDragKeyIcons;
        target.DragKeyPlacement = DragKeyPlacement;
        target.DragKeyTopPosition = DragKeyTopPosition;
        target.DragKeyLeftPosition = DragKeyLeftPosition;
        target.DragKeyRightPosition = DragKeyRightPosition;
        target.DragKeyPosition = DragKeyPosition;
        target.KeyboardPosition = KeyboardPosition;
        target.WindowWidth = WindowWidth;
        target.WindowHeight = WindowHeight;
        target.KeyboardArea = KeyboardArea;
        target.Normalize();
    }
}

sealed record StartupBackupSection(StartupChoices Choices, EdgeLaunchConfiguration EdgeLaunch);

sealed record PlainSavedTextItem(Guid Id, string Name, SavedTextKind Kind, byte[] Value);

sealed record EncryptedSavedTextsPayload(int Iterations, int Count, string SaltBase64, string NonceBase64, string TagBase64, string CiphertextBase64)
{
    const int DefaultIterations = 210_000;
    const int SaltBytes = 16;
    const int NonceBytes = 12;
    const int TagBytes = 16;
    const int KeyBytes = 32;

    public bool IsValidShape =>
        Iterations is >= 100_000 and <= 1_000_000
        && Count is >= 0 and <= 10_000
        && !string.IsNullOrWhiteSpace(SaltBase64)
        && !string.IsNullOrWhiteSpace(NonceBase64)
        && !string.IsNullOrWhiteSpace(TagBase64)
        && CiphertextBase64 != null;

    public static EncryptedSavedTextsPayload Encrypt(IReadOnlyList<PlainSavedTextItem> items, string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 4)
            throw new ArgumentException("Välj ett lösenord med minst 4 tecken.");

        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        byte[] tag = new byte[TagBytes];
        byte[] key = DeriveKey(password, salt, DefaultIterations);
        byte[] plainBytes = JsonSerializer.SerializeToUtf8Bytes(items);
        byte[] cipherBytes = new byte[plainBytes.Length];
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            aes.Encrypt(nonce, plainBytes, cipherBytes, tag);
            return new EncryptedSavedTextsPayload(
                DefaultIterations,
                items.Count,
                Convert.ToBase64String(salt),
                Convert.ToBase64String(nonce),
                Convert.ToBase64String(tag),
                Convert.ToBase64String(cipherBytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    public PlainSavedTextItem[] Decrypt(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new CryptographicException("Ange lösenordet för säkerhetskopian.");
        if (!IsValidShape)
            throw new InvalidDataException();

        byte[] salt = Convert.FromBase64String(SaltBase64);
        byte[] nonce = Convert.FromBase64String(NonceBase64);
        byte[] tag = Convert.FromBase64String(TagBase64);
        if (salt.Length != SaltBytes || nonce.Length != NonceBytes || tag.Length != TagBytes)
            throw new InvalidDataException();

        byte[] cipherBytes = Convert.FromBase64String(CiphertextBase64);
        if (cipherBytes.Length > 4 * 1024 * 1024)
            throw new InvalidDataException();

        byte[] key = DeriveKey(password, salt, Iterations);
        byte[] plainBytes = new byte[cipherBytes.Length];
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
            var items = JsonSerializer.Deserialize<PlainSavedTextItem[]>(plainBytes) ?? Array.Empty<PlainSavedTextItem>();
            if (items.Length > 10_000 || items.Any(item =>
                item == null || item.Id == Guid.Empty || string.IsNullOrWhiteSpace(item.Name)
                || item.Name.Length > 256 || !SavedTextStore.IsSpecificKind(item.Kind)
                || item.Value == null || item.Value.Length is <= 0 or > 16384))
                throw new InvalidDataException();
            return items;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    static byte[] DeriveKey(string password, byte[] salt, int iterations)
    {
        byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, iterations, HashAlgorithmName.SHA256, KeyBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }
}

sealed class ProfileBackup
{
    public const string PendingSettings = "profile-settings.pending.json";
    public const string Extension = ".softkey-profile.json";
    const int MaxBytes = 16 * 1024 * 1024;

    public int Schema { get; init; } = 2;
    public ProfileBackupParts IncludedParts { get; init; }
    public Settings Settings { get; init; }
    public AutoclickBackupSection Autoclick { get; init; }
    public KeyboardBackupSection Keyboard { get; init; }
    public StartupBackupSection Startup { get; init; }
    public Dictionary<string, int> Words { get; init; }
    public EncryptedSavedTextsPayload EncryptedSavedTexts { get; init; }

    [JsonConstructor]
    public ProfileBackup() { }

    // Bakåtkompatibel konstruktor för äldre anrop och tester (Schema 1-format).
    public ProfileBackup(int schema, Settings settings, Dictionary<string, int> words)
    {
        Schema = schema;
        Settings = settings;
        Autoclick = settings != null ? AutoclickBackupSection.From(settings) : null;
        Keyboard = settings != null ? KeyboardBackupSection.From(settings) : null;
        Words = words;
        IncludedParts = (settings != null ? ProfileBackupParts.Autoclick | ProfileBackupParts.KeyboardAndDragKey : ProfileBackupParts.None)
            | (words != null ? ProfileBackupParts.Words : ProfileBackupParts.None);
    }

    public static ProfileBackup Create(
        ProfileBackupParts parts,
        Settings currentSettings,
        StartupChoices startupChoices,
        EdgeLaunchConfiguration edgeLaunch,
        Dictionary<string, int> currentWords,
        IReadOnlyList<PlainSavedTextItem> savedTexts = null,
        string encryptionPassword = null)
    {
        var actualParts = ProfileBackupParts.None;
        AutoclickBackupSection autoclick = null;
        KeyboardBackupSection keyboard = null;
        StartupBackupSection startup = null;
        Dictionary<string, int> words = null;
        EncryptedSavedTextsPayload encryptedSecrets = null;

        if (parts.HasFlag(ProfileBackupParts.Autoclick) && currentSettings != null)
        {
            autoclick = AutoclickBackupSection.From(currentSettings);
            actualParts |= ProfileBackupParts.Autoclick;
        }
        if (parts.HasFlag(ProfileBackupParts.KeyboardAndDragKey) && currentSettings != null)
        {
            keyboard = KeyboardBackupSection.From(currentSettings);
            actualParts |= ProfileBackupParts.KeyboardAndDragKey;
        }
        if (parts.HasFlag(ProfileBackupParts.StartupAndEdge) && startupChoices != null && edgeLaunch != null)
        {
            startup = new StartupBackupSection(startupChoices, new EdgeLaunchConfiguration(edgeLaunch.Enabled, edgeLaunch.Settings.Normalize()));
            actualParts |= ProfileBackupParts.StartupAndEdge;
        }
        if (parts.HasFlag(ProfileBackupParts.Words) && currentWords != null)
        {
            words = new Dictionary<string, int>(currentWords);
            actualParts |= ProfileBackupParts.Words;
        }
        if (parts.HasFlag(ProfileBackupParts.SavedTexts))
        {
            encryptedSecrets = EncryptedSavedTextsPayload.Encrypt(savedTexts ?? Array.Empty<PlainSavedTextItem>(), encryptionPassword);
            actualParts |= ProfileBackupParts.SavedTexts;
        }

        if (actualParts == ProfileBackupParts.None)
            throw new InvalidOperationException("Välj minst en del att säkerhetskopiera.");

        return new ProfileBackup
        {
            Schema = 2,
            IncludedParts = actualParts,
            Autoclick = autoclick,
            Keyboard = keyboard,
            Startup = startup,
            Words = words,
            EncryptedSavedTexts = encryptedSecrets
        };
    }

    [JsonIgnore]
    public ProfileBackupParts AvailableParts
    {
        get
        {
            var available = ProfileBackupParts.None;
            if (Autoclick != null) available |= ProfileBackupParts.Autoclick;
            if (Keyboard != null) available |= ProfileBackupParts.KeyboardAndDragKey;
            if (Startup is { Choices: not null, EdgeLaunch.Settings: not null }) available |= ProfileBackupParts.StartupAndEdge;
            if (Words != null) available |= ProfileBackupParts.Words;
            if (EncryptedSavedTexts != null) available |= ProfileBackupParts.SavedTexts;
            return available;
        }
    }

    public static ProfileBackup Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > MaxBytes) throw new InvalidDataException();
        var raw = JsonSerializer.Deserialize<ProfileBackup>(stream) ?? throw new InvalidDataException();

        if (raw.Schema == 1)
        {
            if (raw.Settings == null || raw.Words == null || !AreWordsValid(raw.Words))
                throw new InvalidDataException();
            raw.Settings.Normalize();
            return new ProfileBackup
            {
                Schema = 1,
                Settings = raw.Settings,
                Autoclick = AutoclickBackupSection.From(raw.Settings),
                Keyboard = KeyboardBackupSection.From(raw.Settings),
                Words = raw.Words,
                IncludedParts = ProfileBackupParts.Autoclick | ProfileBackupParts.KeyboardAndDragKey | ProfileBackupParts.Words
            };
        }

        if (raw.Schema != 2) throw new InvalidDataException();
        if (raw.Words != null && !AreWordsValid(raw.Words)) throw new InvalidDataException();
        if (raw.EncryptedSavedTexts != null && !raw.EncryptedSavedTexts.IsValidShape) throw new InvalidDataException();
        if (raw.AvailableParts == ProfileBackupParts.None) throw new InvalidDataException();

        Settings mergedSettings = raw.Settings;
        if (mergedSettings == null && (raw.Autoclick != null || raw.Keyboard != null))
        {
            mergedSettings = new Settings();
            raw.Autoclick?.ApplyTo(mergedSettings);
            raw.Keyboard?.ApplyTo(mergedSettings);
        }

        return new ProfileBackup
        {
            Schema = 2,
            IncludedParts = raw.AvailableParts,
            Settings = mergedSettings,
            Autoclick = raw.Autoclick,
            Keyboard = raw.Keyboard,
            Startup = raw.Startup is { Choices: not null, EdgeLaunch: not null } s
                ? new StartupBackupSection(s.Choices, new EdgeLaunchConfiguration(s.EdgeLaunch.Enabled, (s.EdgeLaunch.Settings ?? EdgeLaunchSettings.Default).Normalize()))
                : null,
            Words = raw.Words,
            EncryptedSavedTexts = raw.EncryptedSavedTexts
        };
    }

    static bool AreWordsValid(Dictionary<string, int> words) =>
        words.Count <= 200_000
        && !words.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 256 || pair.Value < 1);

    public void Write(string path)
    {
        if (!path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) throw new IOException();
        var storage = new JsonFileStorage(Path.GetDirectoryName(path));
        if (!storage.Save(Path.GetFileName(path), this)) throw new IOException();
    }

    public Dictionary<string, int> MergeWords(Dictionary<string, int> current)
    {
        var merged = new Dictionary<string, int>(current);
        if (Words == null) return merged;
        foreach (var (word, count) in Words)
            merged[word] = Math.Max(count, merged.GetValueOrDefault(word));
        return merged;
    }

    public bool StageSettings(JsonFileStorage storage, Settings current)
    {
        var staged = new Settings();
        if (Settings != null)
        {
            AutoclickBackupSection.From(Settings).ApplyTo(staged);
            KeyboardBackupSection.From(Settings).ApplyTo(staged);
        }
        Autoclick?.ApplyTo(staged);
        Keyboard?.ApplyTo(staged);
        staged.Normalize();
        staged.HasPersonalKeyboardLayout = true;
        staged.ShareKeyboardLayoutAtSignIn = current.ShareKeyboardLayoutAtSignIn;
        return storage.Save(PendingSettings, staged);
    }
}
