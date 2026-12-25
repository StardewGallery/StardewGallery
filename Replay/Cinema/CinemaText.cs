using System.Globalization;

namespace StardewGallery;

internal readonly record struct CinemaTracks(string Main, string? Other);
internal readonly record struct CinemaSegment(string Main, string? Other, int Offset, int OtherOffset)
{
    internal int Length => Math.Max(StringInfo.ParseCombiningCharacters(Main).Length,
        Other == null ? 0 : StringInfo.ParseCombiningCharacters(Other).Length);
}

/// <summary>Only split a confirmed, complete bilingual pair on the current native page.</summary>
internal static class CinemaText
{
    private const string Separator = " / ";
    private const string Stops = ".!?。！？…";
    private const string Pauses = ",;:，；、：—";
    private const string Closing = "\"'”’」』》）)]】";
    private static readonly string[] Pairs = ["en-zh", "de-en", "ja-zh", "ko-zh", "en-ja", "es-en",
        "fr-en", "ru-en", "pt-en", "tr-en", "hu-en", "it-en"];

    internal static CinemaTracks Tracks(string text, string? pair, string language, bool bilingual)
    {
        int split = text.IndexOf(Separator, StringComparison.Ordinal);
        if (split <= 0 || !Pairs.Contains(pair, StringComparer.OrdinalIgnoreCase)
            || split != text.LastIndexOf(Separator, StringComparison.Ordinal))
            return new(text, null);
        string a = text[..split].Trim(), b = text[(split + Separator.Length)..].Trim();
        if (a.Length == 0 || b.Length == 0 || !MatchesScript(a, pair![..2]) || !MatchesScript(b, pair[3..]))
            return new(text, null);
        if (pair![3..].Equals(language, StringComparison.OrdinalIgnoreCase)) (a, b) = (b, a);
        return new(a, bilingual ? b : null);
    }

    // A normal fraction, a file name or a slash in a single-language sentence is not a translation.
    private static bool MatchesScript(string text, string language) => language switch
    {
        "zh" => text.Any(c => c is >= '\u3400' and <= '\u9fff'),
        "ja" => text.Any(c => c is >= '\u3040' and <= '\u30ff' or >= '\u3400' and <= '\u9fff'),
        "ko" => text.Any(c => c is >= '\uac00' and <= '\ud7af' or >= '\u1100' and <= '\u11ff'),
        "ru" => text.Any(c => c is >= '\u0400' and <= '\u052f'),
        _ => text.Any(c => char.IsLetter(c) && c < '\u0250')
    };

    // Retain the original UTF-16 offsets so resizing can resume at the same grapheme.
    internal static List<CinemaSegment> Layout(CinemaTracks text, Func<string, bool> fitsMain, Func<string, bool> fitsOther)
    {
        var result = new List<CinemaSegment>();
        var a = Sentences(text.Main);
        var b = Sentences(text.Other ?? "");
        if (text.Other == null || a.Count != b.Count
            || (!HardBreak(text.Main) && !HardBreak(text.Other) && fitsMain(text.Main) && fitsOther(text.Other)))
            Append(text.Main, text.Other, 0, 0);
        else
            for (int i = 0; i < a.Count; i++) Append(a[i].Text, b[i].Text, a[i].Offset, b[i].Offset);
        return result;

        void Append(string main, string? other, int start, int second)
        {
            var top = Split(main, fitsMain);
            var bottom = Split(other ?? "", fitsOther);
            int count = Math.Max(top.Count, bottom.Count);
            if (other != null)
            {
                Balance(top, count, fitsMain);
                Balance(bottom, count, fitsOther);
            }
            for (int i = 0; i < count; i++)
            {
                var first = top[Math.Min(i, top.Count - 1)];
                var last = bottom[Math.Min(i, bottom.Count - 1)];
                result.Add(new(first.Text, other == null ? null : last.Text, first.Offset + start, last.Offset + second));
            }
        }
    }

    private static bool HardBreak(string value) => value.IndexOfAny(['^', '\r', '\n']) >= 0;

    private static List<(string Text, int Offset)> Sentences(string value)
    {
        var parts = new List<(string, int)>();
        int start = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (!Stops.Contains(value[i]) || value[i] == '.' && i + 1 < value.Length && char.IsDigit(value[i + 1])) continue;
            while (i + 1 < value.Length && (Closing.Contains(value[i + 1]) || Stops.Contains(value[i + 1]))) i++;
            parts.Add((value[start..(i + 1)], start));
            start = i + 1;
        }
        if (start < value.Length && !string.IsNullOrWhiteSpace(value[start..])) parts.Add((value[start..], start));
        else if (parts.Count > 0 && start < value.Length) parts[^1] = (value[parts[^1].Item2..], parts[^1].Item2);
        if (parts.Count == 0) parts.Add((value, 0));
        return parts;
    }

    private static void Balance(List<(string Text, int Offset)> parts, int count, Func<string, bool> fits)
    {
        while (parts.Count < count)
        {
            int index = 0;
            for (int i = 1; i < parts.Count; i++)
                if (parts[i].Text.Length > parts[index].Text.Length) index = i;
            var (line, start) = parts[index];
            var cuts = StringInfo.ParseCombiningCharacters(line);
            if (cuts.Length < 2) break;
            int at = cuts[cuts.Length / 2];
            int near = cuts.Skip(1).Where(x => char.IsWhiteSpace(line[x - 1]) || Pauses.Contains(line[x - 1]))
                .OrderBy(x => Math.Abs(x - at)).FirstOrDefault();
            if (near > 0) at = near;
            else if (!line.Any(c => c is >= '\u3040' and <= '\u9fff' or >= '\uac00' and <= '\ud7af'))
                break; // Keep an already fitting word intact while the longer track continues.
            if (string.IsNullOrWhiteSpace(line[..at]) || string.IsNullOrWhiteSpace(line[at..])
                || !fits(line[..at]) || !fits(line[at..])) break;
            parts[index] = (line[..at], start);
            parts.Insert(index + 1, (line[at..], start + at));
        }
    }

    internal static List<(string Text, int Offset)> Split(string text, Func<string, bool> fits)
    {
        var parts = new List<(string, int)>();
        int offset = 0;
        foreach (string line in text.Split(['^', '\r', '\n']))
        {
            if (line.Length > 0)
            {
                int[] starts = [.. StringInfo.ParseCombiningCharacters(line), line.Length];
                int start = 0;
                while (start < starts.Length - 1)
                {
                    int last = starts.Length - 1;
                    int low = start + 1, high = last;
                    while (low < high)
                    {
                        int mid = (low + high + 1) / 2;
                        if (fits(line[starts[start]..starts[mid]])) low = mid;
                        else high = mid - 1;
                    }
                    int end = low;
                    if (end < last)
                    {
                        int stop = 0, pause = 0, space = 0;
                        for (int j = start + 1; j <= end; j++)
                        {
                            char c = line[starts[j - 1]];
                            if (Stops.Contains(c)) stop = j;
                            else if (Pauses.Contains(c)) pause = j;
                            else if (char.IsWhiteSpace(c)) space = j;
                            else if (Closing.Contains(c) && stop > start && stop == j - 1) stop = j;
                        }
                        int cut = stop > start ? stop : pause > start ? pause : space;
                        if (cut > start && !string.IsNullOrWhiteSpace(line[starts[start]..starts[cut]])) end = cut;
                    }
                    parts.Add((line[starts[start]..starts[end]], offset + starts[start]));
                    start = end;
                }
            }
            offset += line.Length + 1;
        }
        if (parts.Count == 0) parts.Add(("", 0));
        return parts;
    }

    internal static int Relocate(List<CinemaSegment> parts, CinemaSegment old) =>
        Math.Max(0, parts.FindLastIndex(p => p.Offset <= old.Offset && p.OtherOffset <= old.OtherOffset));

    internal static string Prefix(string text, int visible)
    {
        if (visible >= text.Length) return text;
        int[] starts = StringInfo.ParseCombiningCharacters(text);
        return visible >= starts.Length ? text : text[..starts[Math.Max(0, visible)]];
    }
}
