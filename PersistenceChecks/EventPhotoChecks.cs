using System.Text.Json.Nodes;
using System.Buffers.Binary;
using System.IO.Compression;
using StardewGallery;

internal static class EventPhotoChecks
{
    internal static void Run()
    {
        string root = Path.Combine(Environment.CurrentDirectory, "PersistenceChecks", "bin", "photo-checks-" + Guid.NewGuid().ToString("N"));
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
        SaveProfileKey profile = new(10, 20);
        EventIdentity identity = new("Data/Events/Town", "a/b:../event");
        EventPhotoStore NewStore() => new(root, profile, _ => { });
        EventPhotoStore store = NewStore();
        Check(store.Read(identity).Photos.Count == 0, "empty catalog");
        EventPhoto first = store.Add(identity, png, png);
        EventPhoto second = store.Add(identity, png, png);
        Check(store.Read(identity).CoverId == first.Id, "first photo sets cover; next photo preserves selection");
        Check(NewStore().Read(identity).Photos.Count == 2, "photos survive restart");
        Check(NewStore().Read(new EventIdentity("data\\events\\TOWN", identity.EventId)).CoverId == first.Id, "asset case and slashes normalize");
        Check(NewStore().Read(new EventIdentity(identity.AssetName, identity.EventId.ToUpperInvariant())).Photos.Count == 0, "event IDs remain case-sensitive");
        Check(new EventPhotoStore(root, new SaveProfileKey(11,20), _ => { }).Read(identity).Photos.Count == 0, "farm isolation");
        Check(new EventPhotoStore(root, new SaveProfileKey(10,21), _ => { }).Read(identity).Photos.Count == 0, "player isolation");
        Check(store.Read(new EventIdentity("Data/Events/Beach", identity.EventId)).Photos.Count == 0, "same ID in another asset stays separate");
        Check(Path.GetFullPath(store.ImagePath(identity, first.Id)).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar), "event IDs cannot escape root");
        Throws(() => store.ImagePath(identity,"../other"), "invalid filename rejected");
        store.SetCover(identity, second.Id);
        Check(NewStore().Read(identity).CoverId == second.Id, "replace persisted cover");
        store.SetCover(identity, null);
        Check(NewStore().Read(identity).CoverId is null && NewStore().Read(identity).Photos.Count == 2, "default preserves photos");
        EventPhoto third = store.Add(identity,png,png);
        Check(store.Read(identity).CoverId is null, "new capture respects explicit default");
        store.SetCover(identity,second.Id);
        store.Archive(identity,second.Id);
        Check(NewStore().Read(identity).Photos.Count == 2 && NewStore().Read(identity).CoverId is null, "removing cover restores default");
        Check(!File.Exists(store.ImagePath(identity,second.Id)), "removed photo moved from active directory");
        Check(Directory.EnumerateFiles(Path.Combine(store.EventDirectory(identity),"archive"),second.Id+".png",SearchOption.AllDirectories).Any(), "original photo archived");
        Throws(() => store.SetCover(identity,Guid.NewGuid().ToString("N")), "foreign photo rejected");
        File.Move(store.ImagePath(identity,third.Id),store.ImagePath(identity,third.Id)+".missing");
        Throws(() => store.SetCover(identity,third.Id), "missing photo cannot be selected");
        Check(store.Read(identity).CoverId is null, "failed selection preserves mapping");
        Throws(() => store.Add(identity,new byte[24],png), "invalid PNG header rejected");
        byte[] oversized = png.ToArray();
        oversized[16] = 127;
        Throws(() => store.Add(identity,oversized,png), "oversized PNG rejected before writing");
        string index = Path.Combine(store.EventDirectory(identity),"index.json");
        byte[] good = File.ReadAllBytes(index);
        File.WriteAllText(index,"{ broken");
        EventPhotoSet recovered = NewStore().Read(identity);
        Check(!recovered.ReadOnly && recovered.Photos.Count > 0, "corrupt index recovers archived valid index");
        File.WriteAllBytes(index,good);
        JsonNode future = JsonNode.Parse(good)!;
        future["Version"] = 999;
        File.WriteAllText(index,future.ToJsonString());
        EventPhotoStore protectedStore = NewStore();
        Check(protectedStore.Read(identity).ReadOnly, "future schema is read-only without fallback");
        string before = File.ReadAllText(index);
        Throws(() => protectedStore.Add(identity,png,png), "future schema blocks writes");
        Check(File.ReadAllText(index) == before,"future schema untouched");
        EventIdentity corruptIdentity = new("Data/Events/Forest","broken");
        Directory.CreateDirectory(store.EventDirectory(corruptIdentity));
        File.WriteAllText(Path.Combine(store.EventDirectory(corruptIdentity),"index.json"),"null");
        Check(NewStore().Read(corruptIdentity).ReadOnly,"unrecoverable catalog stays read-only");
        byte[] source = [18, 42, 96, 255];
        byte[] artwork = ReadFramePixels("assets/PolaroidCardFrame.png");
        var frame = PolaroidCardLayout.ComposeFrameRgba(source, 1, 1, artwork);
        Check((frame.Width, frame.Height) == (1200, 896) && PolaroidCardLayout.ComputeGeometry(false) == (1200, 896), "fixed card dimensions");
        int center = (360 * frame.Width + 600) * 4;
        Check(artwork[center + 3] == 0 && frame.Rgba.AsSpan(center, 4).SequenceEqual(source), "center shows the photo");
        foreach (var (x, y) in new[] { (110, 102), (1070, 790) })
        {
            int offset = (y * frame.Width + x) * 4;
            var pixel = artwork.AsSpan(offset, 4);
            Check(pixel[3] == 255 && !pixel.SequenceEqual(source) && frame.Rgba.AsSpan(offset, 4).SequenceEqual(pixel), "opaque leather corner and wax seal");
        }
        byte[] card = ManagedPngEncoder.EncodeRgba(frame.Rgba, frame.Width, frame.Height);
        string fileName = PolaroidCardLayout.BuildExportFileName("Town", DateTime.Now, first.Id);
        string exported = PolaroidCardLayout.WriteExport(root, fileName, card);
        using (var stream = File.OpenRead(Path.Combine(root,"exports", Path.GetFileName(exported))))
            Check(EventPhotoStore.ValidatePng(stream) == (1200,896), "exported PNG IHDR");
        Check(exported != PolaroidCardLayout.WriteExport(root, fileName, card) && File.ReadAllText(index) == before &&
            !Directory.EnumerateFiles(Path.Combine(root,"exports"), "*.pending").Any(), "collision-safe exports preserve read-only index");
        CheckManagedPhotos(root, profile);
        CheckAdoption(root, png);
        CheckBackupCap(root, png);
        var crop = PhotoImageLayout.Crop(1600,1200,265,149);
        Check(crop.Width == 1600 && crop.Height < 1200 && crop.Y > 0,"portraitish source center crops without distortion");
        Check(PhotoImageLayout.Fit(3840,2160,512,288) == (512,288),"thumbnail dimensions bounded");
        Console.WriteLine("Event photo persistence checks passed (artifacts preserved).");
    }
    // Decode the repository's non-interlaced 8-bit RGBA fixture, including all five PNG row filters.
    private static byte[] ReadFramePixels(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        reader.ReadBytes(8);
        using var compressed = new MemoryStream();
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(reader.ReadBytes(4));
            string type = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
            byte[] data = reader.ReadBytes(length);
            reader.ReadUInt32();
            if (type == "IHDR")
                Check(BinaryPrimitives.ReadInt32BigEndian(data) == 1200 && BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(4)) == 896
                    && data[8] == 8 && data[9] == 6 && data[12] == 0, "RGBA frame header");
            if (type == "IDAT") compressed.Write(data);
        }
        compressed.Position = 0;
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress);
        using var rows = new BinaryReader(inflater);
        const int stride = 1200 * 4;
        byte[] pixels = new byte[stride * 896];
        for (int row = 0; row < 896; row++)
        {
            int filter = rows.ReadByte();
            byte[] scan = rows.ReadBytes(stride);
            for (int x = 0; x < stride; x++)
            {
                int i = row * stride + x;
                int left = x >= 4 ? pixels[i - 4] : 0;
                int above = row > 0 ? pixels[i - stride] : 0;
                int corner = row > 0 && x >= 4 ? pixels[i - stride - 4] : 0;
                int predictor = filter switch
                {
                    0 => 0, 1 => left, 2 => above, 3 => (left + above) / 2,
                    4 => Paeth(left, above, corner), _ => throw new InvalidDataException("Invalid PNG filter.")
                };
                pixels[i] = unchecked((byte)(scan[x] + predictor));
            }
        }
        return pixels;

        static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int da = Math.Abs(p - a), db = Math.Abs(p - b), dc = Math.Abs(p - c);
            return da <= db && da <= dc ? a : db <= dc ? b : c;
        }
    }

    /// <summary>2.10.0 merges each Trailer_Big copy of a trailer event into the Trailer entry.</summary>
    private static void CheckAdoption(string root, byte[] png)
    {
        SaveProfileKey profile = new(30, 40);
        EventPhotoStore NewStore() => new(root, profile, _ => { });
        EventIdentity current = new("Data/Events/Trailer", "35"), former = new("Data/Events/Trailer_Big", "35");
        EventPhotoStore store = NewStore();
        EventPhoto kept = store.Add(current, png, png);
        EventPhoto moved = store.Add(former, png, png), other = store.Add(former, png, png);
        store.SetCover(current, null);
        store.SetCover(former, other.Id);
        Check(NewStore().Adopt(current, former), "former photos adopted");
        EventPhotoStore reloaded = NewStore();
        EventPhotoSet merged = reloaded.Read(current);
        Check(merged.Photos.Select(photo => photo.Id).SequenceEqual([kept.Id, moved.Id, other.Id]) && merged.CoverId == other.Id,
            "adopted photos follow the current ones and bring the former cover when none is chosen");
        Check(merged.Photos.All(photo => File.Exists(reloaded.ImagePath(current, photo.Id)) && File.Exists(reloaded.ImagePath(current, photo.Id, true))),
            "adopted images are in the current folder");
        Check(File.Exists(reloaded.ImagePath(former, moved.Id)) && reloaded.Read(former).Photos.Count == 0
            && Directory.EnumerateFiles(Path.Combine(reloaded.EventDirectory(former), "archive"), "index-adopted-*.json").Count() == 1,
            "former images stay on disk and its catalog is retired");
        reloaded.Archive(current, moved.Id);
        Check(!NewStore().Adopt(current, former) && NewStore().Read(current).Photos.All(photo => photo.Id != moved.Id),
            "a photo archived after adoption does not return");

        // An adoption interrupted after its commit resumes without duplicates.
        EventIdentity resumedCurrent = new("Data/Events/Trailer", "36"), resumedFormer = new("Data/Events/Trailer_Big", "36");
        EventPhoto shared = store.Add(resumedFormer, png, png);
        Check(store.Adopt(resumedCurrent, resumedFormer), "second event adopted");
        string retired = Directory.EnumerateFiles(Path.Combine(store.EventDirectory(resumedFormer), "archive"), "index-adopted-*.json").Single();
        File.Copy(retired, Path.Combine(store.EventDirectory(resumedFormer), "index.json"));
        Check(NewStore().Adopt(resumedCurrent, resumedFormer) && NewStore().Read(resumedCurrent).Photos.Count(photo => photo.Id == shared.Id) == 1,
            "a repeated adoption keeps one copy of each photo");

        // The game ID keeps surrounding spaces; saved photos stay keyed by the trimmed ID.
        EventIdentity spaced = new("Data/Events/Town", "123 ");
        EventPhoto spacedPhoto = store.Add(new EventIdentity("Data/Events/Town", "123"), png, png);
        Check(NewStore().Read(spaced).Photos.Single().Id == spacedPhoto.Id && NewStore().EventDirectory(spaced) == store.EventDirectory(new("Data/Events/Town", "123")),
            "a trailing-space game ID reads photos saved under the trimmed ID");
    }

    private static void CheckManagedPhotos(string root, SaveProfileKey profile)
    {
        byte[] pixels = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        byte[] thumb = ManagedPngEncoder.ResizeRgba(pixels, 4, 2, 2, 1, out int w, out int h);
        Check(thumb.SequenceEqual(pixels.Take(4).Concat(pixels.Skip(8).Take(4))), "thumbnail samples RGBA channels together");
        byte[] png = ManagedPngEncoder.EncodeRgba(pixels, 4, 2);
        byte[] small = ManagedPngEncoder.EncodeRgba(thumb, w, h);
        Check(EventPhotoStore.ValidatePng(new MemoryStream(png)) == (4, 2)
            && EventPhotoStore.ValidatePng(new MemoryStream(small)) == (2, 1), "managed PNG dimensions");
        var fs = new EnumerationFaults();
        List<string> warnings = [];
        EventPhotoStore Open() => new(root, profile, warnings.Add, fs);
        var store = Open();
        EventIdentity old = WeddingMemento.IdentityFor("Former"), current = WeddingMemento.IdentityFor("Current");
        EventPhoto photo = store.Add(old, png, small);
        Check(store.ReadWeddingMemories().Single().Identity == old && store.Adopt(current, old)
            && store.ReadWeddingMemories().Single().Identity == current, "wedding identity follows adoption after initial scan");
        Check(fs.ReadAllBytes(store.ImagePath(current, photo.Id)).SequenceEqual(png), "managed PNG stored intact");
        fs.FailDirectories = true;
        Check(Open().ReadWeddingMemories().Count == 0 && warnings.Count > 0, "inaccessible profile enumeration degrades safely");
        fs.FailDirectories = false;
        fs.FailFiles = true;
        fs.Inner.OverwriteRaw(Path.Combine(store.EventDirectory(current), "index.json"), "{"u8.ToArray());
        warnings.Clear();
        Check(Open().Read(current).ReadOnly && warnings.Any(w => w.Contains("Injected")), "backup enumeration failure preserves damaged index");
        warnings.Clear();
        Check(Open().ReadWeddingMemories().Count == 0 && warnings.Count > 0, "unreadable wedding archives skipped");
    }

    private sealed class EnumerationFaults : IStorageFileSystem
    {
        internal readonly InMemoryStorageFileSystem Inner = new();
        internal bool FailDirectories;
        internal bool FailFiles;
        public bool FileExists(string path) => Inner.FileExists(path);
        public bool DirectoryExists(string path) => Inner.DirectoryExists(path);
        public void CreateDirectory(string path) => Inner.CreateDirectory(path);
        public byte[] ReadAllBytes(string path) => Inner.ReadAllBytes(path);
        public string ReadAllText(string path) => Inner.ReadAllText(path);
        public Stream OpenRead(string path) => Inner.OpenRead(path);
        public long GetFileLength(string path) => Inner.GetFileLength(path);
        public DateTime GetLastWriteTimeUtc(string path) => Inner.GetLastWriteTimeUtc(path);
        public void WriteNewFlushed(string path, byte[] bytes) => Inner.WriteNewFlushed(path, bytes);
        public void ReplaceFile(string sourceFileName, string destinationFileName, string destinationBackupFileName) => Inner.ReplaceFile(sourceFileName, destinationFileName, destinationBackupFileName);
        public void MoveFile(string sourceFileName, string destinationFileName) => Inner.MoveFile(sourceFileName, destinationFileName);
        public void CopyFile(string sourceFileName, string destinationFileName) => Inner.CopyFile(sourceFileName, destinationFileName);
        public void DeleteFile(string path) => Inner.DeleteFile(path);
        public IEnumerable<string> EnumerateFiles(string directory, string searchPattern) => FailFiles ? throw new IOException("Injected enumeration failure") : Inner.EnumerateFiles(directory, searchPattern);
        public IEnumerable<string> EnumerateDirectories(string directory) => FailDirectories ? throw new UnauthorizedAccessException("Injected enumeration failure") : Inner.EnumerateDirectories(directory);
    }

    private static void CheckBackupCap(string root, byte[] png)
    {
        EventPhotoStore store = new(root, new SaveProfileKey(50, 60), _ => { });
        EventIdentity identity = new("Data/Events/Town", "backup-cap");
        EventPhoto photo = store.Add(identity, png, png);
        string archive = Path.Combine(store.EventDirectory(identity), "archive");
        Directory.CreateDirectory(archive);
        string adopted = Path.Combine(archive, "index-adopted-20260101000000000000-fixture.json");
        File.WriteAllText(adopted, "{}");
        for (int i = 0; i < EventPhotoStore.MaxIndexBackups + 5; i++) store.SetCover(identity, i % 2 == 0 ? null : photo.Id);
        Check(Directory.EnumerateFiles(archive, "index-*.json").Count(path => path != adopted) == EventPhotoStore.MaxIndexBackups && File.Exists(adopted),
            "catalog backups are capped while a retired adopted catalog is kept");
        store.Archive(identity, photo.Id);
        Check(Directory.EnumerateFiles(archive, photo.Id + ".png", SearchOption.AllDirectories).Any(), "removed photos are never trimmed");
    }

    private static void Check(bool condition,string message) { if(!condition) throw new Exception("Photos: " + message); }
    private static void Throws(Action action,string message)
    {
        try { action(); } catch(Exception error) when(error is ArgumentException or IOException or InvalidDataException or InvalidOperationException) { return; }
        throw new Exception("Photos: expected failure: " + message);
    }
}
