using NightBus.Core;

namespace NightBus.Game;

/// <summary>Saves by itself: a story at every line and every choice, a free ride every few seconds. docs/saves.md describes the files.</summary>
public sealed partial class NightBusGame
{
    private const float RideEvery = 5;

    private SaveFolder? _saves;                 // null without a window
    private Bookmark? _mark;                    // a place reached in the story and not yet written down
    private List<Ending> _endings = [];
    private float _sinceKept;
    private string _chapter = "";
    private readonly HashSet<string> _complained = [];

    private void Complain(string s) { if (_complained.Add(s)) Console.Error.WriteLine(s); }

    void IStage.Mark(Bookmark mark) => _mark = mark;

    private StageState Stage()
    {
        const float Deg = 180 / MathF.PI;
        return new()
        {
            Seat = _seat.Id, Weather = _weather.Mode, Rain = _weather.Fixed, Preset = _hold, Outside = _outside, Street = _eye,
            LookRight = MathF.Round((_turn?.ToYaw ?? _yaw) * Deg, 1), LookUp = MathF.Round((_turn?.ToPitch ?? _pitch) * Deg, 1), Dark = _shownTo < .5f,
            Riders = _riders == Riders.All ? null : _riders, Vanished = _vanished.Count == 0 ? null : [.. _vanished], Bag = _bag.Extra is { Count: > 0 } extra ? extra : null,
        };
    }

    /// <summary>Called every frame of a ride or story.</summary>
    private void KeepNow(float dt)
    {
        if (_saves == null || _loader != null || _atTitle) return;
        if (_story != null)
        {
            if (_mark == null || _story.Finished) return;
            _saves.Store(new() { Saved = DateTimeOffset.Now, Story = _story.Story.Id, Progress = StoryProgress.From(_story.Story, _mark), Stage = Stage(), Ride = _ride.State, Endings = _endings }, Complain);
            _mark = null;
        }
        else if ((_sinceKept += dt) >= RideEvery) KeepRide();
    }

    /// <summary>A ride made for a picture or a test, on a line of its own, is not kept.</summary>
    private void KeepRide()
    {
        _sinceKept = 0;
        if (_saves == null || _loader != null || _street == null || _story != null || _atTitle || _o.Direct || _ride.Ended > 0 || _ride.Waiting != null) return;
        _saves.Store(new() { Saved = DateTimeOffset.Now, Seed = _seed, Stage = Stage(), Ride = _ride.State }, Complain);
    }

    private void KeepEnding()
    {
        if (_saves == null || _story == null) return;
        var choices = StoryProgress.From(_story.Story, new("", 0, _story.Counters, _story.History)).Choices.ToList();
        _endings = [.. _endings, new(DateTimeOffset.Now, choices)];
        _saves.Store(new() { Saved = DateTimeOffset.Now, Story = _story.Story.Id, Endings = _endings }, Complain);
        _mark = null;
    }

    /// <summary>The street is there; now the bus, the weather and the player.</summary>
    private void PutBack(Save s)
    {
        var g = s.Stage!;
        _ride.Restore(s.Ride!);
        _cars.CatchUp(_ride.S, _ride.Speed);
        _weather.Mode = g.Weather;
        _weather.Fixed = g.Rain is { } r ? Math.Clamp(r, 0, 1) : null;
        _weather.Settle();
        if (_seats.Find(x => x.Id == g.Seat && !x.Occupied) is { } seat) (_seat, _walk) = (seat, null);
        LeaveFoot();
        _riders = g.Riders ?? Riders.All;
        _vanished.UnionWith(g.Vanished ?? []);
        foreach (var (thing, page) in g.Bag ?? []) _bag.Have(thing, page);
        _hold = g.Preset != null && _presets.ContainsKey(g.Preset) ? g.Preset : null;
        const float Rad = MathF.PI / 180;
        (_outside, _eye, _yaw, _pitch) = (g.Outside, g.Street, g.LookRight * Rad, Math.Clamp(g.LookUp, -69, 69) * Rad);
        // Come up from black, whatever the picture was doing.
        (_shown, _shownTo, _shownRate) = (0, g.Dark ? 0 : 1, 1 / StoryPlayer.DefaultFade);
    }

    private void GoOn(Save s)
    {
        if (s.Story != null) { Tell(s.Story, s); return; }
        (_story, _page, _atTitle) = (null, Page.None, false);
        if (_street != null && _seed == s.Seed && _scene.Roam)
        {
            (_lane, _ride) = (_home, NewRide());        // the street behind the menu is the one
            PutBack(s);
            _focused = false;
            return;
        }
        Open(Free(s.Seed!.Value, s.Stage!.Weather, s.Stage.Rain, _seats.Exists(x => x.Id == s.Stage.Seat && !x.Occupied) ? s.Stage.Seat : _o.Seat), s);
    }

    // ---- what the menus say about it ----

    // Read once for every page shown rather than for every frame.
    private readonly Dictionary<string, Save?> _keptNow = [];
    private Save? Look(string name) { if (!_keptNow.TryGetValue(name, out var s)) _keptNow[name] = s = _saves?.Load(name, Complain); return s; }
    private Save? Kept(string story) => Look("story-" + story);

    private Save? Latest() => _stories.Where(s => s.Story != null).Select(s => Kept(s.Id)).Append(Look(SaveFolder.RideName)).Where(s => s is { CanGoOn: true }).OrderByDescending(s => s!.Saved).FirstOrDefault();

    private string Title(string story) => _stories.Find(s => s.Id == story).Story is { } s ? _settings.English && s.English is { } e ? e.Title : s.Title : story;

    private string? Mark(string story) => Kept(story) is not { } s ? null : s.CanGoOn ? L("進行中", "Begun") : s.Endings.Count > 0 ? L($"看完 {s.Endings.Count} 次", s.Endings.Count == 1 ? "Finished" : $"Finished ×{s.Endings.Count}") : null;

    /// <summary>Which story, where the bus is, and when that was.</summary>
    private string About(Save s)
    {
        var route = s.Seed is { } seed ? Way(seed) : Route.Default;
        if (s.Story != null && _stories.Find(x => x.Id == s.Story).Story is { } story && story.Scenes.TryGetValue(s.Progress!.Scene, out var scene)) route = scene.Route;
        var stop = route.Stops[Math.Clamp(s.Ride!.NextStop, 0, route.Stops.Count - 1)];
        string name = L(stop.Name, stop.English), place = s.Ride.Phase == RidePhase.DoorsOpen ? name : L("往 ", "On the way to ") + name;
        var t = s.Saved.ToLocalTime();
        return $"{(s.Story == null ? L("自由乘車", "Free ride") : Title(s.Story))}　{place}　" + L($"{t.Month}月{t.Day}日 {t:HH:mm}", t.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }

    private List<Row> ChapterRows()
    {
        var s = Kept(_chapter);
        string id = _chapter, taken = "";
        if (s?.Progress is { } p && _stories.Find(x => x.Id == id).Story is { } story)
        {
            // In the language of the menu, as long as the script is still the one that was played.
            taken = string.Join(L("、", ", "), p.Choices.Select(c => c.Text));
            if (taken != "" && !_settings.English) taken = $"你選過：{taken}";
            else taken = "";
        }
        return
        [
            .. s is { CanGoOn: true } ? (Row[])[new(L("繼續", "Continue"), About(s) + (taken == "" ? "" : "。" + taken), () => GoOn(s))] : [],
            new(L("從頭開始", "From the beginning"), L("現在的進度會被新的取代", "Replaces the progress you have now"), () => Tell(id)),
            new(L("返回", "Back"), "", Leave),
        ];
    }
}
