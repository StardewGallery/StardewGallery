using StardewValley;

namespace StardewGallery;

internal sealed class StoryChronicleObserver(string root, Action<string> warn, IStorageFileSystem fs)
{
    private sealed class PendingRecord(int year, string season, int dayOfMonth)
    {
        internal int Year { get; } = year;
        internal string Season { get; } = season;
        internal int DayOfMonth { get; } = dayOfMonth;
        internal int Failures;
        internal int CooldownTicks;
    }

    private SaveProfileKey? profile;
    private readonly HashSet<string> knownSeen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PendingRecord> pending = new(StringComparer.Ordinal);
    private bool wasReplayActive;
    internal StoryChronicleStore? Store { get; private set; }

    internal void OnSaveLoaded(Farmer player)
    {
        profile = new(Game1.uniqueIDForThisGame, player.UniqueMultiplayerID);
        Store = new StoryChronicleStore(root, profile.Value, warn, fs);
        pending.Clear();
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
        int year = Math.Max(1, Game1.year);
        string season = Game1.currentSeason ?? "spring";
        int day = Math.Max(1, Game1.dayOfMonth);
        foreach (string id in player.eventsSeen)
        {
            if (knownSeen.Contains(id) || pending.ContainsKey(id))
                continue;
            pending[id] = new PendingRecord(year, season, day);
        }
        if (pending.Count == 0)
            return;
        foreach (string id in pending.Keys.ToArray())
        {
            if (!player.eventsSeen.Contains(id))
            {
                pending.Remove(id);
                continue;
            }
            PendingRecord record = pending[id];
            if (record.CooldownTicks > 0)
            {
                record.CooldownTicks--;
                continue;
            }
            switch (Store!.TryRecordIfAbsent(id, record.Year, record.Season, record.DayOfMonth))
            {
                case StoryChronicleRecordStatus.Recorded:
                case StoryChronicleRecordStatus.AlreadyRecorded:
                case StoryChronicleRecordStatus.InvalidInput:
                case StoryChronicleRecordStatus.ReadOnly:
                    knownSeen.Add(id);
                    pending.Remove(id);
                    break;
                case StoryChronicleRecordStatus.Failed:
                    record.Failures++;
                    // Retry immediately on the next tick after a single transient lock, then back off.
                    record.CooldownTicks = record.Failures == 1 ? 0 : record.Failures == 2 ? 60 : 300;
                    break;
            }
        }
    }
}
