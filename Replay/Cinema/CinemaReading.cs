using System.Globalization;

namespace StardewGallery;

/// <summary>Layout uses the physical output, not the rounded world camera. Preserve custom UI targets.</summary>
internal readonly record struct CinemaViewport(int Width, int Height, int Bar)
{
    internal static CinemaViewport Resolve(CinemaSettings settings, int w, int h, int outputW, int outputH, float uiScale,
        int targetW = 0, int targetH = 0)
    {
        if (outputW <= 0 || outputH <= 0 || !float.IsFinite(uiScale) || uiScale <= 0)
            return new(w, h, settings.BarHeight(w, h));
        int expectedW = (int)Math.Ceiling(outputW / (double)uiScale);
        int expectedH = (int)Math.Ceiling(outputH / (double)uiScale);
        if (Math.Abs(w - expectedW) <= 2 && Math.Abs(h - expectedH) <= 2)
            (w, h) = (expectedW, expectedH);
        else if (targetW > 0 && targetH > 0 && Math.Abs(w - targetW) <= 2 && Math.Abs(h - targetH) <= 2)
            (w, h) = (targetW, targetH);
        return new(w, h, (int)Math.Round(settings.BarHeight(outputW, outputH) * (double)h / outputH));
    }
}

/// <summary>One reading interval per displayed segment. No dependency on native typewriter speed.</summary>
internal static class CinemaReading
{
    internal static int Ticks(CinemaSegment cue, string language, string? pair, CinemaSettings settings,
        int speed, bool cameraChange = false)
    {
        string main = language, other = "";
        if (pair is { Length: 5 } && pair[2] == '-' && cue.Other != null)
        {
            main = pair[3..].Equals(language, StringComparison.OrdinalIgnoreCase) ? pair[3..] : pair[..2];
            other = main == pair[..2] ? pair[3..] : pair[..2];
        }
        double seconds = Seconds(cue.Main, main);
        if (cue.Other is { Length: > 0 } second)
            seconds = Math.Min(7, Math.Max(seconds, Seconds(second, other)) * (1 + settings.CinemaBilingualExtra / 100d));
        int ticks = Math.Max(27, (int)Math.Round(seconds * 6000 / settings.CinemaReadingSpeed / Math.Max(1, speed)));
        if (cameraChange && settings.CinemaCameraBuffer)
            ticks += (int)Math.Round(settings.CinemaCameraBufferMs * .06);
        return ticks;
    }

    private static double Seconds(string text, string language)
    {
        int latin = 0, words = 0, glyphs = 0, han = 0, kana = 0, hangul = 0, pauses = 0;
        bool word = false;
        var chars = StringInfo.GetTextElementEnumerator(text);
        while (chars.MoveNext())
        {
            char c = text[chars.ElementIndex];
            if ("，、,；;：:…".Contains(c)) pauses++;
            if (c is >= '\u3400' and <= '\u9fff') han++;
            else if (c is >= '\u3040' and <= '\u30ff') kana++;
            else if (c is >= '\uac00' and <= '\ud7af' or >= '\u1100' and <= '\u11ff') hangul++;
            else if (char.IsLetterOrDigit(c))
            {
                if (!word) words++;
                latin++;
                word = true;
                continue;
            }
            else if (!char.IsWhiteSpace(c) && !char.IsPunctuation(c)) glyphs++;
            if (c is not ('\'' or '’')) word = false;
        }
        // An untranslated English line in a Chinese game is still read in words.
        double duration = (han + kana) / (language == "ja" || kana > 0 ? 6d : 7d) + hangul / 7d + glyphs / 7d;
        if (language is "en" or "zh" or "ja" or "ko") duration += words / 3.5;
        else if (language is "de" or "fr" or "es" or "it" or "pt" or "tr" or "ru" or "hu") duration += words / 3d;
        else duration += latin / 10d;
        return Math.Clamp(.8 + duration + Math.Min(.75, pauses * .15), 1.5, 6);
    }
}

/// <summary>Precompute reveal stops once. Each track uses the same normalized clock.</summary>
internal sealed class CinemaReveal
{
    private readonly int[] main, other;
    private readonly bool fade;
    internal readonly int Duration;
    internal readonly int FadeOut;
    internal readonly bool HoldMain, HoldOther;

    internal CinemaReveal(CinemaSettings settings, CinemaSegment cue, CinemaSegment? previous, int speed)
    {
        HoldMain = previous is { } p && p.Main == cue.Main && p.Offset == cue.Offset;
        HoldOther = previous is { } q && q.Other == cue.Other && q.OtherOffset == cue.OtherOffset;
        fade = settings.CinemaAnimation == "Fade" && speed < 4;
        if (settings.CinemaAnimation is "Typewriter" or "Word")
        {
            bool byWord = settings.CinemaAnimation == "Word";
            main = Stops(cue.Main, byWord);
            other = Stops(cue.Other ?? "", byWord);
            Duration = Math.Max(main.Length, other.Length) * (byWord ? 110 : 30);
        }
        else
        {
            main = other = [];
            Duration = fade ? settings.CinemaFadeInMs : 0;
            FadeOut = fade ? settings.CinemaFadeOutMs : 0;
        }
    }

    private static int[] Stops(string line, bool word)
    {
        var starts = StringInfo.ParseCombiningCharacters(line);
        List<int> stops = [];
        int chunk = 0;
        for (int i = 0; i < starts.Length; i++)
        {
            int end = i + 1 == starts.Length ? line.Length : starts[i + 1];
            if (word && end < line.Length)
            {
                char c = line[starts[i]], next = line[end];
                bool east = c is >= '\u3040' and <= '\u9fff' or >= '\uac00' and <= '\ud7af';
                if (char.IsWhiteSpace(next) || char.IsPunctuation(next)) continue;
                if (east && ++chunk < 3) continue;
                if (!east && !char.IsWhiteSpace(c) && (!char.IsPunctuation(c) || c is '\'' or '’')) continue;
            }
            stops.Add(end);
            chunk = 0;
        }
        return stops.ToArray();
    }

    internal float Alpha(double ms) => !fade || Duration == 0 ? 1 : Ease(ms / Duration);
    internal static float Ease(double fraction)
    {
        float t = (float)Math.Clamp(fraction, 0, 1);
        return t * t * (3 - 2 * t);
    }

    internal CinemaSegment Visible(CinemaSegment cue, double ms)
    {
        if (ms >= Duration || main.Length == 0 && other.Length == 0) return cue;
        return cue with
        {
            Main = HoldMain ? cue.Main : Prefix(cue.Main, main, ms),
            Other = HoldOther || cue.Other == null ? cue.Other : Prefix(cue.Other, other, ms)
        };
    }

    private string Prefix(string text, int[] ends, double ms) =>
        ends.Length == 0 ? text : text[..ends[Math.Clamp((int)(ms * ends.Length / Duration), 0, ends.Length - 1)]];
}
