using StardewGallery;

internal static class StoryChronicleChecks
{
    internal static void Run(string tempRoot)
    {
        string root = Path.Combine(tempRoot, "chronicles");
        SaveProfileKey profile = new(1, 2);
        StoryChronicleStore Open(SaveProfileKey key) => new(root, key, _ => { });
        var store = Open(profile);
        Check(store.RecordIfAbsent(" first ", 1, "SPRING", 3) && !store.RecordIfAbsent("first", 2, "fall", 7), "first date wins");
        Check(store.RecordIfAbsent("second", 1, "spring", 3) && Open(profile).TryGet("first") == new StoryDateRecord(1, "spring", 3, 1)
            && store.TryGet("second")!.Order == 2, "normalized date and same-day order");
        Check(!store.RecordIfAbsent("bad", 1, "unknown", 3) && !store.RecordIfAbsent(" ", 1, "spring", 1), "invalid inputs");
        Check(Open(new(2, 2)).RecordIfAbsent("first", 3, "winter", 4) && Open(new(1, 3)).TryGet("first") is null
            && Open(profile).TryGet("first")!.Year == 1, "farm and split-screen player folders are isolated");
        for (int i = 0; i < 8; i++) Check(store.RecordIfAbsent("more" + i, 2, "summer", 4), "additional entry");
        string folder = Path.Combine(root, "0000000000000001-0000000000000002");
        string archive = Path.Combine(folder, "archive"), file = Path.Combine(folder, "chronicle.json");
        Check(Directory.GetFiles(archive, "chronicle-*.json").Length == 5, "five rolling backups");
        File.WriteAllText(file, "{");
        var recovered = Open(profile);
        Check(recovered.TryGet("more6") is not null && recovered.TryGet("more7") is null
            && recovered.RecordIfAbsent("recovered", 3, "winter", 1), "recover newest valid backup and write again");
        File.WriteAllText(file, """{"Version":2,"Records":"future shape"}""");
        Check(!Open(profile).RecordIfAbsent("future", 1, "summer", 1) && File.ReadAllText(file).Contains("future shape"),
            "future schema protected even with backups");
        var fs = new InMemoryStorageFileSystem();
        fs.OverwriteRaw(file, "damaged"u8.ToArray());
        var damaged = new StoryChronicleStore(root, profile, _ => { }, fs);
        Check(damaged.TryRecordIfAbsent("bad", 1, "summer", 1) == StoryChronicleRecordStatus.ReadOnly
            && !damaged.RecordIfAbsent("bad", 1, "summer", 1) && fs.ReadAllText(file) == "damaged",
            "damaged file without backups stays read-only and protected");
        var flaky = new FlakyWriteFileSystem(new InMemoryStorageFileSystem()) { FailNextWrites = 1 };
        var retryStore = new StoryChronicleStore(root, profile, _ => { }, flaky);
        Check(retryStore.TryRecordIfAbsent(" ", 1, "spring", 1) == StoryChronicleRecordStatus.InvalidInput, "invalid input status");
        Check(retryStore.TryRecordIfAbsent("transient", 2, "fall", 9) == StoryChronicleRecordStatus.Failed
            && retryStore.TryGet("transient") is null, "transient IO error reports Failed without polluting memory");
        Check(retryStore.TryRecordIfAbsent("transient", 2, "fall", 9) == StoryChronicleRecordStatus.Recorded
            && retryStore.TryGet("transient") == new StoryDateRecord(2, "fall", 9, 1), "retry after transient IO error succeeds");
        Check(retryStore.TryRecordIfAbsent("transient", 3, "winter", 1) == StoryChronicleRecordStatus.AlreadyRecorded,
            "duplicate entry reports AlreadyRecorded");
        Console.WriteLine("Story chronicle persistence checks passed.");
    }

    private sealed class FlakyWriteFileSystem(IStorageFileSystem inner) : IStorageFileSystem
    {
        internal int FailNextWrites;
        public bool FileExists(string path) => inner.FileExists(path);
        public bool DirectoryExists(string path) => inner.DirectoryExists(path);
        public void CreateDirectory(string path) => inner.CreateDirectory(path);
        public byte[] ReadAllBytes(string path) => inner.ReadAllBytes(path);
        public string ReadAllText(string path) => inner.ReadAllText(path);
        public Stream OpenRead(string path) => inner.OpenRead(path);
        public long GetFileLength(string path) => inner.GetFileLength(path);
        public DateTime GetLastWriteTimeUtc(string path) => inner.GetLastWriteTimeUtc(path);
        public void WriteNewFlushed(string path, byte[] bytes)
        {
            if (FailNextWrites > 0) { FailNextWrites--; throw new IOException("Simulated transient lock."); }
            inner.WriteNewFlushed(path, bytes);
        }
        public void ReplaceFile(string sourceFileName, string destinationFileName, string destinationBackupFileName)
            => inner.ReplaceFile(sourceFileName, destinationFileName, destinationBackupFileName);
        public void MoveFile(string sourceFileName, string destinationFileName) => inner.MoveFile(sourceFileName, destinationFileName);
        public void CopyFile(string sourceFileName, string destinationFileName) => inner.CopyFile(sourceFileName, destinationFileName);
        public void DeleteFile(string path) => inner.DeleteFile(path);
        public IEnumerable<string> EnumerateFiles(string directory, string searchPattern) => inner.EnumerateFiles(directory, searchPattern);
        public IEnumerable<string> EnumerateDirectories(string directory) => inner.EnumerateDirectories(directory);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Chronicle: " + message);
    }
}
