using StardewGallery;

internal static class ScenicPinChecks
{
    internal static void Run()
    {
        var fs = new InMemoryStorageFileSystem();
        const string folder = "pins";
        string path = Path.Combine(folder, "scenic-pins.json");
        string archive = Path.Combine(folder, "archive");
        ScenicPinStore Open() => new(folder, _ => { }, fs);
        var pins = Open();
        Check(pins.Set(" Sam ", "builtin:A") && Open().Get("SAM") == "builtin:A", "reopen");
        Check(pins.Set("sam", "builtin:B") && Open().Get("Sam") == "builtin:B", "case-insensitive replacement");
        Check(pins.Set("Sam", null) && Open().Get("sam") == null, "unpin");
        for (int i = 0; i < 9; i++) Check(pins.Set("Sam", "local:" + i), "write");
        Check(fs.EnumerateFiles(archive, "*.json").Count() == 5, "retention");
        fs.OverwriteRaw(path, "bad"u8.ToArray());
        Check(Open().Get("Sam") == "local:7", "recover latest");
        fs.OverwriteRaw(path, new byte[4 * 1024 * 1024 + 1]);
        var recovered = Open();
        Check(recovered.Get("Sam") == "local:7" && !recovered.IsReadOnly, "recover oversized main file from backup");
        fs.OverwriteRaw(path, """{"Version":2}"""u8.ToArray());
        Check(Open().IsReadOnly && !Open().Set("Sam", null) && fs.ReadAllText(path) == """{"Version":2}""", "future schema");
        foreach (string backup in fs.EnumerateFiles(archive, "*.json")) fs.DeleteFile(backup);
        fs.OverwriteRaw(path, "bad"u8.ToArray());
        Check(Open().IsReadOnly && !Open().Set("Sam", "x") && fs.ReadAllText(path) == "bad", "preserve damage");
        Console.WriteLine("Scenic pin persistence checks passed.");
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }
}
