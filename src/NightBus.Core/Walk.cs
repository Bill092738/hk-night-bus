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

    /// <summary>Standing in the aisle by the stairs on the lower deck, facing the seats; and at the top of the stairs.</summary>
    public static readonly Vector3 LowerStand = new(0, LowerFloor + LowerEyes, 3.36f), UpperStand = new(0, UpperFloor + UpperEyes, TopZ);
    /// <summary>What to point at to go to the other deck.</summary>
    public static readonly (Vector3 Lo, Vector3 Hi) LowerStairs = (new(.24f, LowerFloor, .95f), new(1.19f, 2.30f, 3.28f)), UpperStairs = (new(.24f, 1.9f, 1.2f), new(1.19f, 3.33f, 3.2f));
    /// <summary>The front door, a little proud of the side.</summary>
    public static readonly (Vector3 Lo, Vector3 Hi) FrontDoor = (new(-1.36f, .20f, 4.33f), new(-1.10f, 2.25f, 5.57f)), RearDoor = (new(-1.36f, .20f, -.62f), new(-1.10f, 2.25f, .62f));

    private enum Way { Rise, Side, Aisle, Stairs, Sit, Pay }
    private readonly record struct Leg(Way Way, Vector3 From, Vector3 To, float Seconds, float Heading, float Pitch, float Stride);

    private const float Quarter = MathF.PI / 2;
    private readonly List<Leg> _legs = [];
    private Vector3 _end;
    private int _leg;
    private float _in, _owed, _steps, _amount;
    private Vector3 _eye;
    // Only while the way is being laid out.
    private Vector3 _at;
    private float _facing;

    /// <summary>Null when the walk ends standing.</summary>
    public Seat? To { get; private init; }
    public bool Done { get; private set; }
    public float Seconds => _legs.Sum(l => l.Seconds);
    /// <summary>Feet set down so far.</summary>
    public int Footfalls => (int)MathF.Floor(_steps + .5f);
    public bool OnStairs => !Done && _legs[_leg].Way == Way.Stairs;
    /// <summary>The card has been held to the reader.</summary>
    public bool Paid { get; private set; }

    /// <summary>Which way the body faces, and how far the head is bent up or down for the way ahead.</summary>
    public float Heading { get; private set; }
    public float Pitch { get; private set; }
    /// <summary>Which way somebody faces who is left standing at the end.</summary>
    public float EndHeading { get; private set; }

    private Walk(Vector3 eye, float heading) => (_eye, _at, Heading, _facing) = (eye, eye, heading, heading);

    /// <summary>From one seat to another.</summary>
    public Walk(Seat from, Seat to) : this(from.Eye, 0)
    {
        To = to;
        // Lean forward, then up; there is hardly room to do anything else.
        Go(Way.Rise, new(from.X, from.Y + Seat.EyeHeight + .03f, from.Z + .20f), .45f, 0, -.16f);
        Go(Way.Rise, new(from.X, from.Y + Eyes(from), from.Z + .27f), .85f, 0, -.06f);
        // Neighbours need not use the aisle.
        if (from.Y == to.Y && Math.Abs(from.Z - to.Z) < .01f && from.X * to.X > 0) { Go(Way.Side, new(to.X, to.Y + Eyes(to), to.Z + .27f), Sideways, 0, -.10f, .30f); SitDown(to); return; }
        Go(Way.Side, new(0, _at.Y, _at.Z), Sideways, 0, -.05f, .30f);
        if (from.Y != to.Y) ChangeDeck(to.Y > from.Y);
        TakeSeat(to);
    }

    /// <summary>From standing in the aisle to a seat.</summary>
    public static Walk FromAisle(Vector3 eye, float heading, Seat to)
    {
        var w = new Walk(eye, heading) { To = to };
        if (eye.Y > 3 != to.Y > 1) w.ChangeDeck(to.Y > 1);
        w.TakeSeat(to);
        return w;
    }

    /// <summary>From standing on one deck to standing on the other.</summary>
    public static Walk ToOtherDeck(Vector3 eye, float heading)
    {
        var w = new Walk(eye, heading);
        bool up = eye.Y < 3;
        w.ChangeDeck(up);
        if (!up) w.Along(LowerStand.Z);
        w.Stand(up ? UpperStand : LowerStand, MathF.PI);
        return w;
    }

    /// <summary>In at the front door, past the card reader and into the aisle. The eye is given in the space of the standing bus.</summary>
    public static Walk Board(Vector3 eye, float heading)
    {
        var w = new Walk(eye, heading);
        w.Go(Way.Aisle, new(-1.72f, eye.Y, 4.95f), .95f, Quarter, -.10f, .6f);
        w.Go(Way.Aisle, new(-.58f, LowerFloor + LowerEyes, 4.98f), .75f, Quarter, -.22f, .42f);
        w._legs.Add(new(Way.Pay, w._at, w._at, 1.3f, w.Turned(.93f), -.80f, 1));
        w.Go(Way.Aisle, new(-.34f, LowerFloor + LowerEyes, 4.05f), .75f, MathF.PI, -.06f, .42f);
        w.Go(Way.Aisle, LowerStand, .75f, MathF.PI, -.04f, .42f);
        w.Stand(LowerStand, MathF.PI);
        return w;
    }

    /// <summary>Where one stands beside the rear door after getting off.</summary>
    public static readonly Vector3 Off = new(-2.46f, StreetLayout.KerbHeight + LowerEyes, 0);

    /// <summary>From a seat, down the stairs if need be, and out at the rear door.</summary>
    public static Walk GetOff(Seat from)
    {
        var w = new Walk(from.Eye, 0);
        w.Go(Way.Rise, new(from.X, from.Y + Seat.EyeHeight + .03f, from.Z + .20f), .45f, 0, -.16f);
        w.Go(Way.Rise, new(from.X, from.Y + Eyes(from), from.Z + .27f), .85f, 0, -.06f);
        w.Go(Way.Side, new(0, w._at.Y, w._at.Z), Sideways, 0, -.05f, .30f);
        if (from.Y > 1) w.ChangeDeck(false);
        w.Along(0);
        w.Go(Way.Aisle, new(-.85f, LowerFloor + LowerEyes, 0), .7f, -Quarter, -.22f, .42f);
        w.Go(Way.Aisle, Off, .8f, -Quarter, -.10f, .5f);
        w.Stand(Off, -Quarter);
        return w;
    }

    /// <summary>Into the back of a taxi: up to the open door, down under the roof and onto the seat. In the space of the taxi, see <see cref="Cab"/>.</summary>
    public static Walk IntoTaxi(Vector3 eye, float heading)
    {
        var w = new Walk(eye, heading);
        w.Go(Way.Aisle, Cab.Beside, .95f, Quarter * .8f, -.14f, .5f);
        w.Go(Way.Side, new(-1.10f, 1.34f, -.72f), .55f, Quarter * .8f, -.30f, .4f);
        w.Go(Way.Side, new(-.66f, 1.17f, -.74f), .50f, Quarter * .5f, -.16f, .4f);
        w.Go(Way.Sit, Cab.Eye, .9f, 0);
        w.Stand(Cab.Eye, 0);
        return w;
    }

    public static Walk OutOfTaxi()
    {
        var w = new Walk(Cab.Eye, 0);
        w.Go(Way.Rise, new(-.62f, 1.17f, -.76f), .9f, -Quarter * .8f, -.12f);
        w.Go(Way.Side, new(-1.06f, 1.32f, -.74f), .50f, -Quarter, -.10f, .4f);
        w.Go(Way.Side, Cab.Beside, .60f, -Quarter, 0, .4f);
        w.Stand(Cab.Beside, -Quarter);
        return w;
    }

    /// <summary>The short way round.</summary>
    private float Turned(float to) => _facing += MathF.IEEERemainder(to - _facing, 2 * MathF.PI);

    private void Go(Way way, Vector3 p, float speed, float facing, float pitch = 0, float stride = .55f)
    {
        float far = Vector3.Distance(_at with { Y = 0 }, p with { Y = 0 });
        if (far < .01f && Math.Abs(_at.Y - p.Y) < .01f) return;
        _legs.Add(new(way, _at, p, way is Way.Rise or Way.Sit ? speed : far / speed, Turned(facing), pitch, stride));
        _at = p;
    }

    private void Along(float z) => Go(Way.Aisle, new(0, _at.Y, z), Aisle, z > _at.Z ? 0 : MathF.PI, -.07f);

    private void ChangeDeck(bool up)
    {
        Vector3 foot = new(StairX, LowerFloor + LowerEyes, FootZ), top = new(StairX, UpperFloor + UpperEyes, TopZ);
        var (first, last) = up ? (foot, top) : (top, foot);
        Along(first.Z);
        Go(Way.Aisle, first, .62f, Quarter, up ? 0 : -.35f, .42f);
        Go(Way.Stairs, last, Stairs, up ? 0 : MathF.PI, up ? .10f : -.74f, Tread);
        Go(Way.Aisle, new(0, last.Y, last.Z), .62f, -Quarter, -.05f, .42f);
    }

    private void TakeSeat(Seat to)
    {
        Along(to.Z + .27f);
        Go(Way.Side, new(to.X, to.Y + Eyes(to), to.Z + .27f), Sideways, 0, -.12f, .30f);
        SitDown(to);
    }

    private void SitDown(Seat to)
    {
        Go(Way.Sit, new(to.X, to.Y + Seat.EyeHeight + .05f, to.Z + .20f), .95f, 0, -.08f);
        Go(Way.Sit, to.Eye, .55f, 0);
        _end = to.Eye;
        EndHeading = 0;
    }

    private void Stand(Vector3 at, float facing)
    {
        _legs.Add(new(Way.Rise, _at, at, .4f, Turned(facing), 0, 1));
        (_at, _end, EndHeading) = (at, at, facing);
    }

    private static float Eyes(Seat s) => s.Y > 1 ? UpperEyes : LowerEyes;

    /// <summary>Sit down at once.</summary>
    public void Skip() => (Done, _eye, Heading, Pitch, Paid) = (true, _end, EndHeading, 0, true);

    public void Update(float dt)
    {
        // In small steps, so that the way is the same at any frame rate.
        for (_owed += dt; _owed >= Step && !Done; _owed -= Step) Advance();
    }

    private void Advance()
    {
        var l = _legs[_leg];
        _in += Step;
        if (l.Way == Way.Pay && _in > .75f) Paid = true;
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
        if (Vector3.Distance(_eye, _end) < .002f && MathF.Abs(MathF.IEEERemainder(Heading - EndHeading, 2 * MathF.PI)) < .002f && MathF.Abs(Pitch) < .002f) Skip();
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
        var (side, roll, down, nod) = Bob(_steps, _amount * bobbing, OnStairs ? .050f : .040f);      // stairs are taken with a push at every step
        var (sin, cos) = MathF.SinCos(Heading);
        return (_eye + new Vector3(cos, 0, -sin) * side - Vector3.UnitY * down, roll, nod);
    }

    internal static (float Side, float Roll, float Down, float Nod) Bob(float steps, float amount, float depth)
    {
        float swing = MathF.Sin(MathF.PI * steps), dip = MathF.Abs(MathF.Cos(MathF.PI * steps));
        return (swing * .026f * amount, swing * .012f * amount, (dip - .5f) * depth * amount, -dip * .008f * amount);
    }
}
