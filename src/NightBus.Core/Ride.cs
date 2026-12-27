namespace NightBus.Core;

public enum RidePhase { Driving, AtSignal, DoorsOpen, Ended }

/// <summary>
/// Drives the bus: calls at every stop with the doors opening and closing, obeys the signals, goes slower in
/// narrow streets. S is the middle of the bus. It starts where its lane of the terminus has it stand.
/// </summary>
public sealed class Ride(Route route, float signalOffset = 0, float from = Route.TerminusStop)
{
    public const float FadeSeconds = 2.5f, DwellSeconds = 16, FirstDwellSeconds = 9, DoorSeconds = 1.6f;
    /// <summary>The front bumper waits this far short of the stop line.</summary>
    public const float LineGap = 1.0f, HalfLength = 6.05f;
    private const float Accel = 0.9f, Brake = 1.1f, HardestBrake = 2.6f;

    private readonly float _from = from;
    public float S { get; private set; } = from;
    public float Speed { get; private set; }
    public float Clock { get; set; }
    public bool Paused { get; set; }
    /// <summary>Stand at the last stop with the doors open instead of fading out.</summary>
    public bool WaitAtEnd { get; set; }
    /// <summary>Another bus stands at the interchange; this one stops behind it. See <see cref="Transfer"/>.</summary>
    public bool Transfers { get; init; }
    private readonly int _change = Transfer.StopOf(route);
    private bool _movedUp;
    /// <summary>At the interchange, behind the other bus.</summary>
    public bool AtTransfer => Transfers && Phase == RidePhase.DoorsOpen && NextStop == _change && !_movedUp;
    /// <summary>At small stops the doors open and shut and that is all: nobody gets on or off yet. Stories need the time for their words.</summary>
    public bool Brisk { get; init; }
    /// <summary>Doors open, a glance in the mirror, doors shut.</summary>
    public const float BriefSeconds = 2 * DoorSeconds + 1.2f;
    private float Stay => AtTransfer ? Transfer.StaySeconds : Brisk && NextStop > 0 && NextStop != _change && NextStop < route.Stops.Count - 1 && !route.Stops[NextStop].Major ? BriefSeconds : DwellSeconds;
    /// <summary>Seconds until the doors are shut.</summary>
    public float StaysFor => Phase == RidePhase.DoorsOpen ? Stay - _dwell : 0;

    /// <summary>The player has changed: this is the bus in front from now on, and it waits.</summary>
    public void MoveUp() { if (!AtTransfer) return; (_movedUp, Speed, Doors) = (true, 0, 1); S = Halt(NextStop); Waiting = true; }
    public float Ended { get; private set; }
    /// <summary>At the terminus the driver waits for the player: false with the doors shut, true with them open. Null lets the bus go.</summary>
    public bool? Waiting
    {
        get;
        set
        {
            if (field != null && value == null) _dwell = Stay - DoorSeconds - 1.2f;
            field = value;
        }
    }
    public RidePhase Phase { get; private set; } = RidePhase.DoorsOpen;
    /// <summary>0 shut, 1 fully open.</summary>
    public float Doors { get; private set; } = 1;
    /// <summary>The stop being served or approached next.</summary>
    public int NextStop { get; private set; }

    private float _dwell = DwellSeconds - FirstDwellSeconds;
    private bool _committed;
    private int _happening;             // the next one ahead
    private float _held;

    /// <summary>What is going on ahead, and for how many seconds. Null while the road is clear.</summary>
    public (Happening What, float Seconds)? Now { get; private set; }
    /// <summary>The one just got past, still to be seen for a while.</summary>
    public (Happening What, float Seconds)? Past { get; private set; }
    /// <summary>People take this long to get over, a stalled engine that long to start.</summary>
    public const float CrossingSeconds = 5.6f, StalledSeconds = 9;
    private float _signal;
    /// <summary>What the traffic ahead leaves of speed, see Traffic.Allows.</summary>
    public float Room { get; set; } = float.MaxValue;

    public float SignalPhase => Signals.Phase(Clock, signalOffset);
    public float Fade => Math.Clamp(Clock / FadeSeconds, 0, 1) * Math.Clamp(1 - Ended / FadeSeconds, 0, 1);

    /// <summary>Walking pace round a corner: a bus of twelve metres needs the whole crossroads.</summary>
    public const float TurnSpeed = 3.4f;

    public float CruiseAt(float s)
    {
        float v = 6.6f - 1.2f * route.WalledBlend(s);
        if (route.Highway is { } way)
        {
            // Bear left into a roundabout at little more than walking pace, and pick up speed once back in line.
            float ring = float.MaxValue;
            foreach (var (round, from) in ((bool, float)[])[(way.RoundFrom, way.From), (way.RoundTo, way.To - Roundabout.Span)])
                if (round && s < from + Roundabout.Span - 1) ring = Math.Min(ring, s > from + 1 ? Roundabout.Speed : MathF.Sqrt(Roundabout.Speed * Roundabout.Speed + 2 * .7f * (from + 1 - s)));
            if (way.Has(s)) return Math.Min(way.Speed(s, v), ring);
            v = Math.Min(v, ring);
        }
        // Slow before the front wheels start to turn, and faster again once the rear ones are straight.
        foreach (var h in route.Happenings)
            if (h.Kind == HappeningKind.Works && s < h.S + h.Half + HalfLength)
            {
                float left = h.S - h.Half - HalfLength - s;
                v = Math.Min(v, left <= 0 ? 2.4f : MathF.Sqrt(2.4f * 2.4f + 2 * .7f * left));
                break;
            }
        foreach (var j in route.Junctions)
            if (j.Turn != Turn.None && s < j.S + Junction.ArcHalf + HalfLength * .6f)
            {
                float left = j.S - Junction.ArcHalf - HalfLength * .6f - s;
                v = Math.Min(v, left <= 0 ? TurnSpeed : MathF.Sqrt(TurnSpeed * TurnSpeed + 2 * .8f * left));
                break;
            }
        return v;
    }

    /// <summary>Stand at the terminus with the doors shut until somebody comes.</summary>
    public void WaitForPlayer() => (Waiting, Doors) = (false, 0);

    /// <summary>Jump to a point already at cruising speed, for screenshots and clips.</summary>
    public void Start(float s)
    {
        Waiting = null;
        _movedUp = false;
        S = Math.Clamp(s, _from, route.Stops[^1].S);
        NextStop = S <= _from + .01f ? 0 : Math.Max(1, Enumerable.Range(0, route.Stops.Count).TakeWhile(i => Halt(i) < S - .01f).Count());
        bool here = Math.Abs(Halt(NextStop) - S) < .5f;
        (Phase, Doors, Speed) = here ? (RidePhase.DoorsOpen, 1, 0) : (RidePhase.Driving, 0, CruiseAt(S));
        (_dwell, _committed, Ended) = (DoorSeconds, false, 0);
        (_happening, _held, Now, Past) = (0, 0, null, null);
        Clock = Math.Max(Clock, FadeSeconds);
    }

    private float Halt(int stop) => stop == 0 ? _from : route.Stops[stop].S - (Transfers && stop == _change && !_movedUp ? Transfer.Behind : 0);

    public RideState State => new(S, Speed, Clock, Phase, NextStop, Doors, _dwell, Paused, _committed);

    /// <summary>Go on from a saved moment. A state that no longer fits the route is moved to the nearest place that does.</summary>
    public void Restore(RideState r)
    {
        static float Real(float x, float lo, float hi) => float.IsFinite(x) ? Math.Clamp(x, lo, hi) : lo;
        Waiting = null;
        _movedUp = false;
        S = Real(r.S, _from, route.Stops[^1].S);
        NextStop = Math.Clamp(r.NextStop, 0, route.Stops.Count - 1);
        Clock = Real(r.Clock, FadeSeconds, 1e6f);
        bool here = Math.Abs(Halt(NextStop) - S) < .5f;
        if (r.Phase == RidePhase.DoorsOpen && here) (S, Speed, Phase, Doors, _dwell) = (Halt(NextStop), 0, RidePhase.DoorsOpen, Real(r.Doors, 0, 1), Real(r.Dwell, 0, Transfer.StaySeconds));
        else
        {
            while (NextStop < route.Stops.Count - 1 && Halt(NextStop) <= S) NextStop++;
            while (NextStop > 1 && Halt(NextStop - 1) > S) NextStop--;
            NextStop = Math.Max(1, NextStop);
            (Speed, Phase, Doors) = (Real(r.Speed, 0, Highway.Limit), RidePhase.Driving, 0);
        }
        (Paused, _committed, Ended) = (r.Paused, r.Committed, 0);
        (_happening, _held, Now, Past) = (0, 0, null, null);
        _signal = route.Junctions.FirstOrDefault(x => x.Signals && x.StopLine - LineGap - HalfLength > S - .3f).S;
    }

    /// <summary>Stop waiting for passengers: shut the doors now and pull out.</summary>
    public void Leave() { if (Phase == RidePhase.DoorsOpen) _dwell = Math.Max(_dwell, Stay - DoorSeconds - .5f); }

    /// <summary>Put the traffic lights at a given point of their cycle.</summary>
    public void SetSignal(float phase) => Clock = Signals.Cycle + Signals.Phase(phase, -signalOffset);

    public void Update(float dt)
    {
        Clock += dt;
        if (Phase == RidePhase.Ended) { Ended += dt; return; }
        if (Phase == RidePhase.DoorsOpen)
        {
            if (Waiting is { } open) { Doors = Math.Clamp(Doors + (open ? dt : -dt) / DoorSeconds, 0, 1); return; }
            bool last = NextStop == route.Stops.Count - 1;
            if ((Paused || last && WaitAtEnd) && _dwell > DoorSeconds) return;
            _dwell += dt;
            Doors = Math.Clamp(Math.Min(_dwell, Stay - _dwell) / DoorSeconds, 0, 1);
            if (_dwell < Stay) return;
            if (last) { Phase = RidePhase.Ended; return; }
            NextStop++;
            Phase = RidePhase.Driving;
            return;
        }

        float stop = Halt(NextStop);
        float target = Math.Min(CruiseAt(S), Approach(stop - S));
        bool held = false;
        var j = route.Junctions.FirstOrDefault(x => x.Signals && x.StopLine - LineGap - HalfLength > S - .3f);
        // Carrying on through one amber says nothing about the next set of lights.
        if (j.S != _signal) (_signal, _committed) = (j.S, false);
        if (j.Signals)
        {
            float left = j.StopLine - LineGap - HalfLength - S;
            if (left < 40)
            {
                bool go = Signals.MainMayGo(SignalPhase);
                // Too close to stop comfortably when it turns amber: carry on through.
                if (!go && !_committed && Speed * Speed / (2 * Math.Max(left, .05f)) > HardestBrake && SignalPhase < Signals.MainGreen + Signals.Amber) _committed = true;
                if (!go && !_committed) { held = true; target = Math.Min(target, Approach(left)); }
            }
        }
        target = Math.Min(Math.Min(target, Ahead(dt)), Room);
        if (Paused) target = 0;
        Speed += Math.Clamp(target - Speed, -HardestBrake * dt, Accel * dt);
        S += Speed * dt;
        Phase = held && Speed < .05f ? RidePhase.AtSignal : RidePhase.Driving;
        if (stop - S > .005f || Paused) return;
        S = stop; Speed = 0; _dwell = 0;
        Phase = RidePhase.DoorsOpen;
    }

    /// <summary>Brakes for whoever is in the way and waits until they are gone.</summary>
    private float Ahead(float dt)
    {
        while (_happening < route.Happenings.Count && route.Happenings[_happening] is var p && (p.Kind is HappeningKind.Works or HappeningKind.Dark || p.S - 2 < S)) { if (_held > 0) Past = (p, _held); _happening++; _held = 0; }
        if (Past is var (was, since)) Past = since < StalledSeconds + 22 ? (was, since + dt) : null;
        if (_happening >= route.Happenings.Count) { Now = null; return float.MaxValue; }
        var h = route.Happenings[_happening];
        float left = h.S - HalfLength - (h.Kind == HappeningKind.Taxi ? 6.5f : 4.5f) - S;
        // The people step off the kerb when the bus is near enough to matter; the taxi has been standing there all along.
        bool begun = _held > 0 || (h.Kind == HappeningKind.Crossing ? left < 15 : left < 1 && Speed < .3f);
        if (begun && !Paused) _held += dt;
        Now = left < 90 ? (h, _held) : null;
        if (_held > (h.Kind == HappeningKind.Crossing ? CrossingSeconds : StalledSeconds)) return float.MaxValue;
        return left < 45 && (begun || h.Kind == HappeningKind.Taxi) ? Approach(left) : float.MaxValue;
    }

    /// <summary>Speed from which a gentle brake stops in the distance left, with a slow creep over the last metre.</summary>
    private static float Approach(float left) => left <= .004f ? 0 : MathF.Sqrt(2 * Brake * left) * Math.Min(1, .35f + left * .3f);
}
