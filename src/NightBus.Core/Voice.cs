using System.Text;

namespace NightBus.Core;

public enum VoiceLanguage { Cantonese, Mandarin, English, Off }

/// <summary>
/// One recorded sentence. The file is named after who says what, so a changed line falls silent instead of being
/// read out in its old words, and lines can be moved freely.
/// </summary>
public sealed record Spoken(string Speaker, string Text)
{
    public const string Narrator = "旁白", Announcer = "報站";

    public static string Code(VoiceLanguage l) => l switch { VoiceLanguage.Cantonese => "yue", VoiceLanguage.Mandarin => "cmn", _ => "en" };

    /// <summary>FNV-1a over UTF-8, as 16 hex digits.</summary>
    public string Key => Hash($"{Speaker}\n{Text}");

    internal static string Hash(string s)
    {
        ulong h = 14695981039346656037;
        foreach (byte b in Encoding.UTF8.GetBytes(s)) h = (h ^ b) * 1099511628211;
        return h.ToString("x16");
    }

    /// <summary>Path below a voice folder.</summary>
    public string File(VoiceLanguage l) => $"{Code(l)}/{Key}.ogg";

    /// <summary>What the bus says after it leaves the stop before.</summary>
    public static Spoken NextStop(BusStop stop, VoiceLanguage l) => new(Announcer, l == VoiceLanguage.English ? $"Next stop, {stop.English}." : $"下一站，{stop.Name}。");

    /// <summary>All the announcements of a route in every language. Nothing is said about the first stop.</summary>
    public static IEnumerable<(VoiceLanguage Language, Spoken Line)> Announcements(Route r)
        => from l in new[] { VoiceLanguage.Cantonese, VoiceLanguage.Mandarin, VoiceLanguage.English } from s in r.Stops.Skip(1) select (l, NextStop(s, l));
}
