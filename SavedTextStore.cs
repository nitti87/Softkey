using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

// Keep persisted values stable, including the text entries from earlier versions.
enum SavedTextKind { Email = 0, Password = 1, Text = 2, Phone = 3 }

sealed record SavedTextEntry(Guid Id, string Name, SavedTextKind Kind, byte[] Encrypted)
{
    [JsonIgnore]
    public string KindLabel => Kind switch
    {
        SavedTextKind.Email => "E-post",
        SavedTextKind.Password => "Lösenord",
        SavedTextKind.Phone => "Telefonnummer",
        _ => "Text"
    };
}

sealed class SavedTextStore(JsonFileStorage storage)
{
    const string FileName = "saved-text.json";
    const string RecoveryFile = "saved-text-recovery.json";
    static readonly byte[] RecoveryEntropy = Encoding.UTF8.GetBytes("SoftKey.SavedTexts.Recovery.v1");
    readonly object writeLock = new();

    static SavedTextEntry[] ValidEntries(SavedTextEntry[] entries) => entries
        .Where(entry => entry is { Name.Length: > 0, Encrypted.Length: > 0 }
            && entry.Id != Guid.Empty && Enum.IsDefined(entry.Kind))
        .OrderBy(entry => entry.Kind).ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public SavedTextEntry[] Read()
    {
        lock (writeLock)
            return TryReadSnapshot(out var entries) ? entries.Where(entry => IsSpecificKind(entry.Kind)).ToArray() : [];
    }

    public SavedTextEntry[] ReadForExport()
    {
        lock (writeLock)
        {
            if (!TryReadSnapshot(out var entries, requireComplete: true))
                throw new InvalidDataException("Alla sparade poster kunde inte läsas. Säkerhetskopian har inte sparats.");
            return entries.Where(entry => IsSpecificKind(entry.Kind)).ToArray();
        }
    }

    public void EnsureRecoveryCopy()
    {
        lock (writeLock)
        {
            if (storage.ReadCurrent(RecoveryFile, out byte[] _) != JsonFileStorage.ReadResult.Missing
                || storage.ReadCurrent(FileName, out SavedTextEntry[] entries) != JsonFileStorage.ReadResult.Valid) return;
            WriteRecoveryCopy(ValidEntries(entries));
        }
    }

    bool TryReadSnapshot(out SavedTextEntry[] entries, bool requireComplete = false)
    {
        var primary = storage.ReadCurrent(FileName, out entries);
        if (primary == JsonFileStorage.ReadResult.Valid)
        {
            int count = entries.Length;
            entries = ValidEntries(entries);
            return !requireComplete || entries.Length == count;
        }
        entries = [];
        var reserve = storage.ReadCurrent(RecoveryFile, out byte[] protectedSnapshot);
        if (reserve != JsonFileStorage.ReadResult.Valid)
            return primary == JsonFileStorage.ReadResult.Missing && reserve == JsonFileStorage.ReadResult.Missing;

        byte[] bytes = null;
        try
        {
            bytes = ProtectedData.Unprotect(protectedSnapshot, RecoveryEntropy, DataProtectionScope.CurrentUser);
            var snapshot = JsonSerializer.Deserialize<SavedTextEntry[]>(bytes);
            if (snapshot == null) return false;
            entries = ValidEntries(snapshot);
            return !requireComplete || entries.Length == snapshot.Length;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException) { return false; }
        finally { if (bytes != null) CryptographicOperations.ZeroMemory(bytes); }
    }

    bool SaveSnapshot(SavedTextEntry[] entries)
    {
        // A confirmed change, including a deletion, has the same contents in both copies.
        // Write the recovery copy first so it never holds an older snapshot after a successful change.
        if (storage.ReadCurrent(FileName, out SavedTextEntry[] _) == JsonFileStorage.ReadResult.Unavailable) return false;
        return WriteRecoveryCopy(entries) && storage.Save(FileName, entries, keepBackup: false, repairInvalid: true);
    }

    bool WriteRecoveryCopy(SavedTextEntry[] entries)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(entries);
        try
        {
            byte[] encrypted = ProtectedData.Protect(bytes, RecoveryEntropy, DataProtectionScope.CurrentUser);
            return storage.Save(RecoveryFile, encrypted, keepBackup: false, repairInvalid: true);
        }
        catch (CryptographicException) { return false; }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public static bool IsSpecificKind(SavedTextKind kind)
        => kind is SavedTextKind.Email or SavedTextKind.Password or SavedTextKind.Phone;

    public static bool IsPhoneNumber(string input)
    {
        string dial = input.TrimStart('+');
        return input.Length - dial.Length <= 1 && dial.Any(char.IsDigit)
            && dial.All(c => char.IsDigit(c) || c is ' ' or '\u00a0' or '-' or '(' or ')' or '.' or '#' or '*');
    }

    public bool Save(Guid id, string name, SavedTextKind kind, byte[] value)
    {
        if (!IsSpecificKind(kind)) return false;
        try
        {
            var replacement = Protect(id, name, kind, value);
            lock (writeLock)
                return TryReadSnapshot(out var entries) &&
                    SaveSnapshot(entries.Where(entry => entry.Id != id).Append(replacement).ToArray());
        }
        catch (CryptographicException) { return false; }
    }

    public bool Remove(Guid id)
    {
        lock (writeLock)
            return TryReadSnapshot(out var entries) && SaveSnapshot(entries.Where(entry => entry.Id != id).ToArray());
    }

    public static SavedTextEntry[] PrepareRestore(EncryptedSavedTextsPayload backup, string password) =>
        PrepareRestoreCore(backup.Decrypt(password));

    public static SavedTextEntry[] PrepareRestore(EncryptedSavedTextsPayload backup, SecureString password) =>
        PrepareRestoreCore(backup.Decrypt(password));

    static SavedTextEntry[] PrepareRestoreCore(PlainSavedTextItem[] items)
    {
        try { return items.Select(item => Protect(item.Id, item.Name, item.Kind, item.Value)).ToArray(); }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException("Kunde inte skydda de återställda posterna för ditt Windows-konto.", ex);
        }
        finally
        {
            foreach (var item in items) CryptographicOperations.ZeroMemory(item.Value);
        }
    }

    public bool Restore(SavedTextEntry[] entries)
    {
        if (entries.Length == 0) return true;
        var replacements = new Dictionary<Guid, SavedTextEntry>();
        foreach (var entry in entries) replacements[entry.Id] = entry;
        lock (writeLock)
            return TryReadSnapshot(out var existing) && SaveSnapshot(existing.Where(entry => !replacements.ContainsKey(entry.Id))
                .Concat(replacements.Values).ToArray());
    }

    static SavedTextEntry Protect(Guid id, string name, SavedTextKind kind, byte[] value)
        => new(id, name, kind, ProtectedData.Protect(value, Entropy(id, kind), DataProtectionScope.CurrentUser));

    public static byte[] Open(SavedTextEntry entry)
    {
        try { return ProtectedData.Unprotect(entry.Encrypted, Entropy(entry.Id, entry.Kind), DataProtectionScope.CurrentUser); }
        catch (CryptographicException) { return null; }
    }

    static byte[] Entropy(Guid id, SavedTextKind kind) => [.. id.ToByteArray(), (byte)kind];
}
