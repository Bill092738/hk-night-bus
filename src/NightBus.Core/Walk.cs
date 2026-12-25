using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The eyes of somebody who gets up, walks through the bus and sits down again. In bus space: x right, y up from the road,
/// z towards the front. Angles in radians, clockwise from the front.
/// </summary>
public sealed class Walk
{
    /// <summary>Eyes of someone standing, above the floor. The upper deck is only 1.86 m high.</summary>
    public const float LowerEyes = 1.62f, UpperEyes = 1.56f;
    /// <summary>Metres a second along the aisle, sideways between the seats, and on the stairs, measured level.</summary>
    public const float Aisle = .80f, Sideways = .42f, Stairs = .30f;
    public const float LowerFloor = .35f, UpperFloor = 2.42f;
    // The stairs of blender/build_bus.py: nine steps, their foot towards the rear.
    private const float StairX = .73f, FootZ = 1.0f, FirstZ = 1.25f, TopZ = 2.93f, Tread = .20f, Rise = .23f;
    private const float Step = 1 / 240f;

    private enum Way { Rise, Side, Aisle, Stairs, Sit }
    private readonly record struct Leg(Way Way, Vector3 From, Vector3 To, float Seconds, float Heading, float Pitch, float Stride);

    private readonly List<Leg> _legs = [];
    private readonly Vector3 _end;
    private int _leg;
    private float _in, _owed, _steps, _amount;
    private Vector3 _eye;

    public Seat To { get; }
    public bool Done { get; private set; }
    public float Seconds { get; private set; }
    /// <summary>Feet set down so far.</summary>
    public int Footfalls => (int)MathF.Floor(_steps + .5f);
    public bool OnStairs => !Done && _legs[_leg].Way == Way.Stairs;

    /// <summary>Which way the body faces, and how far the head is bent up or down for the way ahead.</summary>
    public float Heading { get; private set; }
    public float Pitch { get; private set; }

    public Walk(Seat from, Seat to)
    {
        To = to;
        (_eye, _end) = (from.Eye, to.Eye);
        const float Turn = MathF.PI / 2;
        float heading = 0;
        Vector3 at = _eye;
        void Go(Way way, Vector3 p, float speed, float? facing = null, float pitch = 0, float stride = .55f)
        {
            float far = Vector3.Distance(at with { Y = 0 }, p with { Y = 0 });
            if (far < .01f && Math.Abs(at.Y - p.Y) < .01f) return;
            // The short way round.
            if (facing is { } f) heading += MathF.IEEERemainder(f - heading, 2 * MathF.PI);
            _legs.Add(new(way, at, p, way is Way.Rise or Way.Sit ? speed : far / speed, heading, pitch, stride));
            at = p;
        }
        float a = from.Y + Eyes(from), b = to.Y + Eyes(to), legsA = from.Z + .27f, legsB = to.Z + .27f;
        // Lean forward, then up; there is hardly room to do anything else.
        Go(Way.Rise, new(from.X, from.Y + Seat.EyeHeight + .03f, from.Z + .20f), .45f, 0, -.16f);
        Go(Way.Rise, new(from.X, a, legsA), .85f, 0, -.06f);
        // Neighbours need not use the aisle.
        bool beside = from.Y == to.Y && Math.Abs(from.Z - to.Z) < .01f && from.X * to.X > 0;
        if (!beside)
        {
            Go(Way.Side, new(0, a, legsA), Sideways, 0, -.05f, .30f);
            if (from.Y != to.Y)
            {
                bool up = to.Y > from.Y;
                Vector3 foot = new(StairX, LowerFloor + LowerEyes, FootZ), top = new(StairX, UpperFloor + UpperEyes, TopZ);
                var (first, last) = up ? (foot, top) : (top, foot);
                Along(first.Z);
                Go(Way.Aisle, first, .62f, Turn, up ? 0 : -.35f, .42f);
                Go(Way.Stairs, last, Stairs, up ? 0 : 2 * Turn, up ? .10f : -.74f, Tread);
                Go(Way.Aisle, new(0, last.Y, last.Z), .62f, -Turn, -.05f, .42f);
            }
            Along(legsB);
            Go(Way.Side, new(to.X, b, legsB), Sideways, 0, -.12f, .30f);
        }
        else Go(Way.Side, new(to.X, b, legsB), Sideways, 0, -.10f, .30f);
        Go(Way.Sit, new(to.X, to.Y + Seat.EyeHeight + .05f, to.Z + .20f), .95f, 0, -.08f);
        Go(Way.Sit, _end, .55f, 0);
        Seconds = _legs.Sum(l => l.Seconds);

        void Along(float z) => Go(Way.Aisle, new(0, at.Y, z), Aisle, z > at.Z ? 0 : 2 * Turn, -.07f);
    }

    private static float Eyes(Seat s) => s.Y > 1 ? UpperEyes : LowerEyes;

    /// <summary>Sit down at once.</summary>
    public void Skip() => (Done, _eye, Heading, Pitch) = (true, _end, 0, 0);

    public void Update(float dt)
    {
        // In small steps, so that the way is the same at any frame rate.
        for (_owed += dt; _owed >= Step && !Done; _owed -= Step) Advance();
    }

    private void Advance()
    {
        var l = _legs[_leg];
        _in += Step;
        float k = Math.Min(1, _in / l.Seconds);
        var p = Vector3.Lerp(l.From, l.To, l.Way is Way.Rise or Way.Sit ? k * k * (3 - 2 * k) : k);
        if (l.Way == Way.Stairs) p.Y = Climb(p.Z) + float.Lerp(LowerEyes, UpperEyes, Math.Clamp((p.Z - FootZ) / (TopZ - FootZ), 0, 1));
        bool walking = l.Way is Way.Side or Way.Aisle or Way.Stairs;
        // Following a little behind rounds the corners and softens every start and stop.
        static float Follow(float seconds) => 1 - MathF.Exp(-Step / seconds);
        var before = _eye;
        _eye += (p - _eye) * Follow(.16f);
        Heading += (l.Heading - Heading) * Follow(.30f);
        Pitch += (l.Pitch - Pitch) * Follow(.35f);
        float moved = Vector3.Distance(before with { Y = 0 }, _eye with { Y = 0 });
        if (walking) _steps += moved / l.Stride;
        _amount += ((walking ? Math.Clamp(moved / Step / .35f, 0, 1) : 0) - _amount) * Follow(.25f);
        if (k < 1) return;
        if (_leg < _legs.Count - 1) { _leg++; _in = 0; return; }
        if (Vector3.Distance(_eye, _end) < .002f && MathF.Abs(MathF.IEEERemainder(Heading, 2 * MathF.PI)) < .002f && MathF.Abs(Pitch) < .002f) Skip();
    }

    /// <summary>The slope over the steps.</summary>
    private static float Climb(float z) => LowerFloor + Math.Clamp((z - FirstZ + Tread) / Tread, 0, 9) * Rise;

    /// <summary>
    /// Where the eyes are. Bobbing is the old trick of block-building games: the head swings to the side once and dips twice
    /// for every two steps, and rolls and nods a little with it. 0 glides.
    /// </summary>
    public (Vector3 Eye, float Roll, float Nod) Look(float bobbing)
    {
        if (Done) return (_end, 0, 0);
        float a = _amount * bobbing, swing = MathF.Sin(MathF.PI * _steps), dip = MathF.Abs(MathF.Cos(MathF.PI * _steps));
        var (sin, cos) = MathF.SinCos(Heading);
        var side = new Vector3(cos, 0, -sin);
        // Stairs are taken with a push at every step.
        float down = OnStairs ? .050f : .040f;
        return (_eye + side * (swing * .026f * a) - Vector3.UnitY * ((dip - .5f) * down * a), swing * .012f * a, -dip * .008f * a);
    }
}
