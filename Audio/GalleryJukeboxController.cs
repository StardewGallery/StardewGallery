using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

internal sealed class GalleryJukeboxController
{
    private ICue? previewCue;
    private ICue? suspendedSong;
    private bool wasPlaying;
    private float savedVolume;
    private Farmer? farmer;
    private HashSet<string>? savedSongs;
    private int screen;
    private EventIdentity identity;

    internal bool Owns(EventIdentity id) => previewCue is not null && screen == Context.ScreenId && identity == id;

    internal bool Toggle(EventIdentity id, string cue)
    {
        bool stopping = Owns(id);
        StopAndRestore();
        if (stopping) return true;
        try
        {
            ICue? next = Game1.soundBank?.GetCue(cue);
            if (next is null) return false;
            screen = Context.ScreenId;
            identity = id;
            savedVolume = Game1.musicPlayerVolume;
            previewCue = next;
            farmer = Game1.player;
            savedSongs = farmer?.songsHeard.ToHashSet(StringComparer.Ordinal);
            suspendedSong = Game1.currentSong;
            wasPlaying = suspendedSong is { IsPlaying: true };
            if (wasPlaying) suspendedSong!.Pause();
            Game1.musicCategory?.SetVolume(Game1.options?.musicVolumeLevel ?? 1f);
            next.Play();
            return true;
        }
        catch
        {
            StopAndRestore();
            return false;
        }
    }

    internal void UpdateTick(EventIdentity? active)
    {
        if (previewCue is null || screen != Context.ScreenId) return;
        try
        {
            if (active != identity || previewCue.IsStopped) StopAndRestore();
            else Game1.musicCategory?.SetVolume(Game1.options?.musicVolumeLevel ?? 1f);
        }
        catch { StopAndRestore(); }
    }

    internal void StopForScreen()
    {
        if (screen == Context.ScreenId) StopAndRestore();
    }

    internal void StopAndRestore()
    {
        if (previewCue is not { } cue) return;
        previewCue = null;
        try { cue.Stop(AudioStopOptions.Immediate); } catch { }
        try { cue.Dispose(); } catch { }
        Game1.musicPlayerVolume = savedVolume;
        try { Game1.musicCategory?.SetVolume(savedVolume); } catch { }
        try { if (wasPlaying && suspendedSong is { IsPaused: true }) suspendedSong.Resume(); } catch { }
        if (farmer is not null && savedSongs is not null)
            foreach (string added in farmer.songsHeard.Where(song => !savedSongs.Contains(song)).ToArray())
                farmer.songsHeard.Remove(added);
        suspendedSong = null;
        savedSongs = null;
        farmer = null;
    }
}
