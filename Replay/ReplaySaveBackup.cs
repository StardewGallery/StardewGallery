using System.Security.Cryptography;

namespace StardewGallery;

/// <summary>A backup is evidence for reloading the last save. Recovery never writes into the save directory.</summary>
internal sealed class ReplaySaveBackup
{
    private readonly string saveDirectory;
    private readonly string saveName;
    private readonly SaveProfileKey profile;
    private readonly Dictionary<string, byte[]> hashes = new(StringComparer.Ordinal);
    internal string DirectoryPath { get; }

    private ReplaySaveBackup(string source, string destination, string name, SaveProfileKey profile)
    {
        saveDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        DirectoryPath = Path.GetFullPath(destination);
        saveName = name;
        this.profile = profile;
    }

    internal static ReplaySaveBackup Create(string source, string destination, string name, SaveProfileKey profile)
    {
        var copy = new ReplaySaveBackup(source, destination, name, profile);
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(copy.saveDirectory) != name
            || Directory.Exists(destination))
            throw new InvalidDataException("Invalid save or backup directory.");

        Directory.CreateDirectory(destination);
        using var sha = SHA256.Create();
        foreach (string relative in Files(copy.saveDirectory))
        {
            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(source, relative), target, overwrite: false);
            using Stream stream = File.OpenRead(target);
            if ((relative == name || relative == "SaveGameInfo") && stream.Length == 0)
                throw new InvalidDataException("The save is empty.");
            copy.hashes.Add(relative, sha.ComputeHash(stream));
        }
        if (!copy.hashes.ContainsKey(name) || !copy.hashes.ContainsKey("SaveGameInfo"))
            throw new InvalidDataException("The save is incomplete.");
        return copy;
    }

    internal bool TryVerify(string? currentDirectory, string? name, SaveProfileKey currentProfile, out string? error)
        => VerifyAndRun(currentDirectory, name, currentProfile, null, out error);

    internal bool TryReload(string? currentDirectory, string? name, SaveProfileKey currentProfile,
        Action<string> reload, out string? error)
        => VerifyAndRun(currentDirectory, name, currentProfile, reload, out error);

    private bool VerifyAndRun(string? currentDirectory, string? name, SaveProfileKey currentProfile,
        Action<string>? reload, out string? error)
    {
        try
        {
            if (currentDirectory is null || name != saveName || profile != currentProfile
                || Path.TrimEndingDirectorySeparator(Path.GetFullPath(currentDirectory)) != saveDirectory)
                throw new InvalidDataException("The active save has changed.");
            Verify(DirectoryPath);
            Verify(saveDirectory);
            reload?.Invoke(saveName);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.ToString();
            return false;
        }
    }

    private void Verify(string directory)
    {
        int count = 0;
        using var sha = SHA256.Create();
        foreach (string relative in Files(directory))
        {
            using Stream stream = File.OpenRead(Path.Combine(directory, relative));
            if (!hashes.TryGetValue(relative, out byte[]? expected) || !sha.ComputeHash(stream).SequenceEqual(expected))
                throw new InvalidDataException($"Unexpected or changed save file: {relative}");
            count++;
        }
        if (count != hashes.Count)
            throw new InvalidDataException("Missing save files.");
    }

    private static IEnumerable<string> Files(string root)
    {
        // Never follow a nested link out of the save folder or silently skip an inaccessible file.
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out string? directory))
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(directory))
            {
                FileAttributes attributes = File.GetAttributes(path);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException($"Cannot verify a linked entry: {Path.GetFileName(path)}");
                if (attributes.HasFlag(FileAttributes.Directory))
                    pending.Push(path);
                else
                    yield return Path.GetRelativePath(root, path);
            }
        }
    }
}
