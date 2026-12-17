using StardewGallery;

internal static class DirectorStoreChecks
{
    internal static void Run(string tempRoot)
    {
        string root = Path.Combine(tempRoot, "director");
        string path = Path.Combine(root, "director-scripts.json");
        DirectorScriptStore Open()
        {
            var store = new DirectorScriptStore(root, _ => { });
            store.Refresh();
            return store;
        }
        static void Check(bool test, string reason)
        {
            if (!test) throw new InvalidOperationException("Director library: " + reason);
        }
        var former = new EventIdentity("Data/Events/Trailer", "A");
        var act = DirectorAct.Create(former) with { Choices = [new("p", "hash", 2)], VersionKey = "v" };
        var script = new DirectorScript(Guid.NewGuid(), "  春天 🎬  ", "Leah",
            [act, act with { Id = Guid.NewGuid(), Enabled = false }, DirectorAct.Create(new("Data/Events/Unknown", "A"))])
            { Order = DirectorOrder.AllRoutes, Mode = DirectorMode.Cinema, Fallback = DirectorFallback.OriginalOrFirst };
        var first = Open();
        Check(first.Save(script), "fresh write");
        var other = Open();
        Check(other.Active is { Name: "春天 🎬", Mode: DirectorMode.Cinema, Acts.Length: 3 } copy
            && copy.Acts[0].Choices.Single().Option == 2 && !copy.Acts[1].Enabled && copy.Acts[1].VersionKey == "v", "round trip");
        var second = script with { Id = Guid.NewGuid(), Name = "第二卷" };
        Check(other.Save(second) && first.Save(script) && Open().Scripts.Count == 2, "shared file is re-read before writing");
        Check(first.Adopt(new("Data/Events/Trailer_Big", "A"), former)
            && Open().Scripts.All(s => s.Acts.Count(a => a.Asset == "Data/Events/Trailer_Big") == 2
                && s.Acts[2].Asset == "Data/Events/Unknown"), "migrate repeated exact identities only");
        Check(other.Delete(second.Id) && Open().Scripts.Single().Id == script.Id, "delete by id");
        for (int i = 1; i <= 7; i++) Check(first.Save(script with { Name = i.ToString() }), "rename");
        Check(Directory.GetFiles(Path.Combine(root, "archive"), "director-scripts-*.json").Length == 5, "five backups");
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Check(!first.Delete(script.Id) && first.Status == StorageReadStatus.Unavailable, "temporary lock");
        Check(first.Save(second) && first.Scripts.Count == 2, "retry preserves other script");
        File.WriteAllText(path, """{"Version":1,"Scripts":[null]}""");
        var restored = Open();
        Check(restored.Active?.Name == "7" && restored.Save(second), "invalid structure uses latest backup");
        var future = """{"Version":2,"Scripts":{}}""";
        File.WriteAllText(path, future);
        Check(!restored.Save(script) && restored.Status == StorageReadStatus.ReadOnly && File.ReadAllText(path) == future, "future schema");
        var fs = new InMemoryStorageFileSystem();
        fs.CreateDirectory(root);
        fs.OverwriteRaw(path, [0]);
        Check(!new DirectorScriptStore(root, _ => { }, fs).Save(script) && fs.ReadAllBytes(path).SequenceEqual(new byte[] { 0 }), "damage without backup");
        Console.WriteLine("Director library checks passed (round trip, migration, locks, retry, backups and schema).");
    }
}
