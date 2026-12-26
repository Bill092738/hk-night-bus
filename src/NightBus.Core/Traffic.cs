using System.Numerics;

namespace NightBus.Core;

/// <summary>One of the others on the expressway. Pos is on the road under its middle.</summary>
public readonly record struct Car(string Model, Vector3 Pos, Vector3 Forward, float S, float Speed, float Length, bool Far);

/// <summary>
/// Traffic on the expressway of a route. Everybody comes out of the road at the foot of a ramp, turning left, takes a lane,
/// and turns left again at the other end; whoever is slower ahead is not run over. Cars that go the way of the bus set off
/// behind it and overtake. They keep out of the way of the bus, and it slows down behind them where everybody has to
/// get into one lane.
/// </summary>
public sealed class Traffic
{
    public const float Arm = 78, Radius = 6, Merge = 120, BusLength = 12.1f;
    public static readonly (string Model, float Length)[] Models =
        [("car0", 4.7f), ("car1", 4.7f), ("car2", 4.7f), ("car3", 4.7f), ("taxi", 4.7f), ("taxi", 4.7f), ("van", 4.8f), ("van", 4.8f), ("minibus", 7), ("lorry", 7.6f)];

    private sealed class Mover { public int Model, Lane; public bool Far; public float U, Speed, Pace; }

    private readonly StreetLayout _l;
    private readonly Highway? _h;
    private readonly List<Mover> _cars = [];
    private Rand _r;
    private float _nearIn = 3, _farIn = 1;

    public Traffic(StreetLayout l)
    {
        (_l, _h, _r) = (l, l.Route.Highway, Rand.For(l.Seed, Layer.Highway, 3));
        // Those who come the other way have been under way for a while.
        if (_h != null) for (int i = 0; i < 1200; i++) Update(.1f, -1000, 0);
    }

    /// <summary>What went on in the last minute, for a ride that begins in the middle.</summary>
    public void CatchUp(float bus, float speed) { if (_h != null) for (float back = 55; back > 0; back -= .1f) Update(.1f, bus - speed * back, speed); }

    // The way of a car: along the arm, round the corner, over the expressway, round the corner, along the other arm.
    private const float Lane = Junction.RoadHalf / 2, FootIn = Highway.Cross / 2 + Lane;
    // Start: the end of the wide road where the bus comes in. Through a roundabout the first way out is a wider bend.
    private bool Round(bool start) => start ? _h!.RoundFrom : _h!.RoundTo;
    private float TurnOf(bool start) => Round(start) ? Roundabout.CarTurn : Radius;
    private float Bend(bool start) => TurnOf(start) * MathF.PI / 2;
    /// <summary>Metres of the way of the bus where cars are round the corner.</summary>
    private float MainStart(bool start) { float d = Round(start) ? Roundabout.Span / 2f + Roundabout.HalfWay : FootIn + Radius; return start ? _h!.From + d : _h!.To - d; }
    private float ArmLength(bool far, bool leaving) { bool start = far == leaving; return Arm - TurnOf(start) - (far ? _h!.FarLane(0, MainStart(start)) : 0); }
    private float Main => MainStart(false) - MainStart(true);
    private float MainAt(bool far) => ArmLength(far, false) + Bend(!far);
    private float End(bool far) => MainAt(far) + Main + Bend(far) + ArmLength(far, true);

    private (Frame At, float S) Place(Mover m)
    {
        var h = _h!;
        int dir = m.Far ? -1 : 1;
        float u = m.U, a = ArmLength(m.Far, false), bendIn = Bend(!m.Far);
        // side: where the arm lies that it comes from; it leaves by the arm on its left as well.
        Frame Turn(float round, bool leaving)
        {
            bool start = m.Far == leaving;
            float Radius = TurnOf(start), Bend = this.Bend(start), foot = start ? h.From + FootIn : h.To - FootIn;
            var f = _l.Path.At(foot);
            if (Round(start)) { f = _l.Path.Ring(start); f = f with { Pos = f.Pos - f.Right * Roundabout.Aside + f.Forward * (start ? Lane : -Lane) }; }
            float x0 = m.Far ? h.FarLane(0, MainStart(start)) : 0, t = Math.Clamp(round / Bend, 0, 1) * MathF.PI / 2, over = round < 0 ? -round : round > Bend ? round - Bend : 0;
            var (sin, cos) = MathF.SinCos(t);
            Vector3 on = f.Forward * dir, left = -f.Right * dir;
            if (!leaving)
            {
                // Coming towards the road from the left of its future way, bending into it.
                var d = Vector3.Normalize(-left * cos + on * sin);
                var p = f.At(x0, 0) + left * (Radius * (1 - sin) + (round < 0 ? over : 0)) + on * (Radius * (1 - cos));
                return new(p, d, Vector3.Cross(d, Vector3.UnitY), 0);
            }
            else
            {
                var d = Vector3.Normalize(on * cos + left * sin);
                var p = f.At(x0, 0) - on * (Radius * (1 - sin)) + left * (Radius * (1 - cos) + over);
                return new(p, d, Vector3.Cross(d, Vector3.UnitY), 0);
            }
        }
        if (u < a + bendIn) return (Turn(u - a, false), MainStart(!m.Far));
        float along = u - a - bendIn;
        if (along > Main) return (Turn(along - Main, true), MainStart(m.Far));
        float s = MainStart(!m.Far) + dir * along, part = Smooth(Math.Min(along - 14, Main - 14 - along) / Merge);
        float X(float q) => m.Far ? h.FarLane(0, q) - part * m.Lane * h.Pitch(q) : float.Lerp(h.Lane(0, q), h.Lane(m.Lane, q), part);
        var g = _l.Path.At(s);
        float slide = (X(s + 1) - X(s - 1)) / 2;
        var fwd = Vector3.Normalize((g.Forward + g.Right * slide) * dir + Vector3.UnitY * g.Grade * dir);
        return (new(g.At(X(s), 0), fwd, Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)), g.Grade), s);
    }

    private static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// <param name="bus">Where the bus is on its route.</param>
    public void Update(float dt, float bus, float speed)
    {
        if (_h is not { } h || dt <= 0) return;
        void Enter(bool far)
        {
            // No room at the back of the queue.
            if (_cars.Exists(q => q.Far == far && q.U < 20)) return;
            int lane = far ? _r.Int(0, h.Lanes - 1) : _r.Int(1, h.Lanes - 1), model = _r.Int(0, Models.Length - 1);
            // Whoever drives slowly keeps to the hard shoulder's side.
            if (Models[model].Model == "lorry") lane = far ? 0 : 1;
            _cars.Add(new() { Far = far, Lane = lane, Model = model, Speed = 9, Pace = (h.Level ? 14.3f : 17.5f) + (far ? 2.4f : 3.0f) * lane + _r.Int(0, 8) * .1f });
        }
        if ((_farIn -= dt) < 0) { Enter(true); _farIn = _r.Int(26, h.Lanes == 3 ? 70 : 90) * .1f; }
        if (bus > h.From - 70 && bus < h.To - 330 && (_nearIn -= dt) < 0) { Enter(false); _nearIn = _r.Int(30, 85) * .1f; }
        // Where the bus would be among those that go its way.
        float busU = MainAt(false) + bus - MainStart(true);
        foreach (var m in _cars)
        {
            float end = MainAt(m.Far) + Main, left = end - m.U, begun = m.U - MainAt(m.Far), pace = m.Pace, bendIn = Bend(!m.Far), bendOut = Bend(m.Far);
            // Slowly round the corners.
            if (left > 0) pace = Math.Min(pace, MathF.Sqrt(6.5f * 6.5f + 2 * 1.6f * left)); else pace = left > -bendOut ? 6.5f : 10;
            if (begun < 0) pace = begun > -bendIn - 1 ? 6 : Math.Min(pace, MathF.Sqrt(36 + 2 * 1.6f * (-begun - bendIn)));
            // Slowly through the toll plaza.
            if (h.HasToll && begun > 0 && left > 0)
            {
                float s = m.Far ? MainStart(false) - begun : MainStart(true) + begun, d = (m.Far ? s - h.TollAt : h.TollAt - s) - Highway.TollHalf;
                if (d > -2 * Highway.TollHalf) pace = Math.Min(pace, MathF.Sqrt(8 * 8 + 2 * 1.4f * Math.Max(0, d)));
            }
            float half = Models[m.Model].Length / 2, line = -begun - bendIn - 4 - half;
            // They wait for the bus to come out of its street, and set off behind it.
            if (!m.Far && line > 0 && bus < h.From + h.Flat(true) + 4) pace = Math.Min(pace, MathF.Sqrt(2 * 1.5f * Math.Max(0, line - .3f)));
            bool one = begun < Merge + 14 || left < Merge + 14;     // everybody in one lane, or on the way into it
            foreach (var q in _cars)
                if (q != m && q.Far == m.Far && q.U > m.U && (one || q.Lane == m.Lane)) pace = Math.Min(pace, Behind(q.U - m.U - half - Models[q.Model].Length / 2, q.Speed));
            // The bus stays in the lane they start in and return to.
            if (!m.Far && one && busU > m.U - 3 && busU < end + 30 && !(begun > 0 && begun < Merge + 14 && begun > 60)) pace = Math.Min(pace, Behind(busU - m.U - half - BusLength / 2, speed));
            m.Speed += Math.Clamp(pace - m.Speed, -4.5f * dt, 1.9f * dt);
        }
        foreach (var m in _cars) m.U += Math.Max(0, m.Speed) * dt;
        _cars.RemoveAll(m => m.U > End(m.Far));
    }

    /// <summary>The speed at which the bus stays behind whoever is in its lane, or about to be.</summary>
    public float Allows(float bus)
    {
        if (_h is not { } h || !h.Has(bus)) return float.MaxValue;
        float v = float.MaxValue, busU = MainAt(false) + bus - MainStart(true), end = MainAt(false) + Main;
        foreach (var m in _cars)
        {
            // Those still in the side road wait for the bus; it must not wait for them.
            if (m.U < MainAt(false) - Bend(true)) continue;
            if (m.Far || m.U <= busU + 3 || m.U > end + 1 || m.U - busU > 70 || end - m.U > Merge + 14 && m.U - MainAt(false) > 60) continue;
            float gap = m.U - busU - (Models[m.Model].Length + BusLength) / 2;
            v = Math.Min(v, Math.Max(gap > 4 ? 2 : 0, m.Speed + Math.Max(-4, (gap - 7 - .5f * m.Speed) * .28f)));
        }
        return v;
    }

    /// <summary>Speed that keeps a second and a half to the one ahead, and from which one can still stop if they do.</summary>
    private static float Behind(float gap, float speed) => gap < 3 ? 0 : Math.Max(0, Math.Min(speed + (gap - 4 - 1.3f * speed) * .5f, MathF.Sqrt(speed * speed + 2 * 3 * (gap - 3))));

    public IEnumerable<Car> Cars { get { foreach (var m in _cars) { var (f, s) = Place(m); yield return new(Models[m.Model].Model, f.Pos, f.Forward, s, m.Speed, Models[m.Model].Length, m.Far); } } }
}
