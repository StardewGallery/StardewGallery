namespace StardewGallery;

/// <summary>Shared visibility of both control bars. Each new event starts a fresh scene.</summary>
internal sealed class TheaterHudState
{
    internal const int IdleDelayTicks = 180;
    internal const int FadeDurationTicks = 30;

    private int idleTicks;
    private int lastMouseX;
    private int lastMouseY;
    private bool mouseInitialized;
    private bool hoverOnly;
    private object? scene;

    internal bool HasScene => scene is not null;
    internal bool IsCurrent(object? playing) => playing != null && ReferenceEquals(playing, scene);

    internal int IdleTicks => idleTicks;

    internal float Opacity
    {
        get
        {
            if (idleTicks <= IdleDelayTicks)
                return 1f;
            if (idleTicks >= IdleDelayTicks + FadeDurationTicks)
                return 0f;
            return 1f - (idleTicks - IdleDelayTicks) / (float)FadeDurationTicks;
        }
    }

    internal bool IsVisible => Opacity > 0f;

    internal void Reset()
    {
        scene = null;
        idleTicks = 0;
        mouseInitialized = hoverOnly = false;
    }

    internal void NotifyActivity()
    {
        if (!hoverOnly) idleTicks = 0;
    }

    internal void UpdateScene(object playing, bool hideOnStart, int mouseX, int mouseY, bool overControls)
    {
        if (!IsCurrent(playing) || hoverOnly != hideOnStart)
        {
            scene = playing;
            hoverOnly = hideOnStart;
            mouseInitialized = false;
            idleTicks = hoverOnly ? IdleDelayTicks + FadeDurationTicks : 0;
        }
        Tick(mouseX, mouseY, overControls);
    }

    internal void Tick(int mouseX, int mouseY, bool overControls = false)
    {
        bool moved = mouseInitialized && (mouseX != lastMouseX || mouseY != lastMouseY);
        lastMouseX = mouseX;
        lastMouseY = mouseY;
        if (!mouseInitialized)
        {
            // The pointer may still be on Next or Repeat from the preceding act.
            mouseInitialized = true;
            return;
        }

        if (hoverOnly ? overControls && (moved || IsVisible) : moved)
        {
            idleTicks = 0;
            return;
        }

        if (idleTicks < IdleDelayTicks + FadeDurationTicks)
            idleTicks++;
    }
}
