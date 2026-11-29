using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

sealed record ProfileBackup(int Schema, Settings Settings, Dictionary<string, int> Words)
{
    public const string PendingSettings = "profile-settings.pending.json";
    public const string Extension = ".softkey-profile.json";
    const int MaxBytes = 16 * 1024 * 1024;

    public static ProfileBackup Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is <= 0 or > MaxBytes) throw new InvalidDataException();
        var profile = JsonSerializer.Deserialize<ProfileBackup>(stream);
        if (profile is not { Schema: 1, Settings: not null, Words.Count: <= 200_000 }
            || profile.Words.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Key.Length > 256 || pair.Value < 1))
            throw new InvalidDataException();
        return profile;
    }

    public void Write(string path)
    {
        if (!path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) throw new IOException();
        var storage = new JsonFileStorage(Path.GetDirectoryName(path));
        if (!storage.Save(Path.GetFileName(path), this)) throw new IOException();
    }

    public Dictionary<string, int> MergeWords(Dictionary<string, int> current)
    {
        var merged = new Dictionary<string, int>(current);
        foreach (var (word, count) in Words)
            merged[word] = Math.Max(count, merged.GetValueOrDefault(word));
        return merged;
    }

    public bool StageSettings(JsonFileStorage storage, Settings current)
    {
        Settings.Normalize();
        Settings.HasPersonalKeyboardLayout = true;
        Settings.ShareKeyboardLayoutAtSignIn = current.ShareKeyboardLayoutAtSignIn;
        return storage.Save(PendingSettings, Settings);
    }
}
