using System.Numerics;

namespace NightBus.Core;

/// <summary>A bare lamp on a wall of the back lanes. Cold ones are fluorescent.</summary>
public readonly record struct Bulb(Vector3 Pos, Vector3 Out, bool Cold);

/// <summary>
/// The left side of the terminus: a pavement like any other, with shops, flower beds and street furniture, and two lanes too
/// narrow for a car that lead between the houses. They meet behind: one can walk all the way round a block of houses in there,
/// past a small yard, and come out by the other lane. It is the same on every street, as home should be. Places are X metres
/// right of the way of the bus and Y along it, like everything at the terminus.
/// </summary>
public sealed partial class StreetLayout
{
    public readonly record struct Passage(float X0, float X1, float Y0, float Y1);

    /// <summary>Where one can walk. Every measure is a whole number of shopfronts, so that the walls close.</summary>
    public static readonly Passage[] Passages =
    [
        new(-40, TerminusLeft, 48, 51),         // the lane on the left, seen from the buses
        new(-40, TerminusLeft, 78, 81),         // the one on the right
        new(-43, -40, 48, 81),                  // from one to the other behind the first houses
        new(-61, -43, 48, 51),                  // straight on, to a dead end
        new(-55, -52, 51, 69),                  // round the block
        new(-58, -52, 69, 78),                  // the yard
        new(-52, -43, 72, 75),                  // and back
    ];
    /// <summary>What stands between them.</summary>
    public static readonly Passage[] Blocks =
    [
        new(-75, TerminusLeft, -60, 48), new(-40, TerminusLeft, 51, 78), new(-43, TerminusLeft, 81, 120), new(-52, -43, 75, 120), new(-52, -43, 51, 72),
        new(-75, -52, 78, 120), new(-75, -58, 69, 78), new(-75, -55, 51, 69), new(-75, -61, 48, 51),
    ];
    public static readonly (string Name, string English)[] LaneNames = [("晾衫巷", "Long Sam Lane"), ("貓尾里", "Mau Mei Lane")];
    /// <summary>In on the left, round the block and out on the right.</summary>
    public static readonly Vector2[] LaneTour = [new(-29.2f, 49.5f), new(-41, 49.4f), new(-52.6f, 49.5f), new(-53.5f, 52), new(-53.4f, 68.5f), new(-53.6f, 73.2f), new(-46, 73.4f), new(-41.6f, 74), new(-41.5f, 79), new(-33, 79.6f), new(-28.6f, 79.4f), new(-24, 77.6f)];
    public List<Bulb> Bulbs { get; } = [];
    private const ulong Home = 2005;

    private void BuildLanes()
    {
        var o = Path.At(0);
        Vector3 P(float x, float y, float up = 0) => o.At(x, up, y);
        Vector3 east = o.Right, west = -o.Right, north = o.Forward, south = -o.Forward;
        int blade = 0, fascia = 0;
        // Signs in a fixed order, so that no two alike hang near each other.
        int[] wide = [0, 12, 9, 10, 4, 15, 6, 8, 14, 3, 5, 13, 2, 7, 11, 1], tall = [5, 0, 8, 4, 10, 9, 13, 6, 15, 1, 12, 7];
        float Near(Vector3 c) => Math.Clamp(Vector3.Dot(c - o.Pos, o.Forward), 0, SeafrontTo);
        int Fascia(Vector3 at, Vector3 facing)
        {
            int cell = wide[fascia++ % wide.Length];
            Signs.Add(new(SignKind.Fascia, false, cell, 0, Near(at), 99, 3.18f, 2.8f, .7f, at + facing * .42f + Vector3.UnitY * 3.18f, facing, Vector3.Cross(Vector3.UnitY, facing), false));
            return cell;
        }
        void Blade(Vector3 at, Vector3 facing, float up, float w = 1.1f, bool flicker = false)
        {
            var c = at + facing * (.35f + w / 2) + Vector3.UnitY * (up + w * 2); var normal = Vector3.Cross(Vector3.UnitY, facing);
            Signs.Add(new(SignKind.Blade, true, tall[blade++ % tall.Length], 0, Near(at), 99, c.Y, w, w * 4, c, normal, Vector3.Cross(Vector3.UnitY, normal), flicker));
        }

        // ---- the row along the pavement, from the lane outwards to the waterfront road and back to the way in
        void House(float y, int bays, int floors, ShopKind? shop = null, int bay = 0)
        {
            var r = Rand.For(Home, Layer.Lane, (int)y + 500);
            float width = bays * BayWidth; var mid = P(TerminusLeft, y + width / 2);
            var inside = shop is { } kind ? new Shop(kind, -1, -1, bay, y, P(TerminusLeft, y + (bay + Shop.BaysOf(kind) / 2f) * BayWidth, KerbHeight + .02f), east) : default;
            int palette = r.Int(0, 6);
            Front(mid, east, bays, floors, 3.2f, palette, District.OldTown, 5.6f, ref r, north, (b, lit, q) => y + b * BayWidth is not (51 or 81) && (lit || q.Percent(35)) ? Fascia(mid + north * ((b - (bays - 1) / 2f) * BayWidth), east) : -1, inside);
            Masses.Add(new(mid - north * (width / 2), mid + north * (width / 2), west, 0, GroundHeight, 5.6f, palette));
            if (r.Percent(60)) Blade(mid, east, 3.9f + r.Int(0, 20) * .1f, flicker: r.Percent(12));
        }
        foreach (var (y, bays, floors) in ((float, int, int)[])[(102, 2, 7), (93, 3, 5), (81, 2, 6), (51, 2, 7), (42, 2, 6), (33, 3, 5), (27, 2, 13), (18, 3, 6), (12, 2, 8), (3, 3, 5), (-3, 2, 12), (-12, 3, 7), (-18, 2, 5), (-27, 3, 6), (-33, 2, 14), (-42, 3, 6)]) House(y, bays, floors);
        // Where they are is in HomeShop.All.
        House(87, 2, 12, ShopKind.Ramen, 1); House(72, 2, 6, ShopKind.Bakery); House(63, 3, 5, ShopKind.Convenience, 1); House(57, 2, 14, ShopKind.Izakaya);
        // Next door to the convenience store one can walk up to the first floor.
        int door = Modules.FindIndex(m => m.Module == "tl_ground_stair" && Vector3.Distance(m.Pos, P(TerminusLeft, 64.5f)) < .1f);
        Modules[door] = Modules[door] with { Module = Stairway.Module };

        // ---- the walls of the lanes. A letter for each ground floor: s shop, x shutter, d stairs, D stairs one can climb, w a wall with a pipe
        void Wall(float x, float y, Vector3 along, Vector3 facing, string ground, int floors, float deep, int key, float floor = 3.2f)
        {
            int n = ground.Length; var r = Rand.For(Home, Layer.Lane, key); int palette = r.Int(0, 6);
            Vector3 from = P(x, y);
            for (int b = 0; b < n; b++)
            {
                var at = from + along * ((b + .5f) * BayWidth);
                string module = ground[b] switch { 's' => "wl_ground_b", 'S' => "tl_ground_shop", 'x' => "tl_ground_shutter", 'd' => "tl_ground_stair", 'D' => Stairway.Module, _ => "wl_ground_a" };
                int cell = ground[b] is 'S' ? Fascia(at, facing) : -1;
                Modules.Add(new(module, at, facing, Vector3.One, palette, 100, r.Int(0, 9999)) { Goods = cell + 1 });
                for (int k = 0; k < floors; k++)
                {
                    string m = r.Pick((string[])["wl_floor_a", "tl_floor_a", "wl_floor_c", "tl_floor_c", "wl_floor_b"]);
                    float out_ = r.Percent(30) ? r.Int(1, 3) * .1f : 0;
                    var place = at + facing * out_ + Vector3.UnitY * (GroundHeight + k * floor);
                    Modules.Add(new(m, place, facing, new(1, floor / 3.2f, 1), palette, 48, r.Int(0, 9999)));
                    if (out_ > 0) Masses.Add(new(place - along * (BayWidth / 2), place + along * (BayWidth / 2), -facing, place.Y, place.Y + floor, out_, palette) { Raised = true });
                }
                Modules.Add(new("tl_roof", at + Vector3.UnitY * (GroundHeight + floors * floor), facing, Vector3.One, palette, 0, r.Int(0, 9999)));
            }
            if (deep > 0) Masses.Add(new(from, from + along * (n * BayWidth), -facing, 0, GroundHeight + floors * floor, deep, palette));
        }
        // The lane on the left, the way straight on and its end.
        Wall(-40, 51, east, south, "wxd", 7, 0, 1); Wall(-61, 48, east, north, "wDsxxswSwx", 6, 6, 2); Wall(-61, 51, east, south, "xw", 5, 6, 3); Wall(-61, 48, north, east, "d", 8, 6, 4);
        // The lane on the right.
        Wall(-40, 78, east, north, "DxS", 6, 0, 5); Wall(-43, 81, east, south, "wsxw", 6, 6, 6);
        // Behind the first houses, and both sides of the block.
        Wall(-40, 51, north, west, "xsd", 6, 3.2f, 7); Wall(-40, 60, north, west, "wxSxsw", 7, 3.2f, 8);
        Wall(-43, 51, north, east, "sxwd", 5, 4.4f, 9); Wall(-43, 63, north, east, "Sxs", 8, 4.4f, 10); Wall(-43, 75, north, east, "xw", 6, 4.4f, 11);
        Wall(-52, 51, north, west, "wxdx", 5, 4.4f, 12); Wall(-52, 63, north, west, "sxw", 8, 4.4f, 13);
        Wall(-52, 51, east, south, "xsx", 5, 0, 14); Wall(-52, 72, east, north, "xdw", 8, 0, 15);
        Wall(-52, 75, east, south, "wsx", 6, 6, 16);
        // Round the block and the yard.
        Wall(-55, 51, north, east, "xwsDxw", 6, 6, 17); Wall(-58, 69, east, north, "x", 6, 0, 18); Wall(-58, 69, north, east, "dSx", 5, 6, 19); Wall(-58, 78, east, south, "sx", 7, 6, 20); Wall(-52, 75, north, west, "w", 6, 0, 21);

        // ---- light, wires and what people have put out
        void Lamp(float x, float y, Vector3 out_, bool cold, float up = 2.9f) => Bulbs.Add(new(P(x, y, up) + out_ * .34f, out_, cold));
        Lamp(-34.4f, 48, north, false); Lamp(-41.5f, 48, north, true); Lamp(-48.6f, 51, south, false); Lamp(-57.4f, 51, south, true); Lamp(-61, 49.5f, east, false, 3.0f);
        Lamp(-36.6f, 81, south, true); Lamp(-41.5f, 81, south, false); Lamp(-43, 59.6f, east, false); Lamp(-40, 66.4f, west, true); Lamp(-46.4f, 75, south, false);
        Lamp(-55, 56.6f, east, true); Lamp(-52, 65.4f, west, false); Lamp(-58, 72, east, false); Lamp(-54, 78, south, true);
        {
            var r = Rand.For(Home, Layer.Lane, 300);
            void Across(Vector3 a, Vector3 b, Vector3 along, float length)
            {
                for (float d = r.Range(.4f, 1.6f); d < length; d += r.Range(1.0f, 2.6f)) Wires.Add(new(a + along * d + Vector3.UnitY * r.Range(3.9f, 8.6f), b + along * Math.Clamp(d + r.Range(-1.8f, 1.8f), 0, length) + Vector3.UnitY * r.Range(3.9f, 8.6f), r.Range(.12f, .5f)));
                // A bundle that somebody has pinned along the wall, sagging from hook to hook.
                for (float d = 0; d < length - .5f; d += 3) for (int k = 0; k < 3; k++) Wires.Add(new(a + along * d + Vector3.UnitY * (3.72f + k * .05f), a + along * Math.Min(d + 3, length) + Vector3.UnitY * (3.72f + k * .04f), .10f + k * .05f));
            }
            Across(P(-61, 48.3f), P(-61, 50.7f), east, 30); Across(P(-43, 78.3f), P(-43, 80.7f), east, 12); Across(P(-42.7f, 48), P(-40.3f, 48), north, 33);
            Across(P(-54.7f, 51), P(-52.3f, 51), north, 18); Across(P(-52, 72.3f), P(-52, 74.7f), east, 9); Across(P(-57.7f, 69), P(-52.3f, 69), north, 9);
        }
        Blade(P(-37, 48), north, 3.7f, .72f); Blade(P(-40, 62), west, 3.8f, .72f); Blade(P(-43, 70), east, 3.7f, .72f, true); Blade(P(-37.2f, 78), north, 3.8f, .72f); Blade(P(-58, 73.4f), east, 3.9f, .8f);

        void Put(string what, float x, float y, Vector3 facing, float scale = 1, float up = KerbHeight) => Modules.Add(new(what, P(x, y, up), facing, new(scale), 0, 100, (int)MathF.Abs(x * 31 + y * 17)));
        for (int i = 0; i < 2; i++)
        {
            // Nothing on wheels gets in here.
            float y = i == 0 ? 49.5f : 79.5f;
            foreach (float e in (float[])[-.75f, .75f]) Put("dt_bollard", TerminusLeft + .35f, y + e, east);
            Modules.Add(new("street_plate", P(TerminusLeft + .62f, y + 2.25f, 2.95f), east, Vector3.One, 0, 0, Junctions.Count + i));
        }
        Put("shrine", -60.2f, 49.5f, east); Put("bed_small", -56.8f, 76.6f, south); Put("ph_plastic_monobloc_chair_01", -55.3f, 77.2f, Vector3.Normalize(south + east * .3f)); Put("dt_stool", -57.5f, 74.9f, east); Put("dt_fold_table", -57.75f, 70.6f, east);
        Put("dt_bicycle", -52.35f, 76.6f, west); Put("dt_plant", -52.35f, 70.2f, west); Put("dt_plant", -52.35f, 71.0f, west, .8f); Put("ph_utility_box_02", -44.3f, 50.65f, south);
        for (int k = 0; k < 4; k++) Put("ph_plastic_crate_02", -42.65f, 53.2f, east, 1, KerbHeight + k * .245f);
        for (int k = 0; k < 2; k++) Put("ph_plastic_crate_02", -42.65f, 53.8f, Vector3.Normalize(east + north * .2f), 1, KerbHeight + k * .245f);
        Put("ph_trashbag", -40.4f, 58.6f, west); Put("ph_trashbag", -40.45f, 59.2f, west, .85f); Put("ph_metal_trash_can", -40.5f, 60.0f, west); Put("dt_bucket_broom", -42.72f, 62.2f, east); Put("ph_cardboard_box_01", -40.35f, 71.0f, west); Put("ph_cardboard_box_01", -40.4f, 71.6f, Vector3.Normalize(west + north * .4f));
        Put("dt_stool", -42.65f, 68.4f, east); Put("ph_hand_truck", -42.6f, 76.8f, east); Put("dt_plant", -48.4f, 74.7f, south); Put("dt_plant", -49.2f, 74.7f, south, .85f); Put("ph_trashbag", -54.6f, 52.4f, east); Put("ph_metal_trash_can", -54.5f, 60.4f, east);
        Put("dt_bucket_broom", -52.3f, 58.0f, west); Put("ph_plastic_monobloc_chair_01", -54.5f, 64.4f, east); Put("ph_cardboard_box_01", -58.6f, 48.4f, north); Put("ph_cardboard_box_01", -59.1f, 48.45f, north); Put("dt_poster", -38.4f, 50.95f, south); Put("dt_notice_rent", -47.4f, 48.06f, north, 1, 1.2f);
        foreach (var (x, y, facing, who, umbrella) in ((float, float, Vector3, int, bool)[])[(-34.8f, 48.8f, Vector3.Normalize(east + north * .4f), 6, true), (-42.3f, 65.6f, east, 3, false), (-54.2f, 74.6f, Vector3.Normalize(south + west * .4f), 9, false), (-45.4f, 73.0f, Vector3.Normalize(west + north * .2f), 1, true)])
            Modules.Add(new(umbrella ? "ped_umbrella" : "ped", P(x, y, KerbHeight), facing, Vector3.One, who, 0, 40 + who));

        // ---- the pavement and the wide part of it
        Put("bed_long", -21.6f, 83.6f, south); Put("bed_round", -24.6f, 67.4f, east); Put("bed_round", -11.8f, 86.8f, south, .82f);
        Put("dt_bin", -28.0f, 65.2f, east); Put("dt_bin", -17.2f, 83.6f, south); Put("dt_postbox", -28.5f, 82.6f, east); Put("dt_phone", -30.35f, 96.6f - 3.2f, east); Put("dt_hydrant_y", -28.0f, 56.6f, east); Put("dt_minibus", -29.3f, Terminus.Front - .5f, north);
        Put("dt_bicycle", -30.55f, 76.4f, north); Put("dt_plant", -30.6f, 55.2f, east); Put("dt_plant", -30.6f, 54.4f, east, .85f);
        foreach (var (what, y) in ((string, float)[])[("dt_menu_board", 37.2f), ("dt_plant", 31.4f), ("dt_poster", 24.2f), ("dt_stool", 20.1f), ("dt_plant", 13.4f), ("dt_notice_rent", 8.6f), ("dt_bucket_broom", 1.5f), ("dt_plant", -6.4f)]) Put(what, TerminusLeft + (what is "dt_poster" or "dt_notice_rent" or "dt_menu_board" ? .05f : .3f), y, east, 1, what == "dt_notice_rent" ? 1.2f : KerbHeight);
        // People do not stand in a flower bed.
        Modules.RemoveAll(m => m.Module is "ped" or "ped_umbrella" && Beds.Any(b => MathF.Abs(Vector3.Dot(m.Pos - o.Pos, o.Right) - b.X) < b.HalfX + .4f && MathF.Abs(Vector3.Dot(m.Pos - o.Pos, o.Forward) - b.Y) < b.HalfY + .4f));
    }

    /// <summary>The flower beds, for whoever walks into one.</summary>
    public static readonly (float X, float Y, float HalfX, float HalfY)[] Beds = [(-21.6f, 83.6f, 3.2f, 1.15f), (-24.6f, 67.4f, 1.5f, 1.5f), (-11.8f, 86.8f, 1.23f, 1.23f), (-56.8f, 76.6f, 1.2f, .75f)];
}
