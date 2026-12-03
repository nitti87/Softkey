using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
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
    readonly object writeLock = new();

    SavedTextEntry[] ReadAll() => storage.Load(FileName, Array.Empty<SavedTextEntry>(), useBackup: false)
        .Where(entry => entry is { Name.Length: > 0, Encrypted.Length: > 0 }
            && entry.Id != Guid.Empty && Enum.IsDefined(entry.Kind))
        .OrderBy(entry => entry.Kind).ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public SavedTextEntry[] Read() => ReadAll().Where(entry => IsSpecificKind(entry.Kind)).ToArray();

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
                return storage.Save(FileName, ReadAll().Where(entry => entry.Id != id)
                    .Append(replacement).ToArray(), keepBackup: false);
        }
        catch (CryptographicException) { return false; }
    }

    public bool Remove(Guid id)
    {
        lock (writeLock)
            return storage.Save(FileName, ReadAll().Where(entry => entry.Id != id).ToArray(), keepBackup: false);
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
            return storage.Save(FileName, ReadAll().Where(entry => !replacements.ContainsKey(entry.Id))
                .Concat(replacements.Values).ToArray(), keepBackup: false);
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
