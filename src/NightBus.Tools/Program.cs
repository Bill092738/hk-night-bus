using System.Text.Json;
using System.Diagnostics;
using NightBus.Core;
using ShadowDusk.Compiler;
using ShadowDusk.Core;

return args switch
{
    ["shaders", var src, var dst] => Shaders(src, dst),
    ["check", var n] => Check(int.Parse(n), false),
    ["check", var n, "made"] => Check(int.Parse(n), true),
    ["route", var seed] => ShowRoute(RouteMaker.Make(ulong.Parse(seed))),
    ["shops", var seed] => ListShops(ulong.Parse(seed)),
    ["details", var seed] => ListDetails(new(ulong.Parse(seed))),
    ["details", var seed, "made"] => ListDetails(new(ulong.Parse(seed), RouteMaker.Make(ulong.Parse(seed)))),
    ["story", var folder] => CheckStory(folder),
    ["voices"] => ListVoices(null),
    ["voices", var folder] => ListVoices(folder),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: NightBus.Tools shaders <src-dir> <out-dir> | check <seed-count> [made] | shops <seed> | details <seed> [made] | route <seed> | story <folder> | voices [story folder]");
    return 2;
}

static int CheckStory(string folder)
{
    try
    {
        var story = Story.Load(folder, Assets(folder));
        var r = StoryCheck.Run(story);
        foreach (string p in r.Problems) Console.WriteLine("problem: " + p);
        foreach (string n in r.Notes) Console.WriteLine("note: " + n);
        if (r.Problems.Count > 0) return 1;
        if (story.English is { } e) Console.WriteLine($"{e.Title}: script.en.txt follows script.txt");
        foreach (var (language, lines) in story.Spoken)
        {
            // A changed line has lost its recording; make_voices.py makes the new one.
            int silent = lines.Count(l => !File.Exists(Path.Combine(folder, "voice", l.File(language))));
            Console.WriteLine($"voice {Spoken.Code(language)}: {lines.Count - silent} of {lines.Count} lines recorded");
        }
        Console.WriteLine($"{story.Title}: {story.Script.Steps.OfType<Say>().Count()} lines, {story.Script.Steps.OfType<Choose>().Count()} choices, {r.Seconds.Min / 60:F1} to {r.Seconds.Max / 60:F1} minutes. OK");
        return 0;
    }
    catch (StoryException e) { Console.WriteLine("problem: " + e.Message); return 1; }
}

/// <summary>Everything that has to be recorded, as JSON for scripts/make_voices.py: a story and the stops on its routes, or the free ride's stops.</summary>
static int ListVoices(string? folder)
{
    try
    {
        var story = folder == null ? null : Story.Load(folder, Assets(folder));
        IEnumerable<Route> routes = story == null ? [Route.Default, new() { Stops = [Route.Default.Stops[0], .. RouteMaker.StopNames.Concat(RouteMaker.LastNames).Concat(RouteMaker.InterchangeNames.Select(n => (n.Name, n.English))).Select(n => new BusStop(n.Name, n.English, 0, false))] }] : story.Scenes.Values.Select(s => s.Route).Where(r => !ReferenceEquals(r, Route.Default));
        var lines = (story?.Spoken.SelectMany(l => l.Value.Select(s => (Language: l.Key, Line: s))) ?? []).Concat(routes.SelectMany(Spoken.Announcements)).Distinct();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            voices = story?.Voices ?? [],
            lines = lines.Select(x => new { language = Spoken.Code(x.Language), speaker = x.Line.Speaker, text = x.Line.Text, file = x.Line.File(x.Language) }),
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return 0;
    }
    catch (StoryException e) { Console.Error.WriteLine(e.Message); return 1; }
}

static string Assets(string story) => Path.Combine(story, "..", "..", "assets") is var root && Directory.Exists(root) ? root : "assets";

static int ListShops(ulong seed)
{
    var l = new StreetLayout(seed);
    foreach (var x in l.Shops.OrderBy(x => x.S))
        Console.WriteLine($"{x.S,6:F1} m  {(x.Side < 0 ? "left " : "right")}  {x.Kind}");
    // And the stairways that are more than a picture.
    foreach (var m in l.Modules.Where(m => m.Module == Stairway.Module))
    {
        int near = Enumerable.Range(0, l.Route.Length).MinBy(s => System.Numerics.Vector3.DistanceSquared(l.Path.At(s).Pos, m.Pos));
        Console.WriteLine($"{near,6} m  {(System.Numerics.Vector3.Dot(m.Pos - l.Path.At(near).Pos, l.Path.At(near).Right) < 0 ? "left " : "right")}  stairs");
    }
    return 0;
}

/// <summary>Where the small things stand, to look at them with --eye. On the fixed route, or with "made" on the one that belongs to the seed.</summary>
static int ListDetails(StreetLayout l)
{
    foreach (var m in l.Modules.Where(m => m.Module.StartsWith("dt_")))
    {
        int near = Enumerable.Range(0, l.Route.Length).MinBy(s => System.Numerics.Vector3.DistanceSquared(l.Path.At(s).Pos, m.Pos));
        var f = l.Path.At(near);
        var d = m.Pos - f.Pos;
        Console.WriteLine($"{near + System.Numerics.Vector3.Dot(d, f.Forward),7:F1} m  {System.Numerics.Vector3.Dot(d, f.Right),6:F2} right of centre  {m.Module}");
    }
    return 0;
}

static int Shaders(string src, string dst)
{
    Directory.CreateDirectory(dst);
    string common = File.ReadAllText(Path.Combine(src, "common.fxh"));
    int failed = 0;
    foreach (string fx in Directory.GetFiles(src, "*.fx").Order())
    {
        // common.fxh is spliced in, with #line so errors point at the real file.
        string code = common + "\n#line 1\n" + File.ReadAllText(fx);
        var r = new EffectCompiler().CompileAsync(code, new CompilerOptions { Target = PlatformTarget.OpenGL }).Result;
        string name = Path.GetFileNameWithoutExtension(fx);
        if (r.IsSuccess) File.WriteAllBytes(Path.Combine(dst, name + ".mgfx"), r.Value.Data);
        else { failed++; foreach (var e in r.Error) Console.Error.WriteLine($"{name}.fx: {e}"); }
        Console.WriteLine($"{name}: {(r.IsSuccess ? r.Value.Data.Length + " bytes" : "FAILED")}");
    }
    return failed == 0 ? 0 : 1;
}

/// <summary>What the bus of a seed passes, in order.</summary>
static int ShowRoute(Route r)
{
    var at = new List<(float S, string What)> { (r.WalledFrom, "walled block") };
    at.AddRange(r.Stops.Select(b => (b.S, $"stop {b.Name} {b.English}{(b.Major ? ", a big one" : "")}")));
    at.AddRange(r.Junctions.Select(j => (j.S, $"{(j.Turn == Turn.None ? "street" : $"turn {j.Turn}")} {j.Name}{(j.Flyover ? ", flyover" : "")}")));
    at.AddRange(r.Happenings.Select(h => (h.S, h.Kind.ToString())));
    at.AddRange(r.Footbridges.Select(b => (b, "footbridge")));
    if (r.Highway is { } h)
    {
        if (h.Level) at.Add((h.From, $"trunk road, {h.Lanes} lanes"));
        else at.AddRange([(h.From, $"expressway {h.Number} {h.Name}, {h.Lanes} lanes"), (h.MainFrom, "viaduct"), (h.MainTo, "ramp down")]);
        if (h.RoundFrom) at.Add((h.From + Roundabout.Span / 2f, "roundabout")); if (h.RoundTo) at.Add((h.To - Roundabout.Span / 2f, "roundabout"));
        if (h.HasTunnel) at.AddRange([(h.TunnelFrom, "tunnel"), (h.TunnelTo, "end of the tunnel")]);
    }
    Console.WriteLine($"{r.Number} to {r.Destination}, {r.Length} m");
    foreach (var (s, what) in at.OrderBy(x => x.S)) Console.WriteLine($"{s,7:F0}  {what}");
    return 0;
}

/// <param name="made">Each seed on its own route instead of the fixed one.</param>
static int Check(int count, bool made)
{
    var sw = Stopwatch.StartNew();
    int bad = 0, fast = 0, trunk = 0, plain = 0, fixedOnes = 0;
    long metres = 0, up = 0, wide = 0;
    var prints = new System.Collections.Concurrent.ConcurrentDictionary<ulong, byte>();
    Parallel.For(1, count + 1, i =>
    {
        StreetLayout Build() => new((ulong)i, made ? RouteMaker.Make((ulong)i) : null);
        var l = Build();
        var errors = LayoutCheck.Run(l);
        Interlocked.Add(ref metres, l.Route.Length);
        if (l.Route.Highway is { } h) { Interlocked.Increment(ref h.Level ? ref trunk : ref fast); Interlocked.Add(ref h.Level ? ref wide : ref up, h.To - h.From); }
        else if (l.Route.Footbridges.Count == 0 && !l.Route.Junctions.Any(j => j.Flyover)) Interlocked.Increment(ref plain);
        if (made && ReferenceEquals(l.Route, Route.Default)) Interlocked.Increment(ref fixedOnes);
        if (l.Fingerprint() != Build().Fingerprint()) errors.Add("not deterministic");
        prints.TryAdd(l.Fingerprint(), 0);
        if (errors.Count == 0) return;
        if (Interlocked.Increment(ref bad) <= 10) Console.WriteLine($"seed {i}: {errors.Count} problems, e.g. {string.Join("; ", errors.Take(3))}");
    });
    Console.WriteLine($"{count - bad}/{count} seeds pass, {prints.Count} distinct streets, {fast} with an expressway ({100f * up / metres:F1} % of the length), {trunk} with a trunk road ({100f * wide / metres:F1} %), {plain} plain, {fixedOnes} on the fixed route for want of another, {sw.Elapsed.TotalSeconds:F1}s");
    return bad == 0 && prints.Count == count ? 0 : 1;
}
