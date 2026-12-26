using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>The buses at the terminus. One leaves on the free ride, the others each lead into a story.</summary>
public sealed partial class NightBusGame
{
    private readonly List<Departure> _depot = [];
    private int _lane, _home;               // where the bus being drawn from inside stands, and where that of this scene belongs
    private bool _hub;                      // arrive by the board rather than by the bus of the free ride
    private Departure? _boarding;           // the bus the player is getting on
    private string? _boarded;               // a story about to begin
    private float _boardedIn;
    private ulong _city;                    // seed of the last free ride: its bus stands there during the stories too

    private Ride NewRide()
    {
        // Only on a free ride: a story has its own plans for a stop.
        (_transfer, _changing, _gettingOff, _toldToChange) = (_story == null ? Transfer.On(_scene.Route) : null, false, false, false);
        return Fresh();
    }
    private Ride Fresh() => new(_scene.Route, _layout.SignalOffset, Terminus.Stop(_lane)) { Transfers = _transfer != null, Brisk = _story == null, Clock = _ride.Waiting != null || _stroll != null ? _ride.Clock : 0 };

    /// <summary>Stories take the bays from A on, in the order of their folders; the last bay belongs to the free ride. The rest are on the board.</summary>
    private void FillDepot()
    {
        if (_story == null) _city = _scene.Seed;
        _depot.Clear();
        int lane = Terminus.Bays - 1;
        foreach (var (id, story) in _stories)
        {
            if (story == null || lane < 1) continue;
            var first = story.Scenes[((Direct)story.Original.Steps[0]).Args[0]].Route;
            _depot.Add(new(lane--, first.Number, first.Destination, first.Stops[^1].English, story.Livery, id));
        }
        var free = _story == null ? _scene.Route : Way(_city);
        _depot.Add(new(0, free.Number, free.Destination, free.Stops[^1].English, Livery.Red));
        _home = _story == null ? 0 : _depot.Find(d => d.Story == _story.Story.Id)?.Lane ?? 0;
    }

    private string About(Departure bus) => bus.Story is { } id ? Title(id) : L("自由乘車", "Free ride");

    /// <summary>Lanes with a bus in them: the departures, and in the next bay one that stays the night.</summary>
    private List<int> Buses()
    {
        var lanes = _depot.Select(d => d.Lane).ToList();
        int spare = Enumerable.Range(1, Terminus.Bays - 1).Reverse().FirstOrDefault(i => !lanes.Contains(i));
        if (spare > 0) lanes.Add(spare);
        return lanes;
    }

    private Livery LiveryOf(int lane) => _depot.Find(d => d.Lane == lane)?.Livery ?? Livery.Yellow;

    private Vector3 InLane(int lane) => new(Terminus.X(lane), 0, Terminus.Stop(lane));

    private void ParkBuses()
    {
        if (_ride.S > 190) return;
        var f = _layout.Path.At(0);
        foreach (int lane in Buses())
            if (lane != _lane)
            {
                bool runs = _depot.Exists(d => d.Lane == lane);
                _traffic.Add(new("bus", new(f.At(Terminus.X(lane), 0, Terminus.Stop(lane)), f.Right, Vector3.UnitY, f.Forward, Terminus.Stop(lane), 0), runs ? Current.CabinLight : .02f, Livery: LiveryOf(lane), Blind: runs ? $"dest_{lane}" : "dest_none"));
            }
    }

    /// <summary>Make the bus in this lane the one with an inside.</summary>
    private void Drive(int lane)
    {
        if (lane == _lane) return;
        _lane = lane;
        _ride = NewRide();
        _ride.WaitForPlayer();
    }

    /// <summary>To the terminus on foot, to choose a bus.</summary>
    private void ToTerminus()
    {
        _hub = true;
        if (_atTitle) { _starting = float.Epsilon; return; }
        KeepRide();
        _sound.Hush();
        _trail.Clear();
        bool here = _story == null && _scene.Roam && _scene.At == null;
        LeaveFoot();
        (_story, _page, _walk, _log, _panel, _hold, _outside, _eye, _turn, _shown, _shownTo) = (null, Page.None, null, false, false, _o.Preset, false, null, null, 1, 1);
        if (here) StartOnPlatform(); else Open(Free(_city, _o.Weather, _o.Rain, _o.Seat));
    }

    /// <summary>A story that has been begun asks whether to go on; otherwise straight in.</summary>
    private void Choose(string story, Action begin)
    {
        _keptNow.Clear();
        if (Kept(story) is { CanGoOn: true }) { _chapter = story; Into(Page.Chapter); }
        else begin();
    }

    /// <summary>The player stands in the bus of a story: a moment of darkness, and it begins.</summary>
    private void TakeStory(string id)
    {
        LeaveFoot();
        (_walk, _boarding, _boarded, _boardedIn) = (null, null, id, .5f);
        (_shownTo, _shownRate) = (0, 2.2f);
    }
}
