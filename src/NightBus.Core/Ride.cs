namespace NightBus.Core;

public enum RidePhase { Driving, AtSignal, DoorsOpen, Ended }

/// <summary>
/// Drives the bus: calls at every stop with the doors opening and closing, obeys the signals, goes slower in
/// narrow streets. S is the middle of the bus.
/// </summary>
public sealed class Ride(Route route, float signalOffset = 0)
{
    public const float FadeSeconds = 2.5f, DwellSeconds = 16, FirstDwellSeconds = 9, DoorSeconds = 1.6f;
    /// <summary>The front bumper waits this far short of the stop line.</summary>
    public const float LineGap = 1.0f, HalfLength = 6.05f;
    private const float Accel = 0.9f, Brake = 1.1f, HardestBrake = 2.6f;

    public float S { get; private set; } = route.Stops[0].S;
    public float Speed { get; private set; }
    public float Clock { get; private set; }
    public bool Paused { get; set; }
    /// <summary>Stand at the last stop with the doors open instead of fading out.</summary>
    public bool WaitAtEnd { get; set; }
    public float Ended { get; private set; }
    public RidePhase Phase { get; private set; } = RidePhase.DoorsOpen;
    /// <summary>0 shut, 1 fully open.</summary>
    public float Doors { get; private set; } = 1;
    /// <summary>The stop being served or approached next.</summary>
    public int NextStop { get; private set; }

    private float _dwell = DwellSeconds - FirstDwellSeconds;
    private bool _committed;
    private float _signal;

    public float SignalPhase => Signals.Phase(Clock, signalOffset);
    public float Fade => Math.Clamp(Clock / FadeSeconds, 0, 1) * Math.Clamp(1 - Ended / FadeSeconds, 0, 1);

    public float CruiseAt(float s) => 6.6f - 1.2f * route.WalledBlend(s);

    /// <summary>Jump to a point already at cruising speed, for screenshots and clips.</summary>
    public void Start(float s)
    {
        S = Math.Clamp(s, route.Stops[0].S, route.Stops[^1].S);
        NextStop = route.Stops.TakeWhile(b => b.S < S - .01f).Count();
        bool here = Math.Abs(route.Stops[NextStop].S - S) < .5f;
        (Phase, Doors, Speed) = here ? (RidePhase.DoorsOpen, 1, 0) : (RidePhase.Driving, 0, CruiseAt(S));
        (_dwell, _committed, Ended) = (DoorSeconds, false, 0);
        Clock = Math.Max(Clock, FadeSeconds);
    }

    public RideState State => new(S, Speed, Clock, Phase, NextStop, Doors, _dwell, Paused, _committed);

    /// <summary>Go on from a saved moment. A state that no longer fits the route is moved to the nearest place that does.</summary>
    public void Restore(RideState r)
    {
        static float Real(float x, float lo, float hi) => float.IsFinite(x) ? Math.Clamp(x, lo, hi) : lo;
        S = Real(r.S, route.Stops[0].S, route.Stops[^1].S);
        NextStop = Math.Clamp(r.NextStop, 0, route.Stops.Count - 1);
        Clock = Real(r.Clock, FadeSeconds, 1e6f);
        bool here = Math.Abs(route.Stops[NextStop].S - S) < .5f;
        if (r.Phase == RidePhase.DoorsOpen && here) (S, Speed, Phase, Doors, _dwell) = (route.Stops[NextStop].S, 0, RidePhase.DoorsOpen, Real(r.Doors, 0, 1), Real(r.Dwell, 0, DwellSeconds));
        else
        {
            while (NextStop < route.Stops.Count - 1 && route.Stops[NextStop].S <= S) NextStop++;
            while (NextStop > 1 && route.Stops[NextStop - 1].S > S) NextStop--;
            NextStop = Math.Max(1, NextStop);
            (Speed, Phase, Doors) = (Real(r.Speed, 0, 8), RidePhase.Driving, 0);
        }
        (Paused, _committed, Ended) = (r.Paused, r.Committed, 0);
        _signal = route.Junctions.FirstOrDefault(x => x.Signals && x.StopLine - LineGap - HalfLength > S - .3f).S;
    }

    /// <summary>Stop waiting for passengers: shut the doors now and pull out.</summary>
    public void Leave() { if (Phase == RidePhase.DoorsOpen) _dwell = Math.Max(_dwell, DwellSeconds - DoorSeconds - .5f); }

    /// <summary>Put the traffic lights at a given point of their cycle.</summary>
    public void SetSignal(float phase) => Clock = Signals.Cycle + Signals.Phase(phase, -signalOffset);

    public void Update(float dt)
    {
        Clock += dt;
        if (Phase == RidePhase.Ended) { Ended += dt; return; }
        if (Phase == RidePhase.DoorsOpen)
        {
            bool last = NextStop == route.Stops.Count - 1;
            if ((Paused || last && WaitAtEnd) && _dwell > DoorSeconds) return;
            _dwell += dt;
            Doors = Math.Clamp(Math.Min(_dwell, DwellSeconds - _dwell) / DoorSeconds, 0, 1);
            if (_dwell < DwellSeconds) return;
            if (last) { Phase = RidePhase.Ended; return; }
            NextStop++;
            Phase = RidePhase.Driving;
            return;
        }

        float stop = route.Stops[NextStop].S;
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
        if (Paused) target = 0;
        Speed += Math.Clamp(target - Speed, -HardestBrake * dt, Accel * dt);
        S += Speed * dt;
        Phase = held && Speed < .05f ? RidePhase.AtSignal : RidePhase.Driving;
        if (stop - S > .005f || Paused) return;
        S = stop; Speed = 0; _dwell = 0;
        Phase = RidePhase.DoorsOpen;
    }

    /// <summary>Speed from which a gentle brake stops in the distance left, with a slow creep over the last metre.</summary>
    private static float Approach(float left) => left <= .004f ? 0 : MathF.Sqrt(2 * Brake * left) * Math.Min(1, .35f + left * .3f);
}
