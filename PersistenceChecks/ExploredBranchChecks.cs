using StardewGallery;

internal static class ExploredBranchChecks
{
    internal static void Run()
    {
        var fs = new InMemoryStorageFileSystem();
        const string root = "test-branches";
        string folder = Path.Combine(root, "0000000000000001-0000000000000002");
        string file = Path.Combine(folder, "branches.json"), archive = Path.Combine(folder, "archive");
        ExploredBranchStore Open(long player = 2) => new(root, new(1, player), _ => { }, fs);
        EventIdentity old = new("Data/Events/Trailer_Big", "1"), current = new("Data/Events/Trailer", "1");
        var store = Open();
        Check(store.Record(old, ["r:old", " ", "r:old"]) && store.Record(current, ["r:new"]), "write branches");
        var stamp = fs.GetLastWriteTimeUtc(file);
        Check(store.Record(current, ["r:new"]) && fs.GetLastWriteTimeUtc(file) == stamp, "idempotent writes");
        Check(Open(3).ReadTokens(old).Count == 0 && !store.Record(WeddingMemento.IdentityFor("Sam"), ["r:1"]), "profile and wedding isolation");
        Check(store.Adopt(current, old) && Open().ReadTokens(current).SetEquals(["r:old", "r:new"]) && Open().ReadTokens(old).Count == 0, "adoption merges both sets");
        for (int i = 0; i < 8; i++) Check(store.Record(current, ["r:" + i]), "additional token");
        Check(fs.EnumerateFiles(archive, "*.json").Count() == 5, "five rolling backups");
        fs.OverwriteRaw(file, "bad"u8.ToArray());
        Check(Open().ReadTokens(current).Contains("r:6") && !Open().ReadTokens(current).Contains("r:7"), "latest valid backup");
        fs.OverwriteRaw(file, """{"Version":2}"""u8.ToArray());
        Check(!Open().Record(current, ["r:x"]) && fs.ReadAllText(file) == """{"Version":2}""", "future schema untouched");
        foreach (string backup in fs.EnumerateFiles(archive, "*.json")) fs.DeleteFile(backup);
        fs.OverwriteRaw(file, "bad"u8.ToArray());
        Check(!Open().Record(current, ["r:x"]) && fs.ReadAllText(file) == "bad", "unrecoverable document untouched");
        Console.WriteLine("Explored branch persistence checks passed.");
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }
}
