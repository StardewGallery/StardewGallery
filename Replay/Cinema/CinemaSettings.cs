using System.Globalization;

namespace StardewGallery;

/// <summary>Player preferences, independent of the director's interactive/automatic playback setting.</summary>
internal class CinemaSettings
{
    public bool DirectorCinemaEnabled { get; set; } = true;
    public bool SingleReplayCinemaEnabled { get; set; }
    public bool CinemaDialogueEnabled { get; set; } = true;
    public bool CinemaBars { get; set; } = true;
    public bool CinemaFadeHud { get; set; } = true;
    public string CinemaAspectRatio { get; set; } = "2.39";
    public float CinemaCustomRatio { get; set; } = 2.39f;
    public int CinemaBarHeightPercent { get; set; } = 9;
    public bool CinemaBilingual { get; set; } = true;
    public string CinemaAnimation { get; set; } = "Fade";
    public int CinemaFadeInMs { get; set; } = 120;
    public int CinemaFadeOutMs { get; set; } = 80;
    public int CinemaReadingSpeed { get; set; } = 100;
    public int CinemaBilingualExtra { get; set; } = 15;
    public bool CinemaKeepPortrait { get; set; } = true;
    public bool CinemaCameraBuffer { get; set; } = true;
    public int CinemaCameraBufferMs { get; set; } = 350;
    public string CinemaSubtitlePosition { get; set; } = "Auto";
    public bool CinemaAutoSize { get; set; } = true;
    public int CinemaSubtitleScale { get; set; } = 100;
    public string CinemaSingleSpeaker { get; set; } = "Custom";
    public string CinemaMultipleSpeakers { get; set; } = "Portrait";
    public string CinemaSingleCustom { get; set; } = "None";
    public string CinemaMultipleCustom { get; set; } = "Portrait";
    public string CinemaPortraitSize { get; set; } = "Compact";
    public float CinemaBackdropOpacity { get; set; } = .82f;
    public bool CinemaOutlineText { get; set; } = true;
    public int CinemaOutlineWidth { get; set; } = 1;
    public string CinemaTheme { get; set; } = "Gold";
    public Dictionary<string, string> CinemaColors { get; set; } = new();

    internal static readonly string[] Ratios = ["Window", "16:9", "1.85", "2.00", "2.20", "2.35", "2.39", "Custom", "Percent"];
    internal static readonly string[] Positions = ["Auto", "Picture", "Letterbox"];
    internal static readonly string[] Modes = ["Portrait", "Name", "Custom"];
    internal static readonly string[] Markers = ["None", "Portrait", "Name", "Both"];
    internal static readonly string[] Sizes = ["Compact", "Standard"];
    internal static readonly string[] Themes = ["Gold", "Moon", "Forest", "Contrast"];
    internal static readonly string[] Animations = ["Fade", "Instant", "Word", "Typewriter"];

    internal bool Enabled(bool director) => director ? DirectorCinemaEnabled : SingleReplayCinemaEnabled;

    internal static string Valid(string? value, string[] choices, string fallback) =>
        choices.FirstOrDefault(item => item.Equals(value?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? fallback;

    internal void NormalizeCinema()
    {
        CinemaAspectRatio = Valid(CinemaAspectRatio, Ratios, "2.39");
        CinemaCustomRatio = float.IsFinite(CinemaCustomRatio) ? Math.Clamp(CinemaCustomRatio, 1.33f, 3f) : 2.39f;
        CinemaBarHeightPercent = Math.Clamp(CinemaBarHeightPercent, 0, 20);
        CinemaSubtitlePosition = Valid(CinemaSubtitlePosition, Positions, "Auto");
        CinemaSubtitleScale = Math.Clamp(CinemaSubtitleScale, 80, 140);
        CinemaSingleSpeaker = Valid(CinemaSingleSpeaker, Modes, "Custom");
        CinemaMultipleSpeakers = Valid(CinemaMultipleSpeakers, Modes, "Portrait");
        CinemaSingleCustom = Valid(CinemaSingleCustom, Markers, "None");
        CinemaMultipleCustom = Valid(CinemaMultipleCustom, Markers, "Portrait");
        CinemaPortraitSize = Valid(CinemaPortraitSize, Sizes, "Compact");
        CinemaBackdropOpacity = float.IsFinite(CinemaBackdropOpacity) ? Math.Clamp(CinemaBackdropOpacity, .4f, .95f) : .82f;
        CinemaOutlineWidth = Math.Clamp(CinemaOutlineWidth, 1, 3);
        CinemaTheme = Valid(CinemaTheme, Themes, "Gold");
        CinemaAnimation = Valid(CinemaAnimation, Animations, "Fade");
        CinemaFadeInMs = Math.Clamp(CinemaFadeInMs, 0, 500);
        CinemaFadeOutMs = Math.Clamp(CinemaFadeOutMs, 0, 300);
        CinemaReadingSpeed = Math.Clamp(CinemaReadingSpeed, 50, 200);
        CinemaBilingualExtra = Math.Clamp(CinemaBilingualExtra, 0, 50);
        CinemaCameraBufferMs = Math.Clamp(CinemaCameraBufferMs, 0, 1000);
        CinemaColors ??= new();
    }

    internal (bool Portrait, bool Name) Speaker(bool multiple)
    {
        string setting = multiple ? CinemaMultipleSpeakers : CinemaSingleSpeaker;
        if (setting == "Custom") setting = multiple ? CinemaMultipleCustom : CinemaSingleCustom;
        return (setting is "Portrait" or "Both", setting is "Name" or "Both");
    }

    internal int BarHeight(int width, int height)
    {
        if (!CinemaBars || width <= 0 || height <= 0 || CinemaAspectRatio == "Window") return 0;
        if (CinemaAspectRatio == "Percent") return (int)Math.Round(height * (double)CinemaBarHeightPercent / 100);
        double ratio = CinemaAspectRatio switch
        {
            "16:9" => 16d / 9,
            "Custom" => CinemaCustomRatio,
            _ => double.TryParse(CinemaAspectRatio, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double r) ? r : 2.39
        };
        return Math.Max(0, (int)Math.Round((height - width / ratio) / 2));
    }

    internal (int Scale, bool InBar) Placement(int bar, Func<int, int> height)
    {
        int scale = CinemaAutoSize ? 100 : CinemaSubtitleScale;
        if (CinemaSubtitlePosition == "Picture" || bar <= 0) return (scale, false);
        if (CinemaAutoSize && (height(80) <= bar || CinemaSubtitlePosition == "Letterbox"))
            while (scale > 80 && height(scale) > bar) scale -= 5;
        return (scale, CinemaSubtitlePosition == "Letterbox" || height(scale) <= bar);
    }

    internal CinemaSettings Copy()
    {
        var clone = (CinemaSettings)MemberwiseClone();
        clone.CinemaColors = new(CinemaColors);
        return clone;
    }
}

internal static class CinemaColors
{
    internal static readonly string[] Fields = ["Text", "Translation", "Name", "Outline", "Backdrop", "PortraitBorder",
        "Choice", "Selected", "ChoiceText", "Focus", "Prompt", "Card", "Title", "Act", "Line", "Tip", "Control", "Hover"];

    internal static bool TryParse(string? value, out uint rgb)
    {
        rgb = 0;
        return value?.Length == 7 && value[0] == '#'
            && uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
    }

    internal static Dictionary<string, uint> Resolve(CinemaSettings settings, Action<string>? invalid = null)
    {
        uint[] palette = settings.CinemaTheme switch
        {
            "Moon" => [0xF2F6FF, 0xC3D2E7, 0xA8D8FF, 0x152033, 0x20304C, 0x0C1220],
            "Forest" => [0xF1F7F0, 0xBDD3C9, 0x9CE1C0, 0x14251F, 0x20382E, 0x091511],
            "Contrast" => [0xFFFFFF, 0xF4F4F4, 0xFFE65A, 0x000000, 0x171717, 0x000000],
            _ => [0xF7F4EE, 0xC8CCD2, 0xE8C574, 0x1C2228, 0x282622, 0x0D0C0B]
        };
        uint text = palette[0], sub = palette[1], gold = palette[2];
        uint[] colors = [text, sub, gold, 0x090909, 0, gold, palette[3], palette[4], text, gold, gold,
            palette[5], text, gold, gold, sub, sub, gold];
        var result = new Dictionary<string, uint>();
        for (int i = 0; i < Fields.Length; i++)
        {
            string field = Fields[i];
            string? value = settings.CinemaColors.GetValueOrDefault(field)?.Trim();
            if (string.IsNullOrEmpty(value)) result[field] = colors[i];
            else if (TryParse(value, out uint rgb)) result[field] = rgb;
            else { result[field] = colors[i]; invalid?.Invoke(field); }
        }
        return result;
    }
}

/// <summary>GMCM saves even unvisited fields. Only explicitly edited channels belong in the file.</summary>
internal sealed class CinemaPaletteDraft
{
    private Dictionary<string, string>? beforeClear;
    private readonly Dictionary<string, uint> edit = [];
    internal CinemaSettings Values { get; private set; }
    internal CinemaPaletteDraft(CinemaSettings source) => Values = source.Copy();
    internal void Load(CinemaSettings source)
    {
        Values = source.Copy();
        beforeClear = null;
        edit.Clear();
    }

    internal int Count => CinemaColors.Fields.Count(IsCustom);
    internal bool Clearing => beforeClear != null;
    internal bool IsCustom(string key) => CinemaColors.TryParse(Values.CinemaColors.GetValueOrDefault(key)?.Trim(), out _);
    internal uint Effective(string key) => CinemaColors.Resolve(Values)[key];
    internal uint Edited(string key) => edit.TryGetValue(key, out var value) ? value : Effective(key);
    internal void Start(string key) => edit[key] = Effective(key);
    internal void Inherit(string key, bool follow)
    {
        if (follow) Values.CinemaColors.Remove(key);
        else Values.CinemaColors[key] = $"#{Edited(key):X6}";
    }

    internal void Adjust(string key, int shift, int channel)
    {
        uint rgb = Edited(key) & ~(255u << shift) | (uint)Math.Clamp(channel, 0, 255) << shift;
        edit[key] = rgb;
        if (IsCustom(key)) Values.CinemaColors[key] = $"#{rgb:X6}";
    }

    internal void Clear(bool on)
    {
        if (on && beforeClear == null)
        {
            beforeClear = new(Values.CinemaColors);
            Values.CinemaColors.Clear();
            edit.Clear();
        }
        else if (!on && beforeClear != null)
        {
            foreach (var pair in beforeClear) Values.CinemaColors.TryAdd(pair.Key, pair.Value);
            beforeClear = null;
        }
    }
}
