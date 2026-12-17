using StardewGallery;

internal static class ReplayBackupChecks
{
    internal static void Run(string root)
    {
        const string name = "Farm_123";
        var profile = new SaveProfileKey(123, 45);
        string source = Path.Combine(root, "saves", name);
        string backup = Path.Combine(root, "backup");
        Directory.CreateDirectory(Path.Combine(source, "mod"));
        string farm = Path.Combine(source, name), info = Path.Combine(source, "SaveGameInfo");
        string nested = Path.Combine(source, "mod", "file");
        File.WriteAllText(farm, "farm");
        File.WriteAllText(info, "info");
        File.WriteAllText(nested, "data");
        ReplaySaveBackup copy = ReplaySaveBackup.Create(source, backup, name, profile);
        int reloads = 0;
        void Verify(bool expected, string label, string? folder = name, string? path = null, SaveProfileKey? identity = null)
        {
            if (copy.TryVerify(path ?? source, folder, identity ?? profile, out _) != expected)
                throw new InvalidOperationException("Read-only replay verification: " + label);
            int previous = reloads;
            bool loaded = copy.TryReload(path ?? source, folder, identity ?? profile, value =>
            {
                if (value != name) throw new InvalidOperationException("Wrong save selected.");
                reloads++;
            }, out _);
            if (loaded != expected || reloads != previous + (expected ? 1 : 0))
                throw new InvalidOperationException("Replay backup: " + label);
        }

        Verify(true, "identical save");
        Verify(false, "lost identity", folder: null);
        Verify(false, "switched save", folder: "Other");
        Verify(false, "switched player", identity: new(123, 46));
        Verify(false, "switched farm", identity: new(456, 45));
        Verify(false, "switched path", path: backup);
        using (File.Open(info, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Verify(false, "second file locked");
        File.WriteAllText(farm, "edit");
        using (File.Open(info, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Verify(false, "partial overwrite regression");
        if (File.ReadAllText(farm) != "edit" || File.ReadAllText(info) != "info" || File.ReadAllText(Path.Combine(backup, name)) != "farm")
            throw new InvalidOperationException("Verification overwrote a save or backup.");
        Verify(false, "same-length change");
        File.WriteAllText(farm, "farm");
        File.WriteAllText(nested, "edit");
        Verify(false, "nested file changed");
        File.WriteAllText(nested, "data");
        string extra = Path.Combine(source, "extra");
        File.WriteAllText(extra, "extra");
        Verify(false, "new file");
        File.Delete(extra);
        File.Delete(info);
        Verify(false, "missing file");
        File.WriteAllText(info, "info");
        Verify(true, "unchanged after lock released");
        if (copy.TryReload(source, name, profile, _ => throw new IOException("injected reload error"), out _))
            throw new InvalidOperationException("Reload exception was not reported.");
        File.WriteAllText(Path.Combine(backup, name), "edit");
        Verify(false, "backup changed");
        File.WriteAllText(farm, "edit");
        Verify(false, "both copies changed since capture");
        File.Delete(Path.Combine(backup, name));
        Verify(false, "incomplete backup");
        Console.WriteLine("Replay backup verification passed (read-only recovery, identity, file list, locks, hashes and failed reload).");
    }
}
