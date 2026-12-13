using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Only encrypted, local recovery data. Portable exports retain their separate password/Hello checks.
sealed class RecoveryPoints
{
    internal const int Limit = 5;
    const int MaxBytes = 16 * 1024 * 1024;
    const string Format = "yyyyMMddHHmmssfffffff";
    const string Extension = ".skpoint";
    readonly string folder;
    readonly object gate = new();
    internal JsonFileStorage State => new(folder);

    internal sealed record Point(string Id, DateTime CreatedUtc);
    internal sealed record Index(Point[] Points, int Unreadable);
    internal RecoveryPoints(string folder) => this.folder = folder;
    internal static RecoveryPoints ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoftKey", "Recovery"));

    static Point Parse(string name)
    {
        if (name?.Length != Format.Length + 1 + 32 + Extension.Length ||
            !name.EndsWith(Extension, StringComparison.Ordinal) || name[Format.Length] != '-' ||
            !Guid.TryParseExact(name.AsSpan(Format.Length + 1, 32), "N", out _) ||
            !DateTime.TryParseExact(name.AsSpan(0, Format.Length), Format, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)) return null;
        return new Point(name, time);
    }

    static byte[] Entropy(string id) => Encoding.UTF8.GetBytes("SoftKey/Recovery/v1/" + id);

    static ProfileBackup Decode(byte[] plain)
    {
        if (plain.Length is 0 or > MaxBytes) throw new InvalidDataException();
        var profile = JsonSerializer.Deserialize<ProfileBackup>(plain);
        const ProfileBackupParts required = ProfileBackupParts.Autoclick | ProfileBackupParts.KeyboardAndDragKey | ProfileBackupParts.Words;
        if (profile is not { Schema: 2, IsLocked: false, EncryptedSavedTexts: null }
            || (profile.AvailableParts & required) != required || profile.AvailableParts != profile.IncludedParts)
            throw new InvalidDataException();
        return ProfileBackup.Validate(profile);
    }

    static byte[] Decrypt(string path, string id)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length is <= 0 or > MaxBytes + 65536) throw new InvalidDataException();
        byte[] cipher = new byte[file.Length];
        file.ReadExactly(cipher);
        return ProtectedData.Unprotect(cipher, Entropy(id), DataProtectionScope.CurrentUser);
    }

    internal ProfileBackup Open(Point point)
    {
        if (point == null || Parse(point.Id) != point) throw new InvalidDataException();
        byte[] plain = Decrypt(Path.Combine(folder, point.Id), point.Id);
        try { return Decode(plain); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    IEnumerable<Point> Candidates() => Directory.EnumerateFiles(folder, "*" + Extension)
        .Select(path => Parse(Path.GetFileName(path))).Where(p => p != null).OrderByDescending(p => p.CreatedUtc);

    internal Index Inspect()
    {
        lock (gate)
        {
            if (!Directory.Exists(folder)) return new([], 0);
            int bad = 0;
            var valid = new List<Point>();
            foreach (var point in Candidates())
            {
                try { Open(point); valid.Add(point); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                    or JsonException or CryptographicException) { bad++; }
                if (valid.Count == Limit) break;
            }
            return new(valid.ToArray(), bad);
        }
    }

    internal bool Save(ProfileBackup profile)
    {
        lock (gate)
        {
            if (profile == null || profile.IsLocked || profile.EncryptedSavedTexts != null) throw new InvalidDataException();
            byte[] plain = JsonSerializer.SerializeToUtf8Bytes(profile);
            try
            {
                Decode(plain);
                Directory.CreateDirectory(folder);
                var existing = Candidates().ToArray();
                var newest = existing.FirstOrDefault();
                if (newest != null)
                {
                    try
                    {
                        byte[] last = Decrypt(Path.Combine(folder, newest.Id), newest.Id);
                        try { if (last.AsSpan().SequenceEqual(plain)) return false; }
                        finally { CryptographicOperations.ZeroMemory(last); }
                    }
                    catch (Exception ex) when (ex is CryptographicException or InvalidDataException) { }
                }

                var now = DateTime.UtcNow;
                if (newest != null && now <= newest.CreatedUtc) now = newest.CreatedUtc.AddTicks(1);
                string id = now.ToString(Format, CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + Extension;
                string path = Path.Combine(folder, id);
                string temp = path + ".tmp";
                try
                {
                    var cipher = ProtectedData.Protect(plain, Entropy(id), DataProtectionScope.CurrentUser);
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        file.Write(cipher);
                        file.Flush(true);
                    }
                    byte[] verified = Decrypt(temp, id);
                    try { if (!verified.AsSpan().SequenceEqual(plain)) throw new InvalidDataException(); }
                    finally { CryptographicOperations.ZeroMemory(verified); }
                    File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }

                // Never let an unreadable generation displace the last usable copy.
                if (existing.Length >= Limit)
                {
                    var keep = Inspect().Points;
                    if (keep.Length == Limit && keep[0].Id == id)
                        foreach (var old in existing.Where(p => !keep.Contains(p)))
                            File.Delete(Path.Combine(folder, old.Id));
                }
                return true;
            }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }
    }
}
