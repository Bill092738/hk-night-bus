using System.Globalization;

namespace NightBus.Core;

public abstract record Step(int Line);
/// <summary>Speaker is null for narration.</summary>
public sealed record Say(int Line, string? Speaker, string Text) : Step(Line);
public sealed record Choose(int Line, IReadOnlyList<(string Text, string? Label)> Options) : Step(Line);
public sealed record Goto(int Line, string Label) : Step(Line);
public sealed record If(int Line, string Name, string Op, int Value, string Label) : Step(Line)
{
    public bool Holds(int v) => Op switch { "==" => v == Value, "!=" => v != Value, ">" => v > Value, "<" => v < Value, ">=" => v >= Value, _ => v <= Value };
}
public sealed record Assign(int Line, string Name, int Value, bool Add) : Step(Line);
/// <summary>A direction to the stage. The arguments have been checked.</summary>
public sealed record Direct(int Line, string Name, string[] Args) : Step(Line)
{
    public float Number(int i, float otherwise = 0) => i < Args.Length ? float.Parse(Args[i], CultureInfo.InvariantCulture) : otherwise;
}

/// <summary>
/// The script of a story, one thing per line:
///   阿婆：文字          someone speaks            # note         ignored
///   文字                narration                 == name ==     a place to jump to
///   * 文字 -> name      a choice                  @command ...   a direction, a jump or a counter
/// </summary>
public sealed class Script
{
    /// <summary>Lengths in Chinese characters, see TextWrap.Size.</summary>
    public const int LongestLine = 96, LongestChoice = 18, LongestName = 8, MostChoices = 4;
    public IReadOnlyList<Step> Steps { get; }
    public IReadOnlyDictionary<string, int> Labels { get; }

    /// <summary>Changes with anything but comments and empty lines.</summary>
    public string Fingerprint { get; }

    private Script(List<Step> steps, Dictionary<string, int> labels, string print) => (Steps, Labels, Fingerprint) = (steps, labels, print);

    public static Script Parse(string[] lines, string file, IReadOnlyDictionary<string, Scene> scenes, IReadOnlySet<string> seats, IReadOnlySet<string> looks)
    {
        var steps = new List<Step>();
        var labels = new Dictionary<string, int>();
        var options = new List<(string, string?)>();
        var wrong = new List<string>();
        var print = new System.Text.StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            int n = i + 1;
            string s = lines[i].Trim().Trim('\u3000', '\uFEFF');
            void Bad(string what) => wrong.Add($"line {n}: {what}");
            if (s.Length == 0 || s[0] == '#') continue;
            print.Append(s).Append('\n');
            if (s[0] == '*')
            {
                string[] p = s[1..].Split("->", 2, StringSplitOptions.TrimEntries);
                if (p[0].Length == 0 || TextWrap.Size(p[0]) > LongestChoice) Bad($"a choice has 1 to {LongestChoice} Chinese characters, or {Latin(LongestChoice)} letters");
                if (options.Count == 0) steps.Add(new Choose(n, options = []));
                options.Add((p[0], p.Length > 1 ? p[1] : null));
                if (options.Count == MostChoices + 1) Bad($"at most {MostChoices} choices");
                continue;
            }
            options = [];
            if (s.StartsWith("=="))
            {
                string name = s.Trim('=', ' ');
                if (name.Length == 0) Bad("a label needs a name: == name ==");
                else if (!labels.TryAdd(name, steps.Count)) Bad($"there are two labels called {name}");
            }
            else if (s[0] == '@') Command(s[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries), s, n, Bad);
            else
            {
                // A backslash keeps a colon from naming a speaker.
                bool plain = s[0] == '\\';
                if (plain) s = s[1..];
                int colon = plain ? -1 : s.IndexOfAny(['：', ':']);
                string? who = colon > 0 && IsName(s[..colon]) ? s[..colon] : null;
                string text = who == null ? s : s[(colon + 1)..].Trim();
                if (text.Length == 0) Bad($"{who} says nothing");
                if (TextWrap.Size(text) > LongestLine) Bad($"{text.Length} characters do not fit in the box; split it at {LongestLine} Chinese characters, or {Latin(LongestLine)} letters");
                steps.Add(new Say(n, who, text));
            }
        }

        void Command(string[] w, string whole, int n, Action<string> Bad)
        {
            if (w.Length == 0) { Bad("@ needs a command"); return; }
            string[] a = w[1..];
            bool Num(int i, float lo = float.MinValue, float hi = float.MaxValue) => i < a.Length && float.TryParse(a[i], CultureInfo.InvariantCulture, out float v) && v >= lo && v <= hi;
            bool Whole(int i) => i < a.Length && int.TryParse(a[i], CultureInfo.InvariantCulture, out _);
            bool One(params string[] of) => a.Length == 1 && of.Contains(a[0]);
            switch (w[0])
            {
                case "goto" when a.Length == 1: steps.Add(new Goto(n, a[0])); return;
                case "if" when a.Length == 5 && a[1] is "==" or "!=" or ">" or "<" or ">=" or "<=" && Whole(2) && a[3] == "->": steps.Add(new If(n, a[0], a[1], int.Parse(a[2], CultureInfo.InvariantCulture), a[4])); return;
                case "set" or "add" when a.Length == 2 && Whole(1): steps.Add(new Assign(n, a[0], int.Parse(a[1], CultureInfo.InvariantCulture), w[0] == "add")); return;
                case "goto": Bad("write @goto label"); return;
                case "if": Bad("write @if name >= 1 -> label, with spaces"); return;
                case "set" or "add": Bad($"write @{w[0]} name 1"); return;
            }
            string? usage = w[0] switch
            {
                "scene" => a.Length == 1 && scenes.ContainsKey(a[0]) ? null : $"@scene takes one of the scenes in story.json: {string.Join(", ", scenes.Keys)}",
                "title" => a.Length > 0 ? null : "@title needs its text",
                "weather" => a.Length == 1 && Enum.GetNames<WeatherMode>().Any(x => x.Equals(a[0], StringComparison.OrdinalIgnoreCase)) ? null : "@weather auto, clear, light, moderate, heavy or storm",
                "rain" => a.Length == 1 && Num(0, 0, 1) ? null : "@rain takes 0 to 1",
                "seat" => a.Length == 1 && seats.Contains(a[0]) ? null : "@seat takes a free seat from assets/seats.json, e.g. U01A",
                "look" => a.Length is 2 or 3 && Num(0, -180, 180) && Num(1, -60, 60) && (a.Length == 2 || Num(2, 0, 60)) ? null : "@look degrees-right degrees-up [seconds]",
                "camera" => One("seat", "outside") || a.Length == 4 && a[0] == "street" && Num(1) && Num(2) && Num(3) ? null : "@camera seat, @camera outside, or @camera street metres right up",
                "preset" => a.Length == 1 && (a[0] == "auto" || looks.Contains(a[0])) ? null : $"@preset auto, {string.Join(", ", looks.Order())}",
                "bus" => One("hold", "go") ? null : "@bus hold or @bus go",
                "fade" => a.Length is 1 or 2 && a[0] is "in" or "out" && (a.Length == 1 || Num(1, 0, 60)) ? null : "@fade in or @fade out, then seconds",
                "wait" => a.Length == 1 && Num(0, 0, 600) || One("drive") || a.Length == 2 && (a[0] == "stop" || a[0] == "at" && Num(1, 0)) ? null : "@wait seconds, @wait stop name, @wait at metres, or @wait drive",
                "riders" => a.Length == 1 && Enum.GetNames<Riders>().Any(x => x.Equals(a[0], StringComparison.OrdinalIgnoreCase)) ? null : "@riders all, glass or gone",
                "vanish" => a.Length == 1 && scenes.Values.Any(x => x.People.Any(p => p.Loose && p.Who == a[0])) ? null : "@vanish takes somebody of a scene's people who has \"loose\": true",
                "have" => a.Length is 1 or 2 && Thing.Find(a[0]) is { } t && t.PageOf(a.Length > 1 ? a[1] : "") >= 0 ? null
                    : $"@have takes a thing and one of its pages: {string.Join(", ", Thing.All.SelectMany(t => t.Pages.Select(p => $"{t.Id} {p.Key}".Trim())))}",
                "lose" => a.Length == 1 && Thing.Find(a[0]) != null ? null : $"@lose takes a thing: {string.Join(", ", Thing.All.Select(t => t.Id))}",
                "end" => a.Length == 0 ? null : "@end stands alone",
                _ => $"there is no @{w[0]}",
            };
            if (usage != null) Bad(usage);
            else steps.Add(new Direct(n, w[0], w[0] == "title" ? [whole[6..].Trim()] : a));
        }

        foreach (var (line, label) in steps.SelectMany(s => s switch
        {
            Goto g => [(g.Line, g.Label)], If f => [(f.Line, f.Label)],
            Choose c => c.Options.Where(o => o.Label != null).Select(o => (c.Line, o.Label!)), _ => (IEnumerable<(int, string)>)[],
        })) if (!labels.ContainsKey(label)) wrong.Add($"line {line}: no label == {label} ==");
        // Stops are named per route, so a name has to exist on at least one of them.
        foreach (var d in steps.OfType<Direct>().Where(d => d.Name == "wait" && d.Args[0] == "stop"))
            if (!scenes.Values.Any(x => StopIndex(x.Route, d.Args[1]) >= 0)) wrong.Add($"line {d.Line}: no stop {d.Args[1]}");
        if (steps.FirstOrDefault() is not Direct { Name: "scene" }) wrong.Add("the first thing in a script must be @scene");
        if (wrong.Count > 0) throw new StoryException($"{file}:\n  {string.Join("\n  ", wrong)}");
        return new(steps, labels, Spoken.Hash(print.ToString()));
    }

    private static int Latin(int size) => (int)(size / TextWrap.Size('a'));

    /// <summary>Short and without punctuation. A name of several words has a capital on each: Old Man.</summary>
    private static bool IsName(string s) => TextWrap.Size(s) <= LongestName && !s.Any(char.IsPunctuation) && (!s.Any(char.IsWhiteSpace) || s.Split(' ').All(w => w.Length > 0 && char.IsUpper(w[0])));

    public IReadOnlyList<Say> Lines => [.. Steps.OfType<Say>()];

    /// <summary>
    /// A translation or a script for the voices must have a line for every line, with everything else in the same order. Null if it has.
    /// </summary>
    /// <param name="names">Compare the names of the speakers too.</param>
    public static string? Difference(Script a, Script b, bool names = false)
    {
        List<(int Line, string What)> Shape(Script s)
        {
            var r = new List<(int, string)>();
            for (int i = 0; i <= s.Steps.Count; i++)
            {
                int line = s.Steps[Math.Min(i, s.Steps.Count - 1)].Line;
                foreach (string l in s.Labels.Where(l => l.Value == i).Select(l => l.Key)) r.Add((line, $"== {l} =="));
                if (i == s.Steps.Count) break;
                switch (s.Steps[i])
                {
                    case Say t: r.Add((line, t.Speaker == null ? "narration" : names ? $"a line of {t.Speaker}" : "somebody speaking")); break;
                    case Choose c: r.Add((line, $"{c.Options.Count} choices" + string.Concat(c.Options.Select(o => $" -> {o.Label ?? "(on)"}")))); break;
                    case Goto g: r.Add((line, $"@goto {g.Label}")); break;
                    case If f: r.Add((line, $"@if {f.Name} {f.Op} {f.Value} -> {f.Label}")); break;
                    case Assign x: r.Add((line, $"@{(x.Add ? "add" : "set")} {x.Name} {x.Value}")); break;
                    case Direct d: r.Add((line, d.Name == "title" ? "@title" : string.Join(' ', ["@" + d.Name, .. d.Args]))); break;
                }
            }
            return r;
        }
        var (x, y) = (Shape(a), Shape(b));
        for (int i = 0; i < Math.Max(x.Count, y.Count); i++)
        {
            if (i >= x.Count) return $"line {y[i].Line}: {y[i].What} is not in script.txt";
            if (i >= y.Count) return $"{x[i].What} from line {x[i].Line} of script.txt is missing at the end";
            if (x[i].What != y[i].What) return $"line {y[i].Line}: {y[i].What}, where script.txt has {x[i].What} (line {x[i].Line})";
        }
        return null;
    }

    /// <summary>The first step at a line or after it; every option of a choice is that choice.</summary>
    public int StepAt(int line)
    {
        for (int i = 0; i < Steps.Count; i++)
            if (Steps[i].Line >= line || Steps[i] is Choose c && line < Steps[i].Line + c.Options.Count) return i;
        return Steps.Count - 1;
    }

    /// <summary>Which options lead to a step the soonest, and how many scenes begin on the way. Null if none do.</summary>
    public static (IReadOnlyList<int> Picks, int Scenes)? Way(Script s, int target)
    {
        var todo = new Queue<(int Next, Dictionary<string, int> Counters, int[] Picks, int Scenes)>([(0, [], [], 0)]);
        var seen = new HashSet<string>();
        while (todo.TryDequeue(out var at) && seen.Count < 20000)
        {
            var (next, counters, picks, scenes) = at;
            for (int spent = 0; next < s.Steps.Count && spent < 10000; spent++)
            {
                if (next == target) return (picks, scenes);
                var step = s.Steps[next++];
                if (step is Goto g) next = s.Labels[g.Label];
                else if (step is Assign a) counters = new(counters) { [a.Name] = a.Value + (a.Add ? counters.GetValueOrDefault(a.Name) : 0) };
                else if (step is If f) { if (f.Holds(counters.GetValueOrDefault(f.Name))) next = s.Labels[f.Label]; }
                else if (step is Direct { Name: "scene" }) scenes++;
                else if (step is Direct { Name: "end" }) break;
                else if (step is Choose c)
                {
                    if (!seen.Add($"{next}|{string.Join(',', counters.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}"))}")) break;
                    for (int i = 0; i < c.Options.Count; i++) todo.Enqueue((c.Options[i].Label is { } l ? s.Labels[l] : next, counters, [.. picks, i], scenes));
                    break;
                }
            }
        }
        return null;
    }

    /// <summary>A stop by name, or by number counting from 0. -1 if there is none.</summary>
    public static int StopIndex(Route r, string stop)
    {
        if (int.TryParse(stop, CultureInfo.InvariantCulture, out int i)) return i >= 0 && i < r.Stops.Count ? i : -1;
        return r.Stops.ToList().FindIndex(b => b.Name == stop);
    }
}
