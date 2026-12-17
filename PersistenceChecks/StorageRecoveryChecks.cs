using System.Text;
using StardewGallery;

internal static class StorageRecoveryChecks
{
    private static readonly SaveProfileKey Profile = new(12, 34);
    private static readonly EventIdentity Story = new("Data/Events/Town", "test");
    private static readonly byte[] Png = ManagedPngEncoder.EncodeRgba([1, 2, 3, 255], 1, 1);

    internal static void Run(string temp)
    {
        string root = Path.Combine(temp, "recovery");
        CheckTemporaryLocks(root);
        CheckPendingBranches(root);
        CheckFutureVersions(root);
        CheckArchiveRecovery(root);
        CheckInjectedFaults(root);
        Console.WriteLine("Storage recovery checks passed (locks, permissions, schema, archives and failed commits).");
    }

    private static void CheckTemporaryLocks(string root)
    {
        StoryChronicleStore Chronicle() => new(root, Profile, _ => { });
        ExploredBranchStore Branches() => new(root, Profile, _ => { });
        EventPhotoStore Album() => new(root, Profile, _ => { });
        var dates = Chronicle();
        var branches = Branches();
        var album = Album();
        foreach (string id in new[] { "A", "B" })
        {
            Check(dates.RecordIfAbsent(id, 1, "fall", 2), "seed date");
            Check(branches.Record(Story, [id]), "seed branch");
            album.Add(Story, Png, Png);
        }
        string profile = album.ProfileDirectory;
        string photoIndex = Path.Combine(album.EventDirectory(Story), "index.json");
        string chronicle = Path.Combine(profile, "chronicle.json");
        string branchPath = Path.Combine(profile, "branches.json");
        dates = Chronicle();
        branches = Branches();
        album = Album();
        using (File.Open(chronicle, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        using (File.Open(branchPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        using (File.Open(photoIndex, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Check(dates.TryGet("A") is null && dates.TryRecordIfAbsent("C", 1, "fall", 3) == StoryChronicleRecordStatus.Failed,
                "locked chronicle is transient, never cached as an old backup");
            Check(branches.ReadTokens(Story).Count == 0 && !branches.Record(Story, ["pending"]), "locked branches blocked");
            Check(album.Read(Story).ReadOnly, "locked photo index is not writable");
            ExpectFailure(() => album.Add(Story, Png, Png), "locked photo write");
        }
        Check(dates.RecordIfAbsent("C", 1, "fall", 3) && Chronicle().All().Keys.ToHashSet().SetEquals(["A", "B", "C"]),
            "chronicle retains newest date on retry");
        Check(branches.Record(Story, ["C"]) && Branches().ReadTokens(Story).SetEquals(["A", "B", "C", "pending"]),
            "branches merge pending tokens with the newest file");
        album.Add(Story, Png, Png);
        Check(Album().Read(Story).Photos.Count == 3, "photo index retains newest entry on retry");
        Album().Add(Story, Png, Png);
        album.Add(Story, Png, Png);
        Check(Album().Read(Story).Photos.Count == 5, "an existing photo cache cannot discard a newer committed entry");
    }

    private static void CheckPendingBranches(string root)
    {
        var fs = new Faults();
        var other = new EventIdentity("Data/Events/Beach", Story.EventId);
        ExploredBranchStore Open() => new(root, Profile, _ => { }, fs);
        Check(Open().Record(Story, ["known"]), "seed branch for automatic retry");
        var store = Open();
        fs.Fault = "access";
        Check(!store.Record(Story, ["first"]) && !store.Record(other, ["second"]), "retain pending branches by full identity");
        fs.Fault = "";
        Check(Open().Record(Story, ["newer"]), "a newer readable file can appear during a lock");
        for (int i = 0; i < 301; i++) store.RetryPending();
        Check(Open().ReadTokens(Story).SetEquals(["known", "newer", "first"]) && Open().ReadTokens(other).SetEquals(["second"])
            && new ExploredBranchStore(root, new(12, 35), _ => { }, fs).ReadTokens(Story).Count == 0,
            "background retry merges with disk without another replay or leaking between players");
        fs.Fault = "replace";
        Check(!store.Record(Story, ["after-write-error"]), "write failure keeps pending tokens");
        fs.Fault = "";
        Check(Open().Record(Story, ["latest"]), "record updated after failed write");
        for (int i = 0; i < 301; i++) store.RetryPending();
        Check(Open().ReadTokens(Story).SetEquals(["known", "newer", "first", "latest", "after-write-error"]),
            "retry after failed replacement rereads and merges the newest branch data");
        fs.Fault = "access";
        Check(!store.Record(Story, ["before-exit"]), "queue pending branch before leaving the save");
        fs.Fault = "";
        store.RetryPending(immediately: true);
        Check(Open().ReadTokens(Story).Contains("before-exit"), "the final retry bypasses the timer at a profile boundary");
    }

    private static void CheckFutureVersions(string root)
    {
        var fs = new InMemoryStorageFileSystem();
        var other = new EventIdentity("Data/Events/Beach", "other");
        FavoriteEventStore Favorites() => new(root, _ => { }, fs);
        EventNameStore Names() => new(root, _ => { }, fs);
        ScenicPinStore Pins() => new(root, _ => { }, fs);
        EventPhotoStore Album() => new(root, Profile, _ => { }, fs);
        var wedding = WeddingMemento.IdentityFor("Sam");
        foreach (string label in new[] { "first", "second" })
        {
            Names().Set(Story, label);
            Pins().Set("Sam", label);
            Favorites().Toggle(Story);
            Album().Add(wedding, Png, Png);
        }
        // An open page may have read v1 before the primary changed. Writes must not trust that cache.
        byte[] originalPins = fs.ReadAllBytes(Path.Combine(root, "scenic-pins.json"));
        Check(!Pins().Set("Sam", new string('a', 4 * 1024 * 1024))
            && fs.ReadAllBytes(Path.Combine(root, "scenic-pins.json")).SequenceEqual(originalPins),
            "a write beyond the supported size leaves the previous document readable");
        var openNames = Names();
        var openPins = Pins();
        var openFavorites = Favorites();
        var openAlbum = Album();
        Check(openNames.Get(Story) == "second" && openPins.Get("Sam") == "second" && !openFavorites.IsReadOnly
            && openAlbum.Read(wedding).Photos.Count == 2, "load writable v1 caches");
        void Protect(string path, string body, Action modify)
        {
            byte[] future = Encoding.UTF8.GetBytes(body);
            fs.OverwriteRaw(path, future);
            modify();
            Check(fs.ReadAllBytes(path).SequenceEqual(future), "newer document remains byte-identical");
        }
        Protect(Path.Combine(root, "favorite-events.json"), """{"Favorites":{"custom":true},"Version":2}""",
            () => Check(Favorites().IsReadOnly && !Favorites().Toggle(other) && !openFavorites.Toggle(other), "future favorites"));
        Protect(Path.Combine(root, "favorite-events.json"), """{"Version":4294967296,"Favorites":[]}""",
            () => Check(!Favorites().Toggle(other), "version beyond signed 32-bit range"));
        Protect(Path.Combine(root, "favorite-events.json"), "{\"Version\":2,\"future\":\"" + new string('x', 4 * 1024 * 1024) + "\"}",
            () => Check(!Favorites().Toggle(other), "an oversized future document is not evidence of corruption"));
        Protect(Path.Combine(root, "event-names.json"), """{"Version":2,"Names":["name"]}""",
            () => Check(!Names().Set(Story, "lost") && !openNames.Set(Story, "lost"), "future names"));
        Protect(Path.Combine(root, "scenic-pins.json"), """{"Version":2,"Pins":{"Sam":1}}""",
            () => Check(Pins().IsReadOnly && !Pins().Set("Sam", "new") && !openPins.Set("Sam", "new"), "future pins"));
        Protect(Path.Combine(Album().EventDirectory(wedding), "index.json"), """{"Version":2,"Photos":{"future":1}}""",
            () =>
            {
                Check(Album().ReadWeddingMemories().Count == 0 && Album().Read(wedding).ReadOnly, "future wedding index");
                ExpectFailure(() => Album().Add(wedding, Png, Png), "future photo write");
                ExpectFailure(() => openAlbum.Add(wedding, Png, Png), "future photo write from open page");
            });
    }

    private static void CheckArchiveRecovery(string root)
    {
        var fs = new InMemoryStorageFileSystem();
        var wedding = WeddingMemento.IdentityFor("Leah");
        EventPhotoStore Album() => new(root, Profile, _ => { }, fs);
        var album = Album();
        WeddingDateRecord date = new(3, "winter", 2);
        EventPhoto a = album.Add(wedding, Png, Png, date);
        EventPhoto b = album.Add(wedding, Png, Png);
        EventPhoto c = album.Add(wedding, Png, Png);
        album.Archive(wedding, a.Id);
        // Simulate interruption after the original was archived but the thumbnail stayed behind.
        fs.WriteNewFlushed(album.ImagePath(wedding, a.Id, true), Png);
        fs.DeleteFile(album.ImagePath(wedding, b.Id));
        fs.DeleteFile(album.ImagePath(wedding, c.Id, true));
        fs.OverwriteRaw(Path.Combine(album.EventDirectory(wedding), "index.json"), "{"u8.ToArray());
        EventPhotoSet set = Album().ReadWeddingMemories().Single().Photos;
        Check(set.Photos.Select(p => p.Id).SequenceEqual([b.Id, c.Id]) && set.CoverId is null && set.WeddingDate == date,
            "archived cover stays removed; single surviving files and wedding date remain");
        var recovered = Album();
        recovered.Add(wedding, Png, Png);
        Check(Album().Read(wedding).Photos.All(photo => photo.Id != a.Id) &&
            fs.FileExists(album.ImagePath(wedding, a.Id, true)), "recovery never deletes an orphaned file");
    }

    private static void CheckInjectedFaults(string root)
    {
        var fs = new Faults();
        var other = new EventIdentity("Data/Events/Beach", "other");
        FavoriteEventStore Favorites() => new(root, _ => { }, fs);
        Check(Favorites().Toggle(Story) && Favorites().Toggle(other), "seed favorites");
        string file = Path.Combine(root, "favorite-events.json");
        fs.Inner.OverwriteRaw(file, "{"u8.ToArray());
        foreach (string fault in new[] { "enumerate", "timestamp" })
        {
            fs.Fault = fault;
            var store = Favorites();
            Check(store.IsReadOnly, "failed backup scan is protected");
            fs.Fault = "";
            Check(!store.Toggle(Story) && !store.Set(other, true) && !store.Adopt(other, Story)
                && fs.ReadAllText(file) == "{", "cannot publish an empty writable favorites cache");
        }
        EventPhotoStore Album() => new(root, Profile, _ => { }, fs);
        var album = Album();
        string dir = album.EventDirectory(Story);
        string index = Path.Combine(dir, "index.json");
        foreach (string fault in new[] { "move", "write" })
        {
            fs.Fault = fault;
            ExpectFailure(() => album.Add(Story, Png, Png), fault);
            Check(!fs.EnumerateFiles(dir, "*").Any(), "failed first commit leaves no unreferenced files");
        }
        fs.Fault = "";
        EventPhoto first = album.Add(Story, Png, Png);
        album.Add(Story, Png, Png);
        byte[] before = fs.ReadAllBytes(index);
        string previousTemp = Path.Combine(dir, "historical.tmp");
        fs.WriteNewFlushed(previousTemp, "existing"u8.ToArray());
        fs.Fault = "replace";
        ExpectFailure(() => album.Add(Story, Png, Png), "replace");
        Check(fs.EnumerateFiles(dir, "*.tmp").SequenceEqual([previousTemp]) && fs.ReadAllText(previousTemp) == "existing"
            && fs.EnumerateFiles(dir, "*.png").Count() == 4
            && fs.ReadAllBytes(index).SequenceEqual(before), "failed replace cleans only the new files");
        fs.Fault = "access";
        album = Album();
        Check(album.Read(Story).ReadOnly && !album.Adopt(other, Story), "access failure blocks adoption");
        fs.Fault = "";
        album.SetCover(Story, first.Id);
        Check(Album().Read(Story).Photos.Count == 2, "retry after access denial preserves both photos");
        fs.Inner.OverwriteRaw(index, "{"u8.ToArray());
        foreach (string fault in new[] { "directory", "image" })
        {
            fs.Fault = fault;
            var retry = Album();
            Check(retry.Read(Story).ReadOnly, "uncertain archive or active image state cannot drop photo records");
            ExpectFailure(() => retry.Add(Story, Png, Png), "unverified recovery blocks writes");
            Check(fs.ReadAllText(index) == "{", "inaccessible photo is not a deletion");
            fs.Fault = "";
        }
        Check(Album().Read(Story).Photos.Count == 2, "unlocked originals remain available");
    }

    private static void ExpectFailure(Action action, string label)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { return; }
        throw new InvalidOperationException("Expected storage failure: " + label);
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Storage recovery: " + label);
    }

    private sealed class Faults : IStorageFileSystem
    {
        internal readonly InMemoryStorageFileSystem Inner = new();
        internal string Fault = "";
        public bool FileExists(string path) => Inner.FileExists(path);
        public bool DirectoryExists(string path) => Inner.DirectoryExists(path);
        public void CreateDirectory(string path) => Inner.CreateDirectory(path);
        public byte[] ReadAllBytes(string path) => Inner.ReadAllBytes(path);
        public string ReadAllText(string path) => Inner.ReadAllText(path);
        public Stream OpenRead(string path) => Inner.OpenRead(path);
        public long GetFileLength(string path) => Fault == "access" || Fault == "image" && path.EndsWith(".png")
            ? throw new UnauthorizedAccessException() : Inner.GetFileLength(path);
        public DateTime GetLastWriteTimeUtc(string path) => Fault == "timestamp" ? throw new IOException() : Inner.GetLastWriteTimeUtc(path);
        public void WriteNewFlushed(string path, byte[] bytes)
        {
            Inner.WriteNewFlushed(path, bytes);
            if (Fault == "write" && path.EndsWith(".tmp")) throw new IOException();
        }
        public void ReplaceFile(string a, string b, string c)
        {
            if (Fault == "replace") throw new IOException();
            Inner.ReplaceFile(a, b, c);
        }
        public void MoveFile(string a, string b)
        {
            if (Fault == "move") throw new IOException();
            Inner.MoveFile(a, b);
        }
        public void CopyFile(string a, string b) => Inner.CopyFile(a, b);
        public void DeleteFile(string path) => Inner.DeleteFile(path);
        public IEnumerable<string> EnumerateFiles(string dir, string pattern)
            => Fault == "enumerate" ? throw new IOException() : Inner.EnumerateFiles(dir, pattern);
        public IEnumerable<string> EnumerateDirectories(string dir) =>
            Fault == "directory" ? throw new UnauthorizedAccessException() : Inner.EnumerateDirectories(dir);
    }
}
