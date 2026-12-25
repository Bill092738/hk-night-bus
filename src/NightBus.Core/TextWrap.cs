namespace NightBus.Core;

/// <summary>Breaks Chinese text between characters, Latin text between words, and keeps punctuation where it belongs.</summary>
public static class TextWrap
{
    private const string NeverFirst = "，。、；：？！…—·」』）》〉】％,.;:?!)%", NeverLast = "「『（《〈【(";

    /// <summary>Room a text takes, in Chinese characters; a Latin letter needs about half of one.</summary>
    public static float Size(string s) => s.Sum(Size);
    public static float Size(char c) => c < 0x250 ? .55f : 1;

    public static List<string> Lines(string text, float width, Func<char, float> advance)
    {
        var lines = new List<string>();
        int from = 0;
        while (from < text.Length)
        {
            float w = 0;
            int to = from;
            while (to < text.Length && (w += advance(text[to])) <= width) to++;
            if (to == text.Length) { lines.Add(text[from..]); break; }
            int cut = Math.Max(to, from + 1);
            while (cut > from + 1 && !MayBreak(text, cut)) cut--;
            if (cut == from + 1) cut = Math.Max(to, from + 1);      // nothing better: break where it is full
            lines.Add(text[from..cut].TrimEnd(' '));
            for (from = cut; from < text.Length && text[from] == ' ';) from++;
        }
        return lines;
    }

    private static bool MayBreak(string t, int at)
        => !NeverFirst.Contains(t[at]) && !NeverLast.Contains(t[at - 1]) && !(Word(t[at - 1]) && Word(t[at]));

    private static bool Word(char c) => c < 0x250 && (char.IsLetterOrDigit(c) || c is '\'' or '-');
}
