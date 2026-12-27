using System.Numerics;
using System.Text.Json;

namespace NightBus.Core;

/// <summary>The lamps of the furnished room. Each has a light map of its own, so each can be switched. Night is what comes in from outside, Landing what the stairs give the door.</summary>
public enum RoomLamp { Lantern, Kitchen, Bedside, Mood, Table, Bath, Closet, Night, Landing }

/// <summary>
/// What moves and what can be used in the furnished room. The list itself comes with the model (blender/build_room.py writes it into flat_lane.json):
/// where one has to point, which pieces move and how, what it says and sounds like. Places are the room's own: x to the right, y up from the
/// floor, z towards the window.
/// </summary>
public sealed class RoomLife
{
    /// <summary>How a piece moves while its fixture goes from 0 to 1: turned about an axis through Pivot, moved, or stretched from there. In: a piece it hangs on.</summary>
    public sealed record Move(string Part, Vector3 Pivot, Vector3 Axis, float From, float Turn, Vector3 Slide, Vector3 Flat, string? In);
    public enum Kind { Toggle, Switch, Tap, Flush, Squeeze, Blind, Rest }

    public sealed class Fixture
    {
        public string Id { get; init; } = "";
        public Kind Kind { get; init; }
        public Vector3 Lo { get; init; }
        public Vector3 Hi { get; init; }
        public float Reach { get; init; }
        public float Seconds { get; init; }
        public RoomLamp? Lamp { get; init; }
        public Move[] Moves { get; init; } = [];
        /// <summary>What E does while it is off, and while it is on: Chinese, English.</summary>
        public (string Zh, string En) ToOn { get; init; }
        public (string Zh, string En) ToOff { get; init; }
        public string SoundOn { get; init; } = "";
        public string SoundOff { get; init; } = "";
        /// <summary>For a place to sit or lie: where the eyes come to be.</summary>
        public Vector3 Eye { get; init; }
        public bool On { get; internal set; }
        internal float T;
        /// <summary>0 to 1, starting and stopping gently.</summary>
        public float At => Kind is Kind.Flush or Kind.Squeeze ? T : T * T * (3 - 2 * T);
        public (string Zh, string En) Words => On && Kind is not (Kind.Flush or Kind.Squeeze) ? ToOff : ToOn;
    }

    /// <summary>A place where a thing from the bag can be put.</summary>
    public sealed class Spot
    {
        public Vector3 At { get; init; }
        public float Yaw { get; init; }
        public string Zh { get; init; } = "";
        public string En { get; init; } = "";
        /// <summary>The light there, by lamp; the lantern's in colour.</summary>
        public float[] Light { get; init; } = [];
        public Thing? Thing { get; internal set; }
        public string Page { get; internal set; } = "";
        /// <summary>1 once it lies there; on its way out of the hand before that, from here.</summary>
        public float Down { get; internal set; } = 1;
        public Vector3 Hand { get; internal set; }
    }

    public Fixture[] Fixtures { get; private init; } = [];
    public Spot[] Spots { get; private init; } = [];
    /// <summary>The colour of each lamp's light.</summary>
    public Vector3[] Tints { get; private init; } = [];
    /// <summary>Where the water of a tap comes out.</summary>
    public Vector3 Mouth(string tap) => tap switch { "sink" => new(-1.078f, 1.136f, -2.26f), "basin" => new(.645f, .934f, -3.96f), _ => new(1.38f, 1.914f, -4.60f) };
    private readonly float[] _lit = [1, 1, 1, 0, 0, 1, 1, 1, 1];
    /// <summary>How bright each lamp is now, 0 to 1.</summary>
    public IReadOnlyList<float> Lit => _lit;
    public Fixture? Find(string id) => Array.Find(Fixtures, f => f.Id == id);

    // ---- the blind
    private float _low, _high, _pitch, _cord, _cordTo, _tilt, _tiltTo; private Vector3 _slat; private int _slats;
    private static readonly float[] Tilts = [-.24f, .55f, 1.25f, -1.0f];
    private int _tiltAt;
    /// <summary>How far it is down: 0 rolled up, 1 on the sill.</summary>
    public float Lowered => _cord;
    public float Tilt => _tilt;

    private static Fixture[] Rests => [.. new (string Id, Vector3 Lo, Vector3 Hi, Vector3 Eye, string Zh, string En)[]
    {
        ("bed", new(-1.0f, .50f, -.55f), new(1.15f, .80f, .82f), new(-.74f, 1.02f, .22f), "躺下", "Lie down"),
        ("stool0", new(-1.00f, .52f, -1.47f), new(-.60f, .95f, -1.07f), new(-.80f, 1.40f, -1.25f), "坐下", "Sit down"), ("stool1", new(-.38f, .52f, -1.47f), new(.02f, .95f, -1.07f), new(-.18f, 1.40f, -1.25f), "坐下", "Sit down"),
    }.Select(r => new Fixture { Id = r.Id, Kind = Kind.Rest, Lo = r.Lo, Hi = r.Hi, Eye = r.Eye, Reach = 2.0f, Seconds = 1, ToOn = (r.Zh, r.En), ToOff = (r.Zh, r.En) })];

    public static RoomLife Read(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file)); var life = doc.RootElement.GetProperty("life");
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static (string, string) W(JsonElement e) => (e[0].GetString()!, e[1].GetString()!);
        var fixtures = life.GetProperty("fixtures").EnumerateArray().Select(f => new Fixture
        {
            Id = f.GetProperty("id").GetString()!, Kind = Enum.Parse<Kind>(f.GetProperty("kind").GetString()!), Lo = V(f.GetProperty("lo")), Hi = V(f.GetProperty("hi")), Reach = f.GetProperty("reach").GetSingle(), Seconds = f.GetProperty("seconds").GetSingle(),
            Lamp = f.TryGetProperty("lamp", out var l) ? (RoomLamp)l.GetInt32() : null, ToOn = W(f.GetProperty("words")[0]), ToOff = W(f.GetProperty("words")[1]), SoundOn = f.GetProperty("sound")[0].GetString()!, SoundOff = f.GetProperty("sound")[1].GetString()!,
            Moves = [.. f.GetProperty("moves").EnumerateArray().Select(m => new Move(m.GetProperty("part").GetString()!, V(m.GetProperty("pivot")), V(m.GetProperty("axis")), m.GetProperty("from").GetSingle(), m.GetProperty("turn").GetSingle(), V(m.GetProperty("slide")), V(m.GetProperty("flat")), m.TryGetProperty("in", out var p) ? p.GetString() : null))],
        }).ToArray();
        var b = life.GetProperty("blind"); float F(string n) => b.GetProperty(n).GetSingle();
        var r = new RoomLife
        {
            Tints = [.. doc.RootElement.GetProperty("tints").EnumerateArray().Select(V)], Fixtures = [.. fixtures, .. Rests], _low = F("low"), _high = F("high"), _pitch = F("pitch"), _slats = b.GetProperty("slats").GetInt32(), _slat = V(b.GetProperty("slat")), _cord = F("down"), _cordTo = F("down"), _tilt = Tilts[0], _tiltTo = Tilts[0],
            Spots = [.. life.GetProperty("spots").EnumerateArray().Select(s => new Spot { At = V(s.GetProperty("at")), Yaw = s.GetProperty("yaw").GetSingle(), Zh = s.GetProperty("name")[0].GetString()!, En = s.GetProperty("name")[1].GetString()!, Light = [.. s.GetProperty("light").EnumerateArray().Select(x => x.GetSingle())], Thing = s.TryGetProperty("thing", out var t) ? Thing.Find(t.GetString()!) : null })],
        };
        foreach (var f in fixtures) if (f.Lamp is { } lamp && r._lit[(int)lamp] > 0) (f.On, f.T) = (true, 1);
        return r;
    }

    /// <summary>What somebody is looking at, the nearest first: a fixture, or a place with a thing on it.</summary>
    /// <param name="seen">Whether one can see that far at all, or a shut door is between.</param>
    public (Fixture? Fixture, Spot? Spot) Aim(Vector3 eye, Vector3 dir, Func<Vector3, bool>? seen = null)
    {
        var ray = new Ray(eye, Vector3.Normalize(dir)); (Fixture?, Spot?) best = default; float near = float.MaxValue;
        foreach (var f in Fixtures) if (ray.Box(f.Lo, f.Hi) is { } d && d < f.Reach && d < near && seen?.Invoke((f.Lo + f.Hi) / 2) != false) (best, near) = ((f, null), d);
        // Small things win over what is behind them by a hand's breadth.
        foreach (var s in Spots) if (s is { Thing: not null, Down: >= 1 } && ray.Box(s.At - new Vector3(.08f, .01f, .08f), s.At + new Vector3(.08f, .09f, .08f)) is { } d && d < 2 && d - .1f < near) (best, near) = ((null, s), d - .1f);
        return best;
    }

    /// <summary>E on something. Returns the name of its sound.</summary>
    public string Use(Fixture f)
    {
        switch (f.Kind)
        {
            case Kind.Blind: _tiltAt = (_tiltAt + 1) % Tilts.Length; _tiltTo = Tilts[_tiltAt]; return f.SoundOn;
            case Kind.Flush or Kind.Squeeze: if (f.On) return ""; (f.On, f.T) = (true, 0); return f.SoundOn;
            case Kind.Rest: return "";
            default: f.On = !f.On; return f.On ? f.SoundOn : f.SoundOff;
        }
    }

    /// <summary>The wheel over the blind: up is up.</summary>
    public void Raise(float notches) => _cordTo = Math.Clamp(_cordTo - notches * .09f, 0, 1);
    public bool BlindMoves => MathF.Abs(_cordTo - _cord) > .004f;

    /// <summary>The free place somebody means who has a thing in the hand: near, and roughly where they look.</summary>
    public Spot? Free(Vector3 eye, Vector3 dir)
    {
        dir = Vector3.Normalize(dir with { Y = 0 });
        return Spots.Where(s => s.Thing == null).Select(s => (s, To: s.At - eye)).Where(x => x.To.Length() < 1.75f && Vector3.Dot(Vector3.Normalize(x.To with { Y = 0 }), dir) > .35f)
            .OrderBy(x => x.To.Length() * (1.6f - Vector3.Dot(Vector3.Normalize(x.To with { Y = 0 }), dir))).Select(x => x.s).FirstOrDefault();
    }

    public static void Put(Spot s, Thing thing, string page, Vector3 hand) => (s.Thing, s.Page, s.Down, s.Hand) = (thing, page, 0, hand);
    public static (Thing Thing, string Page)? Lift(Spot s) { if (s.Thing is not { } t) return null; s.Thing = null; return (t, s.Page); }

    public void Update(float dt)
    {
        foreach (var f in Fixtures)
        {
            if (f.Kind is Kind.Blind or Kind.Rest) continue;
            f.T = Math.Clamp(f.T + (f.On ? dt : -dt) / f.Seconds, 0, 1);
            if (f.Kind is Kind.Flush or Kind.Squeeze && f.T >= 1) (f.On, f.T) = (false, 0);
            // A filament takes a moment longer to go out than to come on.
            if (f.Lamp is { } l) _lit[(int)l] += ((f.On ? 1 : 0) - _lit[(int)l]) * (1 - MathF.Exp(-dt / (f.On ? .045f : .09f)));
        }
        for (int i = 0; i < _lit.Length; i++) if (_lit[i] is < .002f and > 0) _lit[i] = 0; else if (_lit[i] is > .998f and < 1) _lit[i] = 1;
        _cord += Math.Clamp(_cordTo - _cord, -dt * .55f, dt * .55f); _tilt += Math.Clamp(_tiltTo - _tilt, -dt * 2.2f, dt * 2.2f);
        foreach (var s in Spots) s.Down = Math.Min(1, s.Down + dt / .42f);
    }

    /// <summary>Everything that is not where the model has it: piece and place. A slat comes once for each of its places.</summary>
    /// <param name="hours">The time of day, for the clock on the wall.</param>
    public IEnumerable<(string Part, Matrix4x4 Pose)> Poses(float hours)
    {
        var done = new Dictionary<string, Matrix4x4>();
        foreach (var f in Fixtures)
            foreach (var m in f.Moves)
            {
                float t = f.Kind switch { Kind.Flush => m.Part == "flush" ? Pulse(f.T, 0, .06f) : Pulse(f.T, .10f, .90f), Kind.Squeeze => MathF.Sin(MathF.PI * f.T), _ => f.At };
                var pose = Matrix4x4.CreateTranslation(-m.Pivot) * Matrix4x4.CreateScale(Vector3.One + m.Flat * t) * (m.Axis == default ? Matrix4x4.Identity : Matrix4x4.CreateFromAxisAngle(m.Axis, m.From + m.Turn * t)) * Matrix4x4.CreateTranslation(m.Pivot + m.Slide * t);
                if (m.In != null && done.TryGetValue(m.In, out var on)) pose *= on;
                done[m.Part] = pose; yield return (m.Part, pose);
            }
        // The slats gather on the rail from below as it goes up.
        float top = _high, pack = _slats * .0034f + .012f, rail = float.Lerp(_high - pack, _low, _cord);
        for (int i = 0; i < _slats; i++)
        {
            float hang = top - i * _pitch, lie = rail + .008f + (_slats - 1 - i) * .0034f; bool lying = hang < lie; float y = Math.Max(hang, lie);
            yield return ("slat", Matrix4x4.CreateTranslation(-_slat) * Matrix4x4.CreateRotationX(lying ? 0 : -_tilt) * Matrix4x4.CreateTranslation(_slat with { Y = y }));
        }
        yield return ("blind_rail", Matrix4x4.CreateTranslation(0, rail - _low, 0));
        yield return ("blind_cord", Matrix4x4.CreateTranslation(0, -_high, 0) * Matrix4x4.CreateScale(1, Math.Max(.02f, (_high - rail) / (_high - _low)), 1) * Matrix4x4.CreateTranslation(0, _high, 0));
        if (Clock is { } c)
        {
            yield return ("hand_h", Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateRotationZ(-MathF.Tau * (hours % 12) / 12) * Matrix4x4.CreateTranslation(c));
            yield return ("hand_m", Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateRotationZ(-MathF.Tau * (hours % 1)) * Matrix4x4.CreateTranslation(c));
        }
    }

    /// <summary>The middle of the clock.</summary>
    public Vector3? Clock { get; init; } = new(.4775f, 2.02f, -3.36f);

    /// <summary>Up and down again between two moments.</summary>
    private static float Pulse(float t, float a, float b) => t <= a || t >= b ? 0 : MathF.Sin(MathF.PI * (t - a) / (b - a));

    /// <summary>How far the window is open, and how much water runs where.</summary>
    public float Window => Find("window")?.At ?? 0;
    public float Flow(string id) => Find(id)?.At ?? 0;
}
