using StardewValley;

namespace StardewGallery;

internal sealed class StoryChronicleObserver(string root, Action<string> warn, IStorageFileSystem fs)
{
    private SaveProfileKey? profile;
    private readonly HashSet<string> knownSeen = new(StringComparer.Ordinal);
    private bool wasReplayActive;
    internal StoryChronicleStore? Store { get; private set; }

    internal void OnSaveLoaded(Farmer player)
    {
        profile = new(Game1.uniqueIDForThisGame, player.UniqueMultiplayerID);
        Store = new StoryChronicleStore(root, profile.Value, warn, fs);
        SetBaseline(player);
        wasReplayActive = false;
    }

    private void SetBaseline(Farmer player)
    {
        knownSeen.Clear();
        knownSeen.UnionWith(player.eventsSeen);
    }

    internal void Update(Farmer player, bool replayActive)
    {
        if (profile != new SaveProfileKey(Game1.uniqueIDForThisGame, player.UniqueMultiplayerID))
            OnSaveLoaded(player);
        if (replayActive) { wasReplayActive = true; return; }
        if (wasReplayActive)
        {
            SetBaseline(player);
            wasReplayActive = false;
            return;
        }
        foreach (string id in player.eventsSeen)
            if (knownSeen.Add(id))
                Store!.RecordIfAbsent(id, Math.Max(1, Game1.year), Game1.currentSeason ?? "spring", Math.Max(1, Game1.dayOfMonth));
    }
}
