namespace NightBus.Core;

/// <summary>Everything a script can do to the world. The game implements it with a renderer, the checker without one.</summary>
public interface IStage
{
    /// <summary>True until the scene asked for last can be seen. The script waits.</summary>
    bool Loading { get; }
    Ride Ride { get; }
    Scene Scene { get; }
    void Load(Scene scene);
    void SetWeather(WeatherMode mode);
    void SetRain(float strength);
    /// <summary>Walk to another seat, which takes as long as it takes.</summary>
    void Sit(string seat);
    bool Moving => false;
    /// <summary>Turns the player's head, in degrees; afterwards they may look where they like.</summary>
    void Look(float right, float up, float seconds);
    /// <summary>kind is seat, outside or street; street takes metres along, right of the middle, and up.</summary>
    void Camera(string kind, float[] at);
    /// <summary>Null goes back to blending by district.</summary>
    void Hold(string? preset);
    void Fade(bool visible, float seconds);
    /// <summary>Who is seen on the upper deck. Every scene begins with all of them.</summary>
    void Show(Riders riders) { }
    /// <summary>Take a loose bystander of the scene away.</summary>
    void Vanish(string who) { }
    /// <summary>Something in the player's bag, turned to one of its pages.</summary>
    void Have(string thing, string page) { }
    void Lose(string thing) { }
    /// <summary>Say a line of the script aloud, counting from 0. Returns how many seconds it takes, 0 if it is not to be heard.</summary>
    float Speak(int line) => 0;
    /// <summary>Be in a seat without the walk.</summary>
    void Place(string seat) => Sit(seat);
    /// <summary>The story could be taken up again from here: the stage as it is now, and this step next.</summary>
    void Mark(Bookmark mark) { }
    bool Speaking => false;
    void Hush() { }
}

/// <summary>One thing the player has read, or, with an option, chosen. Steps count from 0 and are the same in every language.</summary>
public readonly record struct Passed(int Step, int? Option = null);

/// <summary>A place in a story: the scene, the step to run next, and everything that led there.</summary>
public sealed record Bookmark(string Scene, int Step, IReadOnlyDictionary<string, int> Counters, IReadOnlyList<Passed> History);

/// <summary>Runs a script against a stage. What to draw is in Line, Shown, Choice and Title; the player's keys come in through Next, Move and Pick.</summary>
public sealed class StoryPlayer(Story story, IStage stage)
{
    public const float TitleSeconds = 4.5f, DefaultFade = 1.5f;
    private const float LettersPerSecond = 22;
    private readonly Dictionary<int, int> _number = story.Script.Lines.Select((l, i) => (l.Line, i)).ToDictionary(x => x.Line, x => x.i);
    private float _pace = LettersPerSecond;

    public Story Story => story;
    public Say? Line { get; private set; }
    /// <summary>How many characters of the line have been typed.</summary>
    public int Shown { get; private set; }
    public bool Typing => Line != null && Shown < Line.Text.Length;
    /// <summary>Set once the question in front of it has been typed out.</summary>
    public Choose? Choice { get; private set; }
    public int Selected { get; private set; }
    public string? Title { get; private set; }
    public float TitleAge { get; private set; }
    /// <summary>Goes on by itself after a time to read; still stops at choices.</summary>
    public bool Auto { get; set; }
    public bool Finished { get; private set; }
    public List<(string? Speaker, string Text)> Log { get; } = [];
    public IReadOnlyDictionary<string, int> Counters => _counters;
    public int At => _next < story.Script.Steps.Count ? story.Script.Steps[_next].Line : story.Script.Steps[^1].Line;
    public IReadOnlySet<int> Seen => _seen;

    private readonly Dictionary<string, int> _counters = [];
    private readonly List<Passed> _history = [];
    private string _scene = "";
    private int _question;
    private readonly HashSet<int> _seen = [];
    private int _next;
    private float _typed, _idle, _wait;
    private Func<bool>? _until;

    /// <summary>Everything read and chosen so far.</summary>
    public IReadOnlyList<Passed> History => _history;

    /// <summary>Take a story up again. The scene must be on the stage, or on its way there. What was said is written into the log in the language of this script.</summary>
    public void Resume(Bookmark b)
    {
        (_scene, _next) = (b.Scene, b.Step);
        foreach (var (k, v) in b.Counters) _counters[k] = v;
        foreach (var p in b.History)
        {
            if (p.Step < 0 || p.Step >= story.Script.Steps.Count) continue;
            if (story.Script.Steps[p.Step] is Say s && p.Option == null) Log.Add((s.Speaker, s.Text));
            else if (story.Script.Steps[p.Step] is Choose c && p.Option is { } o && o >= 0 && o < c.Options.Count) Log.Add((null, "▶ " + c.Options[o].Text));
            else continue;
            _history.Add(p);
            _seen.Add(p.Step);
        }
    }

    // ---- beginning in the middle, for whoever writes the story

    private int _rushTo = -1, _rushScenes;
    private readonly Queue<int> _picks = new();

    /// <summary>
    /// Begin at a step instead of the first. Everything before it on the shortest way there is done without waiting: counters, things in
    /// the bag, and in its own scene also the weather, the seat and how far the bus has come.
    /// </summary>
    public void StartAt(int target)
    {
        if (target <= 0) return;
        var (picks, scenes) = Script.Way(story.Script, target) ?? throw new StoryException($"{story.Id}/script.txt: line {story.Original.Steps[target].Line}: nothing leads there");
        (_rushTo, _rushScenes) = (target, scenes);
        foreach (int p in picks) _picks.Enqueue(p);
    }

    /// <summary>A direction on the way to where the story is to begin. True when it has to wait for the scene.</summary>
    private bool Skim(Direct d)
    {
        string first = d.Args.Length > 0 ? d.Args[0] : "";
        if (d.Name == "scene")
        {
            _scene = first;
            if (--_rushScenes > 0) return false;
            stage.Load(story.Scenes[first]);
            return true;
        }
        if (d.Name is "have" or "lose") { Do(d); return false; }
        // Of the scenes before nothing is left.
        if (_rushScenes > 0) return false;
        switch (d.Name)
        {
            case "title": break;
            case "seat": stage.Place(first); break;
            case "look": stage.Look(d.Number(0), d.Number(1), 0); break;
            case "fade": stage.Fade(first == "in", .01f); break;
            case "wait" when first == "drive": if (stage.Ride.Phase == RidePhase.DoorsOpen) stage.Ride.Start(stage.Ride.S + 20); break;
            case "wait" when first == "at": if (stage.Ride.S < d.Number(1)) stage.Ride.Start(d.Number(1)); break;
            case "wait" when first == "stop":
                int stop = Script.StopIndex(stage.Scene.Route, d.Args[1]);
                if (stop > 0 && stage.Ride.S < stage.Scene.Route.Stops[stop].S) stage.Ride.Start(stage.Scene.Route.Stops[stop].S);
                break;
            case "wait": break;
            default: Do(d); break;
        }
        return false;
    }

    private void Mark(int step) { if (_rushTo < 0) Tell(step); }
    private void Tell(int step) => stage.Mark(new(_scene, step, new Dictionary<string, int>(_counters), [.. _history]));

    public void Update(float dt)
    {
        if (Finished || stage.Loading) return;
        if (Title != null && (TitleAge += dt) >= TitleSeconds) Title = null;
        if (Title != null) return;
        if (Line != null)
        {
            if (Typing)
            {
                _typed += dt * _pace;
                while (Typing && _typed >= 1) _typed -= Weight(Line.Text[Shown++]);
                if (!Typing) Typed();
                return;
            }
            if (stage.Speaking) { _heard = true; return; }
            _idle += dt;
            if (Auto && Choice == null && _idle > (_heard ? .9f : 1.4f + TextWrap.Size(Line.Text) * .07f)) Next();
            return;
        }
        if (Choice != null) return;
        if (_wait > 0) { _wait -= dt; return; }
        if (_until != null) { if (!_until()) return; _until = null; }
        Run();
    }

    /// <summary>Space, Enter or a click: finish typing, then go on, or take the selected choice.</summary>
    public void Next()
    {
        if (Title != null) { if (TitleAge > .6f) Title = null; return; }
        if (Typing) { Shown = Line!.Text.Length; Typed(); return; }
        if (Choice != null) { Pick(Selected); return; }
        if (Line == null) return;
        Line = null;
        stage.Hush();
        if (!Finished) Run();
    }

    public void Move(int by) { if (Choice != null) Selected = ((Selected + by) % Choice.Options.Count + Choice.Options.Count) % Choice.Options.Count; }

    public void Pick(int option)
    {
        if (Choice == null || option < 0 || option >= Choice.Options.Count) return;
        var (text, label) = Choice.Options[option];
        Log.Add((null, "▶ " + text));
        (Choice, Line) = (null, null);
        stage.Hush();
        if (label != null) _next = story.Script.Labels[label];
        _history.Add(new(_question, option));
        Mark(_next);
        Run();
    }

    private bool _heard;

    /// <summary>Breathe at the commas and full stops.</summary>
    private static float Weight(char c) => c switch { '。' or '！' or '？' or '…' or '—' or '.' or '!' or '?' => 5, '，' or '、' or '；' or '：' or ',' => 3, _ => TextWrap.Size(c) };

    private void Typed()
    {
        (_idle, _typed) = (0, 0);
        if (_next < story.Script.Steps.Count && story.Script.Steps[_next] is Choose c) Offer(c);
    }

    private void Offer(Choose c) { _question = _next; _seen.Add(_next++); (Choice, Selected) = (c, 0); }

    /// <summary>Carry on until something takes time.</summary>
    private void Run()
    {
        for (int spent = 0; ; spent++)
        {
            if (spent > 10000) throw new StoryException($"{story.Id}/script.txt: line {At}: goes round and round without anything happening");
            if (_next == _rushTo) _rushTo = -1;
            if (_next >= story.Script.Steps.Count) { Finished = true; return; }
            var step = story.Script.Steps[_next];
            if (_rushTo >= 0)
            {
                bool said = true;
                switch (step)
                {
                    case Say s: Log.Add((s.Speaker, s.Text)); _history.Add(new(_next)); _seen.Add(_next++); break;
                    case Direct d: _seen.Add(_next++); if (Skim(d)) return; break;
                    case Choose q:
                        int option = _picks.Dequeue(); var (text, label) = q.Options[option];
                        Log.Add((null, "▶ " + text)); _history.Add(new(_next, option)); _seen.Add(_next++);
                        if (label != null) _next = story.Script.Labels[label];
                        break;
                    default: said = false; break;
                }
                if (said) continue;
            }
            if (step is Choose c) { Mark(_next); Offer(c); return; }
            _seen.Add(_next++);
            switch (step)
            {
                case Say s:
                    (Line, Shown, _typed, _heard) = (s, 0, 0, false);
                    Log.Add((s.Speaker, s.Text));
                    Mark(_next - 1);
                    _history.Add(new(_next - 1));
                    // Written at the speed it is spoken, ending a little before the voice.
                    float seconds = stage.Speak(_number[s.Line]);
                    _pace = seconds > 0 ? Math.Clamp(s.Text.Sum(Weight) / (seconds * .9f), 1.5f, 60) : LettersPerSecond;
                    return;
                case Goto g: _next = story.Script.Labels[g.Label]; break;
                case Assign a: _counters[a.Name] = a.Value + (a.Add ? _counters.GetValueOrDefault(a.Name) : 0); break;
                case If f:
                    if (f.Holds(_counters.GetValueOrDefault(f.Name))) _next = story.Script.Labels[f.Label];
                    break;
                case Direct d: if (Do(d)) return; break;
            }
        }
    }

    /// <summary>True when the script must wait.</summary>
    private bool Do(Direct d)
    {
        string first = d.Args.Length > 0 ? d.Args[0] : "";
        switch (d.Name)
        {
            case "end": Finished = true; return true;
            case "scene": _scene = first; stage.Load(story.Scenes[first]); return true;
            case "title": (Title, TitleAge) = (first, 0); return true;
            case "weather": stage.SetWeather(Enum.Parse<WeatherMode>(first, true)); break;
            case "rain": stage.SetRain(d.Number(0)); break;
            case "seat":
                stage.Sit(first);
                _until = () => !stage.Moving;
                return true;
            case "look": stage.Look(d.Number(0), d.Number(1), d.Number(2, 1.2f)); break;
            case "camera": stage.Camera(first, first == "street" ? [d.Number(1), d.Number(2), d.Number(3)] : []); break;
            case "preset": stage.Hold(first == "auto" ? null : first); break;
            case "bus":
                stage.Ride.Paused = first == "hold";
                if (first == "go") stage.Ride.Leave();
                break;
            case "riders": stage.Show(Enum.Parse<Riders>(first, true)); break;
            case "vanish": stage.Vanish(first); break;
            case "have": stage.Have(first, d.Args.Length > 1 ? d.Args[1] : ""); break;
            case "lose": stage.Lose(first); break;
            case "fade":
                _wait = d.Number(1, DefaultFade);
                stage.Fade(first == "in", _wait);
                return true;
            case "wait" when first == "drive": _until = () => stage.Ride.Phase is RidePhase.Driving or RidePhase.AtSignal; return true;
            case "wait" when first == "at": { float at = d.Number(1); _until = () => stage.Ride.S >= at; return true; }
            case "wait" when first == "stop":
                int stop = Script.StopIndex(stage.Scene.Route, d.Args[1]);
                if (stop < 0) throw new StoryException($"{story.Id}/script.txt: line {d.Line}: no stop {d.Args[1]} on this scene's route");
                _until = () => stage.Ride.NextStop > stop || stage.Ride.NextStop == stop && stage.Ride.Phase == RidePhase.DoorsOpen;
                return true;
            case "wait": _wait = d.Number(0); return true;
        }
        return false;
    }
}

/// <summary>Plays a story through many times without a window, taking different choices, to find what cannot be built, never ends or is never reached.</summary>
public static class StoryCheck
{
    private sealed class DryStage : IStage
    {
        private readonly Dictionary<Scene, float> _signals = [];
        public bool Loading => false;
        public Ride Ride { get; private set; } = new(Route.Default);
        public Scene Scene { get; private set; } = new();
        public void Load(Scene s)
        {
            if (!_signals.TryGetValue(s, out float offset)) _signals[s] = offset = s.Build().SignalOffset;
            (Scene, Ride) = (s, new(s.Route, offset) { WaitAtEnd = true });
            if (s.At is { } at) Ride.Start(at);
        }
        public void SetWeather(WeatherMode mode) { }
        public void SetRain(float strength) { }
        public void Sit(string seat) { }
        public void Look(float right, float up, float seconds) { }
        public void Camera(string kind, float[] at) { }
        public void Hold(string? preset) { }
        public void Fade(bool visible, float seconds) { }
    }

    /// <param name="Seconds">Shortest and longest play, reading at the automatic pace.</param>
    public sealed record Result(List<string> Problems, List<string> Notes, (float Min, float Max) Seconds);

    public static Result Run(Story story, int plays = 40)
    {
        const float Step = .1f, Longest = 3600;
        var (problems, notes) = (new List<string>(), new List<string>());
        foreach (var (name, scene) in story.Scenes) problems.AddRange(LayoutCheck.Run(scene.Build()).Select(e => $"scene {name}: {e}"));
        var stage = new DryStage();
        var seen = new HashSet<int>();
        float min = float.MaxValue, max = 0;
        for (int i = 0; i < plays; i++)
        {
            var r = new Rand((ulong)i);
            var p = new StoryPlayer(story, stage) { Auto = true };
            float t = 0;
            try
            {
                for (; !p.Finished && t < Longest; t += Step)
                {
                    p.Update(Step);
                    stage.Ride.Update(Step);
                    if (p.Choice != null) p.Pick(r.Int(0, p.Choice.Options.Count - 1));
                }
            }
            catch (StoryException e) { problems.Add(e.Message); break; }
            seen.UnionWith(p.Seen);
            if (!p.Finished) { problems.Add($"script.txt: line {p.At}: still waiting after an hour{(stage.Ride.Paused ? "; the bus is on @bus hold" : "")}"); break; }
            (min, max) = (Math.Min(min, t), Math.Max(max, t));
        }
        var missed = story.Script.Steps.Where((s, i) => !seen.Contains(i)).Select(s => s.Line).ToList();
        if (missed.Count > 0 && problems.Count == 0) notes.Add($"script.txt: never reached in {plays} plays: line {string.Join(", ", missed)}");
        return new(problems, notes, (min, max));
    }
}
