using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

// Only sealed generations below the protected installation are eligible. No profile,
// registry settings, sign-in files or unlabelled .backup files participate in repair.
sealed class DesktopReserveStore
{
    internal sealed record Generation(string Id, string Build, Dictionary<string, string> Hashes);
    internal sealed record Catalog(Generation Current, Generation Previous);

    internal static readonly string[] Files = SoftKeyUpdateArchive.ExpectedFiles
        .Where(name => !SoftKeyUpdateRecovery.IsSignInFile(name)).ToArray();
    readonly string main, root, index;
    readonly Action<string> checkDirectory, verifyBinary;

    internal DesktopReserveStore(string main, Action<string> checkDirectory, Action<string> verifyBinary)
    {
        this.main = Path.TrimEndingDirectorySeparator(Path.GetFullPath(main));
        this.checkDirectory = checkDirectory;
        this.verifyBinary = verifyBinary;
        root = Path.Combine(this.main, "DesktopReserve");
        index = Path.Combine(root, "generations.json");
    }

    static void Regular(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidDataException("Ogiltig programfil i SoftKeys reserv.");
    }

    static string Hash(string path)
    {
        Regular(path);
        using var input = File.OpenRead(path);
        if (input.Length is < 1 or > 33554432) throw new InvalidDataException("Ogiltig programfilstorlek.");
        return Convert.ToHexString(SHA256.HashData(input));
    }

    string Build()
    {
        string stamp = Path.Combine(main, SoftKeyUpdateRecovery.VersionFile);
        return File.Exists(stamp) ? Hash(stamp) : "local";
    }

    static void Validate(Generation copy)
    {
        if (copy == null || !Guid.TryParseExact(copy.Id, "N", out _) ||
            copy.Hashes == null || copy.Hashes.Count != Files.Length ||
            Files.Any(name => !copy.Hashes.TryGetValue(name, out var h) || h?.Length != 64 || !h.All(Uri.IsHexDigit)))
            throw new InvalidDataException("Ogiltig reservförteckning.");
    }

    internal Catalog Read()
    {
        checkDirectory(main);
        checkDirectory(root);
        Regular(index);
        using var stream = File.OpenRead(index);
        if (stream.Length is < 1 or > 16384) throw new InvalidDataException();
        var catalog = JsonSerializer.Deserialize<Catalog>(stream);
        Validate(catalog?.Current);
        if (catalog.Previous != null) Validate(catalog.Previous);
        return catalog;
    }

    string DirectoryOf(Generation copy)
    {
        Validate(copy);
        var path = Path.Combine(root, copy.Id);
        checkDirectory(path);
        return path;
    }

    internal string Verified(Generation copy)
    {
        string path = DirectoryOf(copy);
        foreach (string name in Files)
        {
            string file = Path.Combine(path, name);
            if (Hash(file) != copy.Hashes[name]) throw new InvalidDataException("Skadad reservkopia.");
            if (!name.EndsWith(".json", StringComparison.Ordinal)) verifyBinary(file);
        }
        return path;
    }

    internal bool IsCurrent(Generation copy) => copy.Build == Build();

    internal bool HasCatalog => File.Exists(index);

    internal void Publish(Action<string> probe)
    {
        checkDirectory(main);
        Directory.CreateDirectory(root);
        checkDirectory(root);
        Catalog old = null;
        if (HasCatalog)
        {
            Regular(index);
            try { old = Read(); }
            // Never use paths from a malformed catalog, even for cleanup.
            catch (Exception ex) when (ex is JsonException or InvalidDataException) { }
        }
        string id = Guid.NewGuid().ToString("N");
        string path = Path.Combine(root, id);
        Directory.CreateDirectory(path);
        checkDirectory(path);
        string temporary = Path.Combine(root, id + ".tmp");
        bool committed = false;
        try
        {
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string name in Files)
            {
                string source = Path.Combine(main, name);
                hashes.Add(name, Hash(source));
                File.Copy(source, Path.Combine(path, name));
            }
            var copy = new Generation(id, Build(), hashes);
            probe(Verified(copy));
            Verified(copy);
            Generation previous = null;
            if (old != null)
            {
                foreach (var candidate in new[] { old.Current, old.Previous })
                {
                    if (candidate == null || Files.All(name => candidate.Hashes[name] == hashes[name])) continue;
                    try { Verified(candidate); previous = candidate; break; }
                    catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { }
                }
            }
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new Catalog(copy, previous));
                stream.Flush(true);
            }
            File.Move(temporary, index, overwrite: true);
            committed = true;
            var installed = Read().Current;
            if (installed.Id != id || !IsCurrent(installed) || Damaged(installed).Count != 0)
                throw new InvalidDataException("Reservkopian stämmer inte med installationen.");
            if (old != null)
                foreach (var obsolete in new[] { old.Current, old.Previous })
                    if (obsolete != null && obsolete.Id != previous?.Id) RemoveCopy(obsolete.Id);
        }
        finally
        {
            if (!committed)
            {
                RemoveCopy(id);
                File.Delete(temporary);
            }
        }
    }

    void RemoveCopy(string id)
    {
        try
        {
            string path = Path.Combine(root, id);
            checkDirectory(path);
            foreach (var name in Files)
            {
                string file = Path.Combine(path, name);
                if (File.Exists(file)) { Regular(file); File.Delete(file); }
            }
            Directory.Delete(path, recursive: false);
        }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex)) { /* In use or unknown contents: keep it. */ }
    }

    internal List<string> Damaged(Generation copy)
    {
        Validate(copy);
        if (!IsCurrent(copy)) throw new InvalidDataException("Reservkopian hör till en annan installation.");
        var damaged = new List<string>();
        foreach (string name in Files)
        {
            string file = Path.Combine(main, name);
            try
            {
                Regular(file);
                if (new FileInfo(file).Length is > 0 and <= 33554432 && Hash(file) == copy.Hashes[name]) continue;
            }
            catch (FileNotFoundException) { }
            damaged.Add(name);
        }
        return damaged;
    }

    // Idempotent, one atomic replacement per damaged file. An interrupted repair can be
    // repeated from the intact snapshot, without rolling the signed build number back.
    internal int Repair()
    {
        var copy = Read().Current;
        string source = Verified(copy);
        var damaged = Damaged(copy);
        foreach (string name in damaged)
        {
            string temp = Path.Combine(main, ".repair-" + Guid.NewGuid().ToString("N") + "-" + name);
            try
            {
                File.Copy(Path.Combine(source, name), temp);
                if (Hash(temp) != copy.Hashes[name]) throw new InvalidDataException("Reparationsfilen kunde inte verifieras.");
                if (!name.EndsWith(".json", StringComparison.Ordinal)) verifyBinary(temp);
                File.Move(temp, Path.Combine(main, name), overwrite: true);
            }
            finally { File.Delete(temp); }
        }
        if (Damaged(copy).Count != 0) throw new IOException("Ofullständig reparation.");
        return damaged.Count;
    }
}
