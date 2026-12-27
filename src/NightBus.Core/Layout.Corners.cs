using System.Numerics;

namespace NightBus.Core;

/// <summary>Where two walls meet. Shop windows and stairways lie half a metre and more behind the face of a house, and on a corner there is no room for two of them.</summary>
public sealed partial class StreetLayout
{
    /// <summary>What reaches so far in that it would meet its neighbour round the corner.</summary>
    private static bool Deep(string module) => module is "tl_ground_shop" or "tl_ground_stair" or "wl_ground_b" || module == Stairway.Module || module.StartsWith("shop_") && module != "shop_conv_door";
    private static bool Shut(string module) => module is "tl_ground_shutter" or "wl_ground_a";
    private static readonly Vector3 Flatter = new(1, 1, .65f);
    private static float HalfWide(string module) => module == "shop_conv" ? BayWidth : BayWidth / 2;

    /// <summary>
    /// Last of the houses: of two deep fronts at one corner the lesser becomes a shutter, and the bare side of a house is left out as far
    /// up as another face stands before it. Two centimetres in front of the windows of that face it would hide them.
    /// </summary>
    private void MendCorners()
    {
        const float Cell = 12;
        (int, int) Of(Vector3 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Z / Cell));
        var near = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < Modules.Count; i++)
        {
            string m = Modules[i].Module;
            if (!(m.StartsWith("tl_ground") || m.StartsWith("wl_ground") || m.StartsWith("tl_floor") || m.StartsWith("wl_floor") || m is "tl_oriel" or "tl_stair_tower" || Deep(m))) continue;
            var c = Of(Modules[i].Pos);
            if (!near.TryGetValue(c, out var l)) near[c] = l = [];
            l.Add(i);
        }
        IEnumerable<int> Around(Vector3 p) { var (x, z) = Of(p); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (near.TryGetValue((x + a, z + b), out var l)) foreach (int i in l) yield return i; }

        foreach (int i in near.Values.SelectMany(l => l).Order().Where(i => Deep(Modules[i].Module)).ToList())
            foreach (int k in Around(Modules[i].Pos).Where(k => k != i && (Deep(Modules[k].Module) || Shut(Modules[k].Module))).ToList())
            {
                Placement a = Modules[i], b = Modules[k];
                if (!Deep(a.Module) || MathF.Abs(Vector3.Dot(a.Facing, b.Facing)) > .95f) continue;
                var (p, q) = (b.Pos - a.Pos, a.Pos - b.Pos);
                // Each lies behind the other's face, and their ends meet: a corner of a house, not of a yard.
                if (Vector3.Dot(p, a.Facing) > -.1f || Vector3.Dot(q, b.Facing) > -.1f || !Ends(a).Any(u => Ends(b).Any(v => Flat(u - v) < .3f))) continue;
                if (Deep(b.Module))
                {
                    int less = b.Module.StartsWith("shop_") || b.Module == Stairway.Module || a.Module.StartsWith("wl_") && !b.Module.StartsWith("wl_") ? i : k;
                    var was = Modules[less];
                    if (was.Module.StartsWith("shop_") || was.Module == Stairway.Module) continue;      // two rooms side by side have been given their places
                    Modules[less] = was with { Module = was.Module.StartsWith("wl_") ? "wl_ground_a" : "tl_ground_shutter", Scale = Flatter };
                }
                // Even a shutter lies a little deeper than the edge of a shop window is wide.
                else Modules[k] = b with { Scale = Flatter };
            }

        for (int i = 0; i < Masses.Count; i++)
        {
            var m = Masses[i];
            var along = Vector3.Normalize(m.B - m.A);
            Masses[i] = m with { CoverA = Cover(m.A, -along, m), CoverB = Cover(m.B, along, m) };
        }

        static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);
        static Vector3[] Ends(Placement m) { var w = Vector3.Cross(Vector3.UnitY, m.Facing) * HalfWide(m.Module); return [m.Pos - w, m.Pos + w]; }

        // How high the faces that look outwards from this end reach without a gap, over its whole depth.
        float Cover(Vector3 end, Vector3 outwards, Mass m)
        {
            var faces = Around(end + m.Inward * MathF.Min(m.Depth, Cell) / 2).Select(k => Modules[k]).Where(f => Vector3.Dot(f.Facing, outwards) > .995f && Vector3.Dot(f.Pos - end, outwards) is > -.12f and < 1.2f)
                .Select(f => (At: Vector3.Dot(f.Pos - end, m.Inward), Half: HalfWide(f.Module), From: f.Pos.Y, To: f.Pos.Y + (f.Module.Contains("ground") || f.Module.StartsWith("shop_") ? GroundHeight : 3.2f * f.Scale.Y))).ToList();
            if (faces.Count == 0) return float.MinValue;
            float all = float.MaxValue;
            for (float d = .1f; d < m.Depth; d += .5f)
            {
                float top = m.Bottom;
                foreach (var f in faces.Where(f => MathF.Abs(d - f.At) <= f.Half + .06f).OrderBy(f => f.From)) if (f.From <= top + .7f) top = Math.Max(top, f.To);
                if (top <= m.Bottom) return float.MinValue;
                all = Math.Min(all, top);
            }
            return all;
        }
    }
}
