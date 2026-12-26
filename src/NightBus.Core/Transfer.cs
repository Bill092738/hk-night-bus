namespace NightBus.Core;

/// <summary>
/// Changing at an interchange. A bus of the same number stands at the head of the platform. The one the player sits in stops
/// some way behind it. Whoever stays seated sees the other one leave first and follows; whoever gets off sees their own pull
/// out, pass the one in front and drive away, and goes on with that one.
/// </summary>
public sealed class Transfer
{
    /// <summary>Metres between the middles of the two: enough to steer round the one in front.</summary>
    public const float Behind = 22;
    /// <summary>How long the bus stands there, time enough to make up one's mind.</summary>
    public const float StaySeconds = 28;
    public const float Length = 12.1f, Axle = 3.6f;
    /// <summary>How far to the right it passes, and where, from the middle of the bus in front, it begins and ends to steer.</summary>
    public const float Aside = 3.5f, OutFrom = -Behind + 4, OutTo = -9.5f, InFrom = 11.5f, InTo = 34;
    private const float Accel = .9f, Rest = 2.6f;

    /// <summary>Another bus on the way of this one. S is its middle.</summary>
    public readonly record struct Other(float S, float Speed, float Doors, bool Passing);

    private readonly Route _route;
    private readonly int _stop;
    private float _wait;
    private bool _begun, _leaving;

    public float At => _route.Stops[_stop].S;
    /// <summary>The one in front; null once it is the player's own or out of sight.</summary>
    public Other? Front { get; private set; }
    /// <summary>The one the player came with.</summary>
    public Other? Left { get; private set; }

    private Transfer(Route route, int stop) => (_route, _stop) = (route, stop);
    public static int StopOf(Route route) => route.Highway is { HasInterchange: true } h ? route.Stops.ToList().FindIndex(b => b.S == h.Interchange) : -1;
    public static Transfer? On(Route route) => StopOf(route) is > 0 and var i ? new(route, i) : null;

    /// <summary>The player has got off: that bus is on its own now, and the one in front is the player's.</summary>
    public void GotOff(Ride ride)
    {
        Left = new(ride.S, 0, 1, true);
        (Front, _wait) = (null, 0);
        ride.MoveUp();
    }

    /// <summary>How far right of the platform's lane a bus that passes is at s.</summary>
    public float Out(float s)
    {
        static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        float d = s - At;
        return Aside * Smooth((d - OutFrom) / (OutTo - OutFrom)) * (1 - Smooth((d - InFrom) / (InTo - InFrom)));
    }

    /// <param name="allows">What the traffic leaves of speed at a place.</param>
    public void Update(float dt, Ride ride, Func<float, float> allows)
    {
        // A ride taken up again further on finds nobody here.
        if (!_begun) (_begun, Front) = (true, ride.S < At - Behind + 1 ? new Other(At, 0, 1, false) : null);
        if (Front is { } f)
        {
            // It goes when the bus behind is about to.
            _leaving |= ride.AtTransfer && ride.Waiting == null && ride.StaysFor < 7.5f || ride.S > At - Behind + 1;
            Front = _leaving ? Drive(f, dt, ride, allows) : f;
        }
        if (Left is { } l) Left = (_wait += dt) < Rest ? l : Drive(l, dt, ride, allows);
        if (_leaving && Front is { } g && g.S - ride.S > 230) Front = null;
        if (Left is { } h && h.S - At > 230) Left = null;
    }

    private Other Drive(Other o, float dt, Ride ride, Func<float, float> allows)
    {
        float doors = Math.Max(0, o.Doors - dt / Ride.DoorSeconds);
        if (doors > 0) return o with { Doors = doors };
        // At walking pace round the other one.
        float pace = Math.Min(ride.CruiseAt(o.S), o.Passing && o.S < At + InFrom ? 3.4f : float.MaxValue);
        if (o.S > At + 40) pace = Math.Min(pace, allows(o.S));
        float v = Math.Max(0, o.Speed + Math.Clamp(pace - o.Speed, -2.6f * dt, Accel * dt));
        return o with { Doors = 0, Speed = v, S = o.S + v * dt };
    }

    /// <summary>The speed that keeps the player's bus behind the one that has just left, or that is still coming past.</summary>
    public float Room(float s)
    {
        if (Left is { } l && s >= At - 1 && l.S < At + 200) { float ahead = l.S - s - Length; return ahead < 9 ? 0 : l.Speed + (ahead - 12) * .35f; }
        if (Front is not { } f || !_leaving || f.S <= s) return float.MaxValue;
        float gap = f.S - s - Length;
        return gap < 5 ? 0 : f.Speed + (gap - 9) * .35f;
    }
}
