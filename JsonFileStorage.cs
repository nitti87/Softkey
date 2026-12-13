using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Security.Cryptography;

// Keep the previous readable generation. An invalid primary must never replace its good backup.
sealed class JsonFileStorage
{
    readonly string directory;
    internal enum ReadResult { Missing, Valid, Invalid, Unavailable }

    public JsonFileStorage(string directory) => this.directory = directory;

    static bool IsWordFile(string path)
    {
        string file = Path.GetFileName(path);
        return file.Equals("words.json", StringComparison.OrdinalIgnoreCase)
            || file.Equals("words.json.bak", StringComparison.OrdinalIgnoreCase);
    }
    static ReadOnlySpan<byte> Marker => "SoftKey-Words-1\n"u8;
    static readonly byte[] WordEntropy = "SoftKey/WordList/v1"u8.ToArray();

    static void WriteFile<T>(string path, T value, bool protect)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        if (!protect) JsonSerializer.Serialize(stream, value);
        else
        {
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(value);
            try
            {
                stream.Write(Marker);
                stream.Write(ProtectedData.Protect(data, WordEntropy, DataProtectionScope.CurrentUser));
            }
            finally { CryptographicOperations.ZeroMemory(data); }
        }
        stream.Flush(flushToDisk: true);
    }

    static ReadResult Read<T>(string path, out T value) => Read(path, out value, out _);

    static ReadResult Read<T>(string path, out T value, out bool legacy)
    {
        value = default;
        legacy = false;
        try
        {
            // A reader sees one complete generation even if a background writer replaces it.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (IsWordFile(path))
            {
                Span<byte> header = stackalloc byte[Marker.Length];
                if (stream.ReadAtLeast(header, header.Length, false) == header.Length && header.SequenceEqual(Marker))
                {
                    if (stream.Length - stream.Position > int.MaxValue) return ReadResult.Unavailable;
                    byte[] encrypted = new byte[stream.Length - stream.Position];
                    stream.ReadExactly(encrypted);
                    byte[] plain = ProtectedData.Unprotect(encrypted, WordEntropy, DataProtectionScope.CurrentUser);
                    try { value = JsonSerializer.Deserialize<T>(plain); }
                    finally { CryptographicOperations.ZeroMemory(plain); }
                    return value is null ? ReadResult.Invalid : ReadResult.Valid;
                }
                stream.Position = 0;
                legacy = true;
            }
            value = JsonSerializer.Deserialize<T>(stream);
            return value is null ? ReadResult.Invalid : ReadResult.Valid;
        }
        catch (FileNotFoundException) { return ReadResult.Missing; }
        catch (DirectoryNotFoundException) { return ReadResult.Missing; }
        catch (CryptographicException) { return ReadResult.Unavailable; }
        catch (JsonException)
        {
            // Do not put personal words or malformed file contents in diagnostic logs.
            Trace.WriteLine($"Invalid JSON file: {Path.GetFileName(path)}");
            return ReadResult.Invalid;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"Cannot read {Path.GetFileName(path)}: {ex.Message}");
            return ReadResult.Unavailable;
        }
    }

    public T Load<T>(string name, T fallback)
        => Load(name, fallback, useBackup: true);

    internal ReadResult ReadCurrent<T>(string name, out T value) => Read(Path.Combine(directory, name), out value);

    public T Load<T>(string name, T fallback, bool useBackup)
        => LoadCore(name, fallback, useBackup, out _);

    // A temporary read failure must survive as a write barrier for this session.
    // Checking only at save time is too late if the lock has since been released.
    internal T LoadForEditing<T>(string name, T fallback, out bool readOnly)
        => LoadCore(name, fallback, true, out readOnly);

    T LoadCore<T>(string name, T fallback, bool useBackup, out bool readOnly)
    {
        string path = Path.Combine(directory, name);
        var primary = Read<T>(path, out var value);
        readOnly = primary == ReadResult.Unavailable;
        if (primary == ReadResult.Valid) return value;
        if (!useBackup) return fallback;
        var backup = Read<T>(path + ".bak", out value);
        if (backup == ReadResult.Valid)
        {
            Trace.WriteLine($"Recovered {name} from backup.");
            return value;
        }
        // Only a genuinely new profile may start writing the defaults.
        readOnly = primary != ReadResult.Missing || backup != ReadResult.Missing;
        return fallback;
    }

    public bool Save<T>(string name, T value)
        => Save(name, value, keepBackup: true);

    public T ApplyStaged<T>(string stagedName, string name) where T : class
    {
        string pending = Path.Combine(directory, stagedName);
        string target = Path.Combine(directory, name);
        if (Read<T>(pending, out var value) != ReadResult.Valid) return null;
        try
        {
            var existing = Read<T>(target, out _);
            if (existing == ReadResult.Unavailable) return null;
            if (existing == ReadResult.Missing) File.Move(pending, target);
            else File.Replace(pending, target, existing == ReadResult.Valid ? target + ".bak" : null);
            return value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.WriteLine($"Unable to apply the staged {name}.");
            return null;
        }
    }

    public bool Save<T>(string name, T value, bool keepBackup, bool repairInvalid = false)
    {
        if (value is null) return false;
        string destination = Path.Combine(directory, name);
        string temporary = destination + $".{Guid.NewGuid():N}.tmp";
        string backupTemp = temporary + ".bak.tmp";
        bool protect = IsWordFile(destination);
        try
        {
            Directory.CreateDirectory(directory);
            WriteFile(temporary, value, protect);
            var existing = Read<T>(destination, out var previous, out bool legacy);
            if (existing == ReadResult.Unavailable || (!keepBackup && !repairInvalid && existing == ReadResult.Invalid)) return false;
            // Never rotate a plain legacy generation into the backup, or overwrite
            // an inaccessible recovery copy with the built-in dictionary.
            if (protect && keepBackup && (legacy || existing != ReadResult.Valid))
            {
                if (existing != ReadResult.Valid)
                {
                    var backup = Read<T>(destination + ".bak", out previous, out legacy);
                    if (backup == ReadResult.Unavailable) return false;
                    legacy &= backup == ReadResult.Valid;
                }
                if (legacy)
                {
                    WriteFile(backupTemp, previous, true);
                    File.Move(backupTemp, destination + ".bak", overwrite: true);
                }
            }
            if (existing == ReadResult.Missing) File.Move(temporary, destination);
            else
            {
                if (keepBackup && existing == ReadResult.Invalid)
                {
                    string damaged = destination + $".corrupt-{Guid.NewGuid():N}";
                    if (!protect) File.Copy(destination, damaged);
                    else
                    {
                        byte[] bytes = File.ReadAllBytes(destination);
                        try { WriteFile(damaged, bytes, true); }
                        finally { CryptographicOperations.ZeroMemory(bytes); }
                    }
                }
                File.Replace(temporary, destination, keepBackup && !legacy && existing == ReadResult.Valid ? destination + ".bak" : null);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or CryptographicException)
        {
            Trace.WriteLine($"Cannot save {name}: {ex.Message}");
            return false;
        }
        finally
        {
            try
            {
                File.Delete(temporary);
                if (protect && File.Exists(backupTemp)) File.Delete(backupTemp);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Trace.WriteLine($"Cannot remove temporary file: {ex.Message}");
            }
        }
    }
}
