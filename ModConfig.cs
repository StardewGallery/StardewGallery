using StardewModdingAPI;
using StardewModdingAPI.Utilities;

namespace StardewGallery;

internal sealed class ModConfig : CinemaSettings
{
    private string scenicRotationMode = "SmartAffinity";
    public string ScenicRotationMode
    {
        get => scenicRotationMode;
        set => scenicRotationMode = ScenicWindowRules.NormalizeMode(value);
    }

    public bool AutoCaptureMemories { get; set; } = true;

    public bool ShowMorningEncounterHint { get; set; } = true;

    public bool ShowSocialPageClueBadges { get; set; } = true;

    public bool AutoAdvanceDialogue { get; set; }

    public bool ShowChoiceFriendshipHints { get; set; }

    public bool ShowRollbackWarning { get; set; } = true;

    public bool DebugDiagnostics { get; set; }

    public bool EnableOrdinaryEventReplay { get; set; }

    public bool ShowControllerEvents { get; set; }

    private KeybindList galleryKeys = new(SButton.G);
    public KeybindList GalleryKeys
    {
        get => galleryKeys;
        set => galleryKeys = value ?? new(SButton.G);
    }

    private KeybindList replaySpeedKeys = new(SButton.RightShoulder);
    public KeybindList ReplaySpeedKeys
    {
        get => replaySpeedKeys;
        set => replaySpeedKeys = value ?? new(SButton.RightShoulder);
    }

    private KeybindList screenshotKeys = KeybindList.Parse("F8, LeftShoulder");
    public KeybindList ScreenshotKeys
    {
        get => screenshotKeys;
        set => screenshotKeys = value ?? KeybindList.Parse("F8, LeftShoulder");
    }

    private KeybindList pauseSceneKeys = KeybindList.Parse("H, RightStick");
    public KeybindList PauseSceneKeys
    {
        get => pauseSceneKeys;
        set => pauseSceneKeys = value ?? KeybindList.Parse("H, RightStick");
    }

    public bool HideReplayControlsOnStart { get; set; }

    private string replayPortraitMode = ReplayPortraitRules.Modded;
    public string ReplayPortraitMode
    {
        get => replayPortraitMode;
        set => replayPortraitMode = ReplayPortraitRules.NormalizeMode(value);
    }
}
