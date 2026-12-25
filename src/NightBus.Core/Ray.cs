using System.Numerics;

namespace NightBus.Core;

/// <summary>What the dot in the middle of the picture is on.</summary>
public readonly record struct Ray(Vector3 From, Vector3 Towards)
{
    /// <summary>In bus space, for a head turned right and up from the front, in radians.</summary>
    public static Ray Looking(Vector3 eye, float right, float up) => new(eye, new(MathF.Sin(right) * MathF.Cos(up), MathF.Sin(up), MathF.Cos(right) * MathF.Cos(up)));

    /// <summary>Metres to an upright box, or null if the ray passes it by. 0 from inside.</summary>
    public float? Box(Vector3 lo, Vector3 hi)
    {
        float near = 0, far = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            float d = Towards[i], o = From[i];
            if (MathF.Abs(d) < 1e-6f) { if (o < lo[i] || o > hi[i]) return null; continue; }
            float a = (lo[i] - o) / d, b = (hi[i] - o) / d;
            near = MathF.Max(near, MathF.Min(a, b)); far = MathF.Min(far, MathF.Max(a, b));
        }
        return near <= far ? near : null;
    }

    /// <summary>The seat looked at. Seats in front hide those behind; one that is taken, or one's own, is no answer.</summary>
    public Seat? Seat(IEnumerable<Seat> seats, Seat? own)
    {
        var ray = this;
        var hit = seats.Where(s => s != own).Select(s => (Seat: s, At: ray.Box(new(s.X - .22f, s.Y + .05f, s.Z - .33f), new(s.X + .22f, s.Y + (s.Occupied ? 1.25f : 1.08f), s.Z + .27f))))
            .Where(x => x.At != null).OrderBy(x => x.At).FirstOrDefault();
        return hit.Seat is { Occupied: false } s ? s : null;
    }
}
