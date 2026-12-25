using System.Diagnostics;
using NightBus.Core;
using ShadowDusk.Compiler;
using ShadowDusk.Core;

return args switch
{
    ["shaders", var src, var dst] => Shaders(src, dst),
    ["check", var n] => Check(int.Parse(n)),
    ["shops", var seed] => ListShops(ulong.Parse(seed)),
    ["story", var folder] => CheckStory(folder),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: NightBus.Tools shaders <src-dir> <out-dir> | check <seed-count> | shops <seed> | story <folder>");
    return 2;
}

static int CheckStory(string folder)
{
    try
    {
        string root = Path.Combine(folder, "..", "..", "assets");
        var story = Story.Load(folder, Directory.Exists(root) ? root : "assets");
        var r = StoryCheck.Run(story);
        foreach (string p in r.Problems) Console.WriteLine("problem: " + p);
        foreach (string n in r.Notes) Console.WriteLine("note: " + n);
        if (r.Problems.Count > 0) return 1;
        if (story.English is { } e) Console.WriteLine($"{e.Title}: script.en.txt follows script.txt");
        Console.WriteLine($"{story.Title}: {story.Script.Steps.OfType<Say>().Count()} lines, {story.Script.Steps.OfType<Choose>().Count()} choices, {r.Seconds.Min / 60:F1} to {r.Seconds.Max / 60:F1} minutes. OK");
        return 0;
    }
    catch (StoryException e) { Console.WriteLine("problem: " + e.Message); return 1; }
}

static int ListShops(ulong seed)
{
    foreach (var x in new StreetLayout(seed).Shops.OrderBy(x => x.S))
        Console.WriteLine($"{x.S,6:F1} m  {(x.Side < 0 ? "left " : "right")}  {x.Kind}");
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

static int Check(int count)
{
    var sw = Stopwatch.StartNew();
    int bad = 0;
    var prints = new System.Collections.Concurrent.ConcurrentDictionary<ulong, byte>();
    Parallel.For(1, count + 1, i =>
    {
        var l = new StreetLayout((ulong)i);
        var errors = LayoutCheck.Run(l);
        if (l.Fingerprint() != new StreetLayout((ulong)i).Fingerprint()) errors.Add("not deterministic");
        prints.TryAdd(l.Fingerprint(), 0);
        if (errors.Count == 0) return;
        if (Interlocked.Increment(ref bad) <= 10) Console.WriteLine($"seed {i}: {errors.Count} problems, e.g. {string.Join("; ", errors.Take(3))}");
    });
    Console.WriteLine($"{count - bad}/{count} seeds pass, {prints.Count} distinct streets, {sw.Elapsed.TotalSeconds:F1}s");
    return bad == 0 && prints.Count == count ? 0 : 1;
}
