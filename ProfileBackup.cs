using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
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
    KeyboardAreaSize? KeyboardArea,
    DragKeyResizeReference? DragKeyResizeReference = null,
    int DragKeyButtonGap = Settings.DefaultDragKeyButtonGap,
    int DragKeyGroupGap = Settings.DefaultDragKeyGroupGap,
    double DragKeyBottomPosition = 0.5,
    bool EmojiKeyEnabled = false,
    string EmojiKeySymbol = Settings.DefaultEmojiKeySymbol,
    string[] RecentEmojis = null,
    bool EmojiColorEnabled = true,
    WordSuggestionPlacement WordSuggestionPlacement = WordSuggestionPlacement.Left,
    bool SecondaryKeyLegendsEnabled = true,
    bool SecondaryAltGrLegendsEnabled = true,
    bool SecondaryAltGrSlateColor = true,
    bool SecondaryKeyLegendsHighContrast = false,
    bool ShareSecondaryKeyLegendsAtSignIn = true,
    string[] FavoriteEmojis = null,
    bool DarkTheme = false,
    ThemeOptions Appearance = default)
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
        s.KeyboardArea,
        s.DragKeyResizeReference,
        s.DragKeyButtonGap,
        s.DragKeyGroupGap,
        s.DragKeyBottomPosition,
        s.EmojiKeyEnabled,
        s.EmojiKeySymbol,
        s.RecentEmojis?.ToArray(),
        s.EmojiColorEnabled,
        s.WordSuggestionPlacement,
        s.SecondaryKeyLegendsEnabled,
        s.SecondaryAltGrLegendsEnabled,
        s.SecondaryAltGrSlateColor,
        s.SecondaryKeyLegendsHighContrast,
        s.ShareSecondaryKeyLegendsAtSignIn,
        s.FavoriteEmojis?.ToArray(),
        s.DarkTheme,
        s.Appearance);

    public void ApplyTo(Settings target)
    {
        target.HorizontalKeyGap = HorizontalKeyGap;
        target.VerticalKeyGap = VerticalKeyGap;
        target.KeyFontSizePercent = KeyFontSizePercent;
        target.HasPersonalKeyboardLayout = true;
        target.ShareKeyboardLayoutAtSignIn = ShareKeyboardLayoutAtSignIn;
        target.HideKeyboardTitleBar = HideKeyboardTitleBar;
        target.MenuAboveDragKey = MenuAboveDragKey;
        target.DarkTheme = DarkTheme;
        target.Appearance = Appearance.Validated();
        target.AlwaysOnTop = AlwaysOnTop;
        target.SpecificSuggestionsEnabled = SpecificSuggestionsEnabled;
        target.RightDragEnabled = RightDragEnabled;
        target.MiddleDragEnabled = MiddleDragEnabled;
        target.SmallDragKeyIcons = SmallDragKeyIcons;
        target.DragKeyPlacement = DragKeyPlacement;
        target.DragKeyTopPosition = DragKeyTopPosition;
        target.DragKeyLeftPosition = DragKeyLeftPosition;
        target.DragKeyRightPosition = DragKeyRightPosition;
        target.DragKeyBottomPosition = DragKeyBottomPosition;
        target.DragKeyPosition = DragKeyPosition;
        target.KeyboardPosition = KeyboardPosition;
        target.WindowWidth = WindowWidth;
        target.WindowHeight = WindowHeight;
        target.KeyboardArea = KeyboardArea;
        target.DragKeyResizeReference = DragKeyResizeReference;
        target.DragKeyButtonGap = DragKeyButtonGap;
        target.DragKeyGroupGap = DragKeyGroupGap;
        target.EmojiKeyEnabled = EmojiKeyEnabled;
        target.EmojiKeySymbol = EmojiKeySymbol;
        target.RecentEmojis = RecentEmojis?.ToArray();
        target.FavoriteEmojis = EmojiCatalog.NormalizeFavorites(FavoriteEmojis);
        target.EmojiColorEnabled = EmojiColorEnabled;
        target.WordSuggestionPlacement = WordSuggestionPlacement;
        target.SecondaryKeyLegendsEnabled = SecondaryKeyLegendsEnabled;
        target.SecondaryAltGrLegendsEnabled = SecondaryAltGrLegendsEnabled;
        target.SecondaryAltGrSlateColor = SecondaryAltGrSlateColor;
        target.SecondaryKeyLegendsHighContrast = SecondaryKeyLegendsHighContrast;
        target.ShareSecondaryKeyLegendsAtSignIn = ShareSecondaryKeyLegendsAtSignIn;
        target.Normalize();
    }
}

sealed record StartupBackupSection(StartupChoices Choices, EdgeLaunchConfiguration EdgeLaunch);

sealed record PlainSavedTextItem(Guid Id, string Name, SavedTextKind Kind, byte[] Value);

sealed record EncryptedSavedTextsPayload(int Iterations, int Count, string SaltBase64, string NonceBase64, string TagBase64, string CiphertextBase64, int Version = 0)
{
    public const int MinPasswordLength = 8;
    const int CurrentVersion = 2;
    const int DefaultIterations = 310_000;
    const int SaltBytes = 16;
    const int NonceBytes = 12;
    const int TagBytes = 16;
    const int KeyBytes = 32;
    const int MaxCipherBytes = 4 * 1024 * 1024;

    public bool IsValidShape =>
        Version is 0 or CurrentVersion
        && Iterations is >= 100_000 and <= 1_000_000
        && Count is >= 0 and <= 10_000
        && Base64.IsValid(SaltBase64.AsSpan(), out int salt) && salt == SaltBytes
        && Base64.IsValid(NonceBase64.AsSpan(), out int nonce) && nonce == NonceBytes
        && Base64.IsValid(TagBase64.AsSpan(), out int tag) && tag == TagBytes
        && Base64.IsValid(CiphertextBase64.AsSpan(), out int cipher) && cipher is > 0 and <= MaxCipherBytes;

    static byte[] AssociatedData(int version, int iterations, int count) =>
        Encoding.ASCII.GetBytes(FormattableString.Invariant($"SoftKey.SavedTexts.v{version}:{iterations}:{count}"));

    public static EncryptedSavedTextsPayload Encrypt(IReadOnlyList<PlainSavedTextItem> items, string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new ArgumentException($"Välj ett lösenord med minst {MinPasswordLength} tecken.");
        return EncryptWithKey(items, salt => DeriveKey(password, salt, DefaultIterations));
    }

    public static EncryptedSavedTextsPayload Encrypt(IReadOnlyList<PlainSavedTextItem> items, SecureString password)
    {
        if (password == null || password.Length < MinPasswordLength)
            throw new ArgumentException($"Välj ett lösenord med minst {MinPasswordLength} tecken.");
        return EncryptWithKey(items, salt => DeriveKey(password, salt, DefaultIterations));
    }

    static EncryptedSavedTextsPayload EncryptWithKey(IReadOnlyList<PlainSavedTextItem> items, Func<byte[], byte[]> deriveKey)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        byte[] tag = new byte[TagBytes];
        byte[] key = deriveKey(salt);
        byte[] plainBytes = JsonSerializer.SerializeToUtf8Bytes(items);
        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] aad = AssociatedData(CurrentVersion, DefaultIterations, items.Count);
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            aes.Encrypt(nonce, plainBytes, cipherBytes, tag, aad);
            return new EncryptedSavedTextsPayload(
                DefaultIterations,
                items.Count,
                Convert.ToBase64String(salt),
                Convert.ToBase64String(nonce),
                Convert.ToBase64String(tag),
                Convert.ToBase64String(cipherBytes),
                CurrentVersion);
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
        return DecryptWithKey(salt => DeriveKey(password, salt, Iterations));
    }

    public PlainSavedTextItem[] Decrypt(SecureString password)
    {
        if (password == null || password.Length == 0)
            throw new CryptographicException("Ange lösenordet för säkerhetskopian.");
        return DecryptWithKey(salt => DeriveKey(password, salt, Iterations));
    }

    PlainSavedTextItem[] DecryptWithKey(Func<byte[], byte[]> deriveKey)
    {
        if (!IsValidShape)
            throw new InvalidDataException();

        byte[] salt = Convert.FromBase64String(SaltBase64);
        byte[] nonce = Convert.FromBase64String(NonceBase64);
        byte[] tag = Convert.FromBase64String(TagBase64);
        byte[] cipherBytes = Convert.FromBase64String(CiphertextBase64);

        byte[] key = deriveKey(salt);
        byte[] plainBytes = new byte[cipherBytes.Length];
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            if (Version == CurrentVersion)
                aes.Decrypt(nonce, cipherBytes, tag, plainBytes, AssociatedData(CurrentVersion, Iterations, Count));
            else
                aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
            var items = JsonSerializer.Deserialize<PlainSavedTextItem[]>(plainBytes) ?? Array.Empty<PlainSavedTextItem>();
            if (items.Length > 10_000 || (Version == CurrentVersion && items.Length != Count) || items.Any(item =>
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

    internal static byte[] DeriveKey(string password, byte[] salt, int iterations)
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

    internal static byte[] DeriveKey(SecureString password, byte[] salt, int iterations)
    {
        IntPtr unmanaged = Marshal.SecureStringToGlobalAllocUnicode(password);
        char[] chars = new char[password.Length];
        byte[] passwordBytes = null;
        try
        {
            Marshal.Copy(unmanaged, chars, 0, chars.Length);
            passwordBytes = new byte[Encoding.UTF8.GetByteCount(chars)];
            Encoding.UTF8.GetBytes(chars, 0, chars.Length, passwordBytes, 0);
            return Rfc2898DeriveBytes.Pbkdf2(passwordBytes, salt, iterations, HashAlgorithmName.SHA256, KeyBytes);
        }
        finally
        {
            Marshal.ZeroFreeGlobalAllocUnicode(unmanaged);
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(chars.AsSpan()));
            if (passwordBytes != null) CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }
}

sealed class ProfileBackup
{
    public const string PendingSettings = "profile-settings.pending.json";
    public const string Extension = ".softkey-profile.json";
    const int MaxBytes = 16 * 1024 * 1024;

    public int Schema { get; init; } = 2;
    public sealed record Envelope(byte[] Salt, byte[] Nonce, byte[] Tag, byte[] Data);
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Envelope ProtectedProfile { get; init; }
    [JsonIgnore] public bool IsLocked => ProtectedProfile != null;

    // Schema 3 exposes the category mask for selection. Authenticate it before applying anything.
    static byte[] Header(ProfileBackupParts parts) => [.. "SoftKey-Profile-3"u8, (byte)parts];

    ProfileBackup Protect(SecureString password)
    {
        if (password.Length < EncryptedSavedTextsPayload.MinPasswordLength || IsLocked)
            throw new InvalidDataException("Ange minst åtta tecken för kopians lösenord.");
        var plain = JsonSerializer.SerializeToUtf8Bytes(this);
        try
        {
            if (plain.Length > MaxBytes) throw new InvalidDataException("Välj färre delar. Kopian överstiger 16 MiB.");
            var payload = new Envelope(RandomNumberGenerator.GetBytes(16), RandomNumberGenerator.GetBytes(12),
                new byte[16], new byte[plain.Length]);
            var key = EncryptedSavedTextsPayload.DeriveKey(password, payload.Salt, 600_000);
            try
            {
                using var aes = new AesGcm(key, 16);
                aes.Encrypt(payload.Nonce, plain, payload.Data, payload.Tag, Header(IncludedParts));
                return new ProfileBackup { Schema = 3, IncludedParts = IncludedParts, ProtectedProfile = payload };
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public ProfileBackup Unlock(SecureString password)
    {
        if (!IsLocked) return this;
        if (password == null || password.Length == 0) throw new CryptographicException();
        var payload = ProtectedProfile;
        var plain = new byte[payload.Data.Length];
        var key = EncryptedSavedTextsPayload.DeriveKey(password, payload.Salt, 600_000);
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(payload.Nonce, payload.Data, payload.Tag, plain, Header(IncludedParts));
            var inner = JsonSerializer.Deserialize<ProfileBackup>(plain);
            if (inner is not { Schema: 2, IsLocked: false } || inner.AvailableParts != IncludedParts)
                throw new InvalidDataException();
            return Validate(inner);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
    }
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
        string encryptionPassword = null) =>
        CreateCore(parts, currentSettings, startupChoices, edgeLaunch, currentWords, savedTexts,
            items => EncryptedSavedTextsPayload.Encrypt(items, encryptionPassword));

    public static ProfileBackup Create(
        ProfileBackupParts parts,
        Settings currentSettings,
        StartupChoices startupChoices,
        EdgeLaunchConfiguration edgeLaunch,
        Dictionary<string, int> currentWords,
        IReadOnlyList<PlainSavedTextItem> savedTexts,
        SecureString encryptionPassword) =>
        CreateCore(parts, currentSettings, startupChoices, edgeLaunch, currentWords, savedTexts,
            items => EncryptedSavedTextsPayload.Encrypt(items, encryptionPassword));

    static ProfileBackup CreateCore(
        ProfileBackupParts parts,
        Settings currentSettings,
        StartupChoices startupChoices,
        EdgeLaunchConfiguration edgeLaunch,
        Dictionary<string, int> currentWords,
        IReadOnlyList<PlainSavedTextItem> savedTexts,
        Func<IReadOnlyList<PlainSavedTextItem>, EncryptedSavedTextsPayload> encryptSecrets)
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
            encryptedSecrets = encryptSecrets(savedTexts ?? Array.Empty<PlainSavedTextItem>());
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
            if (IsLocked) return IncludedParts;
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
        if (stream.Length is <= 0 or > 24 * 1024 * 1024) throw new InvalidDataException();
        var raw = JsonSerializer.Deserialize<ProfileBackup>(stream) ?? throw new InvalidDataException();

        if (raw.Schema == 3)
        {
            if (raw.IncludedParts == ProfileBackupParts.None || (raw.IncludedParts & ~ProfileBackupParts.All) != 0
                || raw.ProtectedProfile is not { Salt.Length: 16, Nonce.Length: 12, Tag.Length: 16, Data.Length: > 0 and <= MaxBytes })
                throw new InvalidDataException();
            return new ProfileBackup { Schema = 3, IncludedParts = raw.IncludedParts, ProtectedProfile = raw.ProtectedProfile };
        }
        if (raw.IsLocked || stream.Length > MaxBytes) throw new InvalidDataException();
        return Validate(raw);
    }

    internal static ProfileBackup Validate(ProfileBackup raw)
    {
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
        if (raw.Startup?.Choices?.StartView is { } view && !Enum.IsDefined(view)) throw new InvalidDataException();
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

    public void Write(string path, SecureString verificationPassword = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            throw new IOException();
        string fullPath = Path.GetFullPath(path);
        string dir = Path.GetDirectoryName(fullPath) ?? throw new IOException();
        string temporary = fullPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(dir);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, verificationPassword == null ? this : Protect(verificationPassword));
                if (verificationPassword == null && stream.Length > MaxBytes)
                    throw new InvalidDataException("Säkerhetskopian överskrider gränsen på 16 MiB. Välj färre delar.");
                stream.Flush(flushToDisk: true);
            }
            ProfileBackup verified;
            try
            {
                verified = Read(temporary);
                if (verificationPassword != null && !verified.IsLocked) throw new InvalidDataException();
                verified = verified.Unlock(verificationPassword);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException)
            {
                throw new InvalidDataException("Den skrivna kopian kunde inte läsas tillbaka. Säkerhetskopian har inte sparats.", ex);
            }
            if (verified.AvailableParts != IncludedParts || verified.Words?.Count != Words?.Count
                || verified.EncryptedSavedTexts != EncryptedSavedTexts)
                throw new InvalidDataException("Alla valda delar kunde inte bekräftas. Säkerhetskopian har inte sparats.");
            if (verified.EncryptedSavedTexts != null && verificationPassword != null)
            {
                try
                {
                    var entries = verified.EncryptedSavedTexts.Decrypt(verificationPassword);
                    try
                    {
                        if (entries.Length != EncryptedSavedTexts.Count || entries.Select(e => e.Id).Distinct().Count() != entries.Length)
                            throw new InvalidDataException();
                    }
                    finally { foreach (var entry in entries) CryptographicOperations.ZeroMemory(entry.Value); }
                }
                catch (Exception ex) when (ex is InvalidDataException or CryptographicException or JsonException or FormatException)
                {
                    throw new InvalidDataException("De krypterade posterna kunde inte bekräftas. Säkerhetskopian har inte sparats.", ex);
                }
            }
            File.Move(temporary, fullPath, overwrite: true);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new IOException("Säkerhetskopian kunde inte sparas.", ex);
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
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
