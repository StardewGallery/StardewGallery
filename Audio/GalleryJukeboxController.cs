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
    private string? previewCueId;
    private string? previewCueName;
    private bool hadPreviewCueId;
    private bool hadPreviewCueName;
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
            previewCueId = cue;
            string? actualName = null;
            try { actualName = next.Name; } catch { }
            previewCueName = string.IsNullOrWhiteSpace(actualName) || string.Equals(actualName, cue, StringComparison.Ordinal)
                ? null : actualName;
            hadPreviewCueId = farmer?.songsHeard.Contains(cue) == true;
            hadPreviewCueName = previewCueName is not null && farmer?.songsHeard.Contains(previewCueName) == true;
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
        if (farmer is not null)
        {
            if (previewCueId is not null && !hadPreviewCueId)
                farmer.songsHeard.Remove(previewCueId);
            if (previewCueName is not null && !hadPreviewCueName)
                farmer.songsHeard.Remove(previewCueName);
        }
        suspendedSong = null;
        previewCueId = null;
        previewCueName = null;
        hadPreviewCueId = false;
        hadPreviewCueName = false;
        farmer = null;
    }
}
