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
    private int delay = IdleDelayTicks;
    private bool fade = true;
    private object? scene;

    internal bool HasScene => scene is not null;
    internal bool IsCurrent(object? playing) => playing != null && ReferenceEquals(playing, scene);

    internal int IdleTicks => idleTicks;

    internal float Opacity
    {
        get
        {
            if (idleTicks <= delay)
                return 1f;
            if (idleTicks >= delay + FadeDurationTicks)
                return 0f;
            return 1f - (idleTicks - delay) / (float)FadeDurationTicks;
        }
    }

    internal bool IsVisible => Opacity > 0f;

    internal void Reset()
    {
        scene = null;
        delay = IdleDelayTicks;
        fade = true;
        idleTicks = 0;
        mouseInitialized = hoverOnly = false;
    }

    internal void NotifyActivity()
    {
        if (!hoverOnly) idleTicks = 0;
    }

    internal void UpdateScene(object playing, bool hideOnStart, int mouseX, int mouseY, bool overControls)
        => Update(playing, hideOnStart, mouseX, mouseY, overControls,
            IsCurrent(playing) ? delay : IdleDelayTicks, !IsCurrent(playing) || fade);

    internal void UpdateCinema(object playing, bool hideOnStart, int mouseX, int mouseY, bool overControls, bool fadeHud)
        => Update(playing, hideOnStart, mouseX, mouseY, overControls, 120, fadeHud);

    private void Update(object playing, bool hideOnStart, int mouseX, int mouseY, bool overControls, int idleDelay, bool fadeHud)
    {
        if (!IsCurrent(playing) || hoverOnly != hideOnStart || delay != idleDelay || fade != fadeHud)
        {
            delay = idleDelay;
            fade = fadeHud;
            scene = playing;
            hoverOnly = hideOnStart;
            mouseInitialized = false;
            idleTicks = hoverOnly ? delay + FadeDurationTicks : 0;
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

        if (fade && idleTicks < delay + FadeDurationTicks)
            idleTicks++;
    }
}
