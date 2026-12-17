using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.Loader;
using System.Text.Json;

/// <summary>Loads a built mod through the installed SMAPI compatibility checker without running its entry point.</summary>
internal static class AssemblyLoadChecks
{
    internal static void Run(Assembly smapi, string gameDirectory, string assemblyPath)
    {
        string game = Path.GetFullPath(gameDirectory);
        string internalFiles = Path.Combine(game, "smapi-internal");
        // The checks project copies referenced SMAPI DLLs beside its executable. Its internal
        // Constants.GamePath therefore points there; supply the actual installation paths below.
        string jsonPath = Path.Combine(internalFiles, "Newtonsoft.Json.dll");
        Assembly jsonAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(jsonPath);
        Console.WriteLine($"JSON dependency: {jsonAssembly.Location}; {jsonAssembly.GetName().Version}");
        string dll = Path.GetFullPath(assemblyPath);
        if (!File.Exists(dll)) throw new FileNotFoundException("Mod assembly to validate was not found.", dll);
        Type loaderType = smapi.GetType("StardewModdingAPI.Framework.ModLoading.AssemblyLoader", true)!;
        ConstructorInfo ctor = loaderType.GetConstructors().Single();
        Type platformType = ctor.GetParameters()[0].ParameterType;
        object monitor = typeof(DispatchProxy).GetMethod("Create")!.MakeGenericMethod(smapi.GetType("StardewModdingAPI.IMonitor", true)!, typeof(AssemblyLoadProbeProxy)).Invoke(null, null)!;
        object metadata = typeof(DispatchProxy).GetMethod("Create")!.MakeGenericMethod(smapi.GetType("StardewModdingAPI.Framework.IModMetadata", true)!, typeof(AssemblyLoadProbeProxy)).Invoke(null, null)!;
        var metadataProxy = (AssemblyLoadProbeProxy)metadata;
        metadataProxy.Values["get_DisplayName"] = "Isolated Gallery compatibility check";
        metadataProxy.Values["get_DirectoryPath"] = Path.GetDirectoryName(dll);

        Console.WriteLine($"SMAPI {smapi.GetName().Version}; CLR {Environment.Version}; target SHA256 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dll)))}");
        Console.WriteLine("Real installed AssemblyLoader; rewriteMods=true; paranoidMode=false; assumeCompatible=false; Mod.Entry is never invoked.");
        using IDisposable loader = (IDisposable)ctor.Invoke(new[] { Enum.Parse(platformType, "Windows"), monitor, false, true, true });
        object resolver = loaderType.GetField("AssemblyDefinitionResolver", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loader)!;
        MethodInfo addSearchDirectory = resolver.GetType().GetMethod("TryAddSearchDirectory")!;
        addSearchDirectory.Invoke(resolver, new object[] { game });
        addSearchDirectory.Invoke(resolver, new object[] { internalFiles });
        Assembly? loaded = null;
        try
        {
            loaded = (Assembly)loaderType.GetMethod("Load")!.Invoke(loader, new object[] { metadata, new FileInfo(dll), false })!;
        }
        catch (TargetInvocationException error) { throw new InvalidOperationException("SMAPI rejected the mod assembly.", error.GetBaseException()); }
        Console.WriteLine($"PASS: mod DLL accepted by actual SMAPI loader ({loaded!.FullName}); warnings={metadataProxy.WarningValue}.");
        Type originSources = loaded.GetType("StardewGallery.EventDefinitionSources", true)!;
        MethodInfo normalize = originSources.GetMethod("NormalizeJson", BindingFlags.NonPublic | BindingFlags.Static)!;
        string Normalize(string source) => (string)normalize.Invoke(null, new object[] { source })!;
        string permissive = "// leading comment\n{ 123: 'first\nsecond', // event script\n 'when': '2026-09-21T11:00:00Z', }";
        using (JsonDocument parsed = JsonDocument.Parse(Normalize(permissive)))
        {
            if (parsed.RootElement.GetProperty("123").GetString() != "first\nsecond")
                throw new InvalidOperationException("Permissive JSON event script value changed.");
            if (parsed.RootElement.GetProperty("when").GetString() != "2026-09-21T11:00:00Z")
                throw new InvalidOperationException("Date-looking JSON value changed.");
        }
        Console.WriteLine("PASS: rewritten NormalizeJson preserves single quotes, unquoted numeric keys, literal multiline scripts and date-looking strings with leading comments/trailing commas.");
        using (JsonDocument parsed = JsonDocument.Parse(Normalize("/* leading comment */ [ { Changes: [ { Action: 'EditData', Target: 'Data/Events/Town', Entries: { 456: 'pause 100/end' } } ] } ]")))
        {
            if (parsed.RootElement[0].GetProperty("Changes")[0].GetProperty("Entries").GetProperty("456").GetString() != "pause 100/end")
                throw new InvalidOperationException("Array-root Changes definitions changed.");
        }
        Console.WriteLine("PASS: rewritten NormalizeJson accepts array-root Changes definitions and produces strict JSON.");
        using (JsonDocument parsed = JsonDocument.Parse(Normalize("{ Changes: [ { Action: 'EditData', Target: 'Data/Events/Town', Entries: { 7: 'end' } }, , ], Days: [1,,2] }")))
        {
            JsonElement changes = parsed.RootElement.GetProperty("Changes");
            if (changes.GetArrayLength() != 2 || changes[1].ValueKind != JsonValueKind.Null || changes[0].GetProperty("Entries").GetProperty("7").GetString() != "end"
                || parsed.RootElement.GetProperty("Days")[1].ValueKind != JsonValueKind.Null)
                throw new InvalidOperationException("Empty array slots should become null without losing the file.");
        }
        Console.WriteLine("PASS: rewritten NormalizeJson turns empty array slots into null instead of rejecting the file.");

        VerifyDiagnostics(loaded);
    }

    private static void VerifyDiagnostics(Assembly loaded)
    {
        var monitor = DispatchProxy.Create<StardewModdingAPI.IMonitor, FakeProxy>();
        var messages = ((FakeProxy)monitor).Messages;
        MethodInfo write = loaded.GetType("StardewGallery.GalleryDiagnostics", true)!
            .GetMethod("Write", BindingFlags.NonPublic | BindingFlags.Static)!;
        string directory = Path.Combine(Path.GetTempPath(), "StardewGallery-diagnostics-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "catalog-latest.json");
        void Export(string destination, object value, bool announce = true)
        {
            messages.Clear();
            Func<string, string>? success = announce ? file => "published " + file : null;
            write.Invoke(null, new object?[] { destination, value, monitor, success });
        }
        try
        {
            // Match the reported catalog size and exercise the rewritten converter through the real file writer.
            var collect = loaded.GetType("StardewGallery.EventFragmentCollector", true)!
                .GetMethod("Collect", BindingFlags.NonPublic | BindingFlags.Static)!;
            Func<string, IReadOnlyDictionary<string, string>?> load = place => new Dictionary<string, string> { ["shared"] = "speak " + place };
            Func<string, string[]> commands = script => script.Split('|');
            Func<string, string[]> args = command => command.Split(' ');
            Func<string, string?> translate = _ => null;
            object fragments = collect.Invoke(null, new object[] {
                "fork shared|changeLocation Beach|switchEvent shared", "Town", load, commands, args, translate
            })!;
            var events = Enumerable.Range(1, 1463).Select(id => new { EventId = id, Resolved = new { Fragments = fragments } });
            Export(path, new { Catalog = new { Events = events } });
            if (!messages.SequenceEqual(new[] { "published " + path }) || !File.Exists(path))
                throw new InvalidOperationException("Diagnostics did not announce exactly one completed file.");
            using (var catalog = JsonDocument.Parse(File.ReadAllBytes(path)))
            {
                var entries = catalog.RootElement.GetProperty("Catalog").GetProperty("Events");
                if (entries.GetArrayLength() != 1463 || entries.EnumerateArray().Any(entry => entry.GetProperty("Resolved")
                    .GetProperty("Fragments").GetProperty("ResolvedTargets").GetArrayLength() != 2))
                    throw new InvalidOperationException("Catalog diagnostic lost events or same-key branches.");
            }
            Console.WriteLine("PASS: rewritten diagnostics exported 1463 synthetic events with same-key branches in two locations.");
            Export(path, new { Count = 2 }, announce: false);
            byte[] previous = File.ReadAllBytes(path);
            using var parsed = JsonDocument.Parse(previous);
            if (messages.Count != 0 || parsed.RootElement.GetProperty("Count").GetInt32() != 2)
                throw new InvalidOperationException("Silent diagnostic replacement failed.");

            // Fail once during serialization and once at the final rename, after the stream has been closed.
            string blocked = Directory.CreateDirectory(Path.Combine(directory, "blocked.json")).FullName;
            foreach (string target in new[] { path, blocked })
            {
                Export(target, target == path ? new { Unsupported = typeof(string) } : new { Count = 3 });
                if (messages.Count != 1 || !messages[0].Contains("写入调试 JSON 失败")
                    || !File.ReadAllBytes(path).SequenceEqual(previous) || Directory.EnumerateFiles(directory, "*.tmp").Any())
                    throw new InvalidOperationException("Failed diagnostics published success, corrupted the last report or left a temporary file.");
            }
            Console.WriteLine("PASS: diagnostic publication, silent replacement and rollback on serialization or rename failure.");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
public class AssemblyLoadProbeProxy : DispatchProxy
{
    public Dictionary<string, object?> Values { get; } = new();
    public List<string> Messages { get; } = new();
    public long WarningValue { get; private set; }
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "SetWarning") { WarningValue |= Convert.ToInt64(args![0]); return this; }
        if (method.Name == "RemoveWarning") { WarningValue &= ~Convert.ToInt64(args![0]); return this; }
        if (method.Name == "get_Warnings") return Enum.ToObject(method.ReturnType, WarningValue);
        if (Values.TryGetValue(method.Name, out object? value)) return value;
        if (method.Name is "LogAsMod" or "Log" or "LogOnce")
        {
            string message = args?[0]?.ToString() ?? "";
            Messages.Add(message);
            Console.WriteLine(message);
            return null;
        }
        return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
    }
}
