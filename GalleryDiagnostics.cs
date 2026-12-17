using System.Text.Json;
using StardewModdingAPI;

namespace StardewGallery;

internal static class GalleryDiagnostics
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    internal static string DirectoryPath => Path.Combine(Constants.DataPath, "StardewGallery", "diagnostics");

    internal static void Write(string fileName, object value, IMonitor monitor, Func<string, string>? successMessage = null)
    {
        string path;
        try
        {
            path = Path.Combine(DirectoryPath, fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Stream large catalogs without truncating the last complete report on serialization or I/O failure.
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                    JsonSerializer.Serialize(stream, value, Options);
                File.Move(temporary, path, overwrite: true);
            }
            catch
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                throw;
            }
        }
        catch (Exception error)
        {
            monitor.Log($"写入调试 JSON 失败（{fileName}）：{error.Message}", LogLevel.Warn);
            return;
        }
        if (successMessage is not null)
            monitor.Log(successMessage(path), LogLevel.Info);
    }
}
