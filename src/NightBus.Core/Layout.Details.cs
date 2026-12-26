using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// Small things along the street that nothing else depends on: hydrants, bins, posts, signs. Runs after everything else and
/// draws from Layer.Detail only, so a new detail never moves what is already there. Modules are named dt_*.
/// </summary>
public sealed partial class StreetLayout
{
    /// <summary>Metres from the kerb edge to the middle of kerbside furniture.</summary>
    private const float Kerbside = .42f;

    private void BuildDetails()
    {
        // Road traffic signs facing oncoming drivers (-f.Forward), 10-15 m before each junction, at most two per junction.
        // Placed before bins/bollards so safety signs get priority near junctions.
        foreach (var j in Route.Junctions)
        {
            float baseS = j.Signals ? j.StopLine : j.S - j.Extent;
            if (j.Signals)
            {
                string leftSign = j.Turn == Turn.Left ? "dt_sign_turn_left" : "dt_sign_crossing";
                TryFacing(leftSign, baseS - 11.5f, -1, .45f, 301);
                TryFacing("dt_sign_no_stop", baseS - 10.5f, 1, .45f, 302);
            }
            else
            {
                TryFacing(j.Turn == Turn.Left ? "dt_sign_turn_left" : "dt_sign_oneway", baseS - 11.0f, -1, .45f, 303);
                TryFacing("dt_sign_no_stop", baseS - 12.0f, 1, .45f, 304);
            }
        }

        // Red pillar hydrants for fresh water (away from the harbour stretch).
        Along(50, 1, (s, side, r) => { if (s >= 200) Kerbed("dt_hydrant", s, side, .5f, seed: r.Int(0, 9999)); });

        // Yellow seawater pillar hydrants near the harbour (108-200 m).
        Along(45, 2, (s, side, r) => { if (s < 200) Kerbed("dt_hydrant_y", s, side, .5f, seed: r.Int(0, 9999)); });

        // Short galvanized steel bollards (H2246A) in clusters of 2 or 3 spaced 1.5 m apart.
        Along(100, 3, (s, side, r) =>
        {
            int count = r.Int(2, 3);
            for (int k = 0; k < count; k++) Kerbed("dt_bollard", s + k * 1.5f, side, .30f, seed: r.Int(0, 9999));
        });

        // Precast concrete bollards (H2247) in old town and walled block.
        Along(85, 4, (s, side, r) =>
        {
            int count = r.Int(1, 2);
            for (int k = 0; k < count; k++) Kerbed("dt_bollard_c", s + k * 1.5f, side, .32f, seed: r.Int(0, 9999));
        });

        // Deep purple cylindrical FEHD street litter bins (2001-2005 era).
        Along(60, 5, (s, side, r) => Kerbed("dt_bin", s, side, .45f, seed: r.Int(0, 9999)));

        // Green cast-iron pillar post boxes: one or two along the whole street.
        int postboxes = 0;
        Along(180, 6, (s, side, r) => { if (postboxes < 2 && Kerbed("dt_postbox", s, side, .55f, seed: r.Int(0, 9999))) postboxes++; });

        // Hand-painted green minibus stop signs on recycled wheel rims: one or two along the street.
        int minibuses = 0;
        Along(170, 7, (s, side, r) => { if (minibuses < 2 && Kerbed("dt_minibus", s, side, .50f, toRoad: true, seed: r.Int(0, 9999))) minibuses++; });

        // One official taxi stand sign near the first side-street mouth.
        foreach (var j in Route.Junctions)
        {
            int side = j.Opens(1) ? 1 : j.Opens(-1) ? -1 : 0;
            if (side == 0) continue;
            if (Kerbed("dt_taxi_stand", j.FarCrossing + Junction.CrossingWidth + 3.5f, side, .5f, toRoad: true, seed: 801)
                || Kerbed("dt_taxi_stand", j.StopLine - 4.0f, side, .5f, toRoad: true, seed: 802))
                break;
        }

        // Telephone booths against closed shutter walls: one or two left by 2005 (old town where pavement is wider).
        int phones = 0;
        Along(45, 9, (s, side, r) => { if (phones < 2 && DistrictAt(s) == District.OldTown && AtShutter("dt_phone", s, side, .48f, .65f, .48f, seed: r.Int(0, 9999))) phones++; });

        // Wall-side street clutter: only against closed shutters so nothing clips into shop glass or display boxes.
        Along(40, 10, (s, side, r) => AtShutter("dt_poster", s, side, .03f, .45f, .38f, seed: r.Int(0, 9999)));
        Along(55, 11, (s, side, r) => AtShutter("dt_notice_rent", s, side, .03f, .35f, .22f, seed: r.Int(0, 9999)));
        Along(60, 12, (s, side, r) => AtShutter("dt_menu_board", s, side, .04f, .45f, .30f, seed: r.Int(0, 9999)));
        Along(40, 13, (s, side, r) => AtShutter("dt_plant", s, side, .22f, .35f, .30f, seed: r.Int(0, 9999)));
        Along(50, 14, (s, side, r) => AtShutter("dt_stool", s, side, .24f, .35f, .25f, seed: r.Int(0, 9999)));
        Along(55, 15, (s, side, r) => AtShutter("dt_bucket_broom", s, side, .22f, .35f, .25f, seed: r.Int(0, 9999)));
        Along(70, 16, (s, side, r) => AtShutter("dt_fold_table", s, side, .18f, .55f, .45f, seed: r.Int(0, 9999)));
        Along(55, 17, (s, side, r) => AtShutter("dt_bicycle", s, side, .26f, .85f, .90f, seed: r.Int(0, 9999)));

        // Tactile paving along the kerb at both crossings of signalised junctions (inside Reserved, so add directly).
        foreach (var j in Route.Junctions)
        {
            if (!j.Signals) continue;
            foreach (float c in (float[])[j.NearCrossing, j.FarCrossing])
                foreach (int side in (int[])[-1, 1])
                    for (float s = c + .20f; s < c + Junction.CrossingWidth - .05f; s += .40f)
                    {
                        var f = Path.At(s);
                        var at = f.At((RoadHalf(s) + .28f) * side, KerbHeight);
                        if (Modules.Any(m => m.Module == "signal_ped" && (m.Pos.X - at.X) * (m.Pos.X - at.X) + (m.Pos.Z - at.Z) * (m.Pos.Z - at.Z) < .35f * .35f)) continue;
                        Modules.Add(new("dt_tactile", at, f.Right * -side, Vector3.One, 0, 100, 0));
                    }
        }

        // Terminus corners: an inspector's bicycle and a timetable beside the regulator's office, planters on the promenade.
        var o = Path.At(0);
        Modules.Add(new("dt_bicycle", o.At(TerminusLeft + 2.6f, KerbHeight, 63.75f), o.Forward, Vector3.One, 0, 100, 901));
        Modules.Add(new("dt_timetable", o.At(TerminusLeft + 3.4f, KerbHeight, 59.8f), o.Right, Vector3.One, 0, 100, 902));
        foreach (float s in (float[])[18, 46, 72])
            Modules.Add(new("dt_planter", o.At(11.75f, KerbHeight, s), -o.Right, Vector3.One, 0, 100, 910 + (int)s));
    }

    private bool TryFacing(string module, float s, int side, float room, int seed)
    {
        for (float d = 0; d <= 5f; d += .5f)
            if (Facing(module, s - d, side, room, seed)) return true;
        return false;
    }

    /// <summary>Stands a traffic sign by the kerb facing oncoming traffic (-f.Forward).</summary>
    private bool Facing(string module, float s, int side, float room, int seed = 0)
    {
        if (s < SeafrontTo + 4 || s > Length - 12) return false;
        var f = Path.At(s);
        var at = f.At((RoadHalf(s) + Kerbside) * side, KerbHeight);
        if (!Room(s, side, at, room)) return false;
        Modules.Add(new(module, at, -f.Forward, Vector3.One, 0, 100, seed));
        return true;
    }

    /// <summary>Tries about every so many metres on either side of the street. Give every kind its own key.</summary>
    private void Along(int every, int key, Action<float, int, Rand> put)
    {
        for (int i = 0; SeafrontTo + 6 + (i + 1) * every < Length - 12; i++)
            foreach (int side in (int[])[-1, 1])
            {
                var r = Rand.For(Seed, Layer.Detail, key * 10000 + i, side);
                put(SeafrontTo + 6 + i * every + r.Int(0, every - 1), side, r);
            }
    }

    /// <summary>Stands something by the kerb, facing the houses' side of the pavement or the road. Does nothing and returns false if there is no room.</summary>
    private bool Kerbed(string module, float s, int side, float room, bool toRoad = false, int palette = 0, int seed = 0)
    {
        var f = Path.At(s);
        var at = f.At((RoadHalf(s) + Kerbside) * side, KerbHeight);
        if (!Room(s, side, at, room)) return false;
        Modules.Add(new(module, at, f.Right * (toRoad ? -side : side), Vector3.One, palette, 100, seed));
        return true;
    }

    /// <summary>Stands something against a closed shutter bay, clear of lit shop windows and their outside display boxes.</summary>
    private bool AtShutter(string module, float s, int side, float depth, float room, float halfWide, int palette = 0, int seed = 0)
    {
        var f = Path.At(s);
        var at = f.At((FacadeX(DistrictAt(s)) - depth) * side, KerbHeight);
        // Must sit fully inside a shutter bay (3 m wide) on this side of the street.
        bool onShutter = Modules.Any(m =>
        {
            if (m.Module is not ("tl_ground_shutter" or "wl_ground_a")) return false;
            var d = at - m.Pos;
            float along = Vector3.Dot(d, Vector3.Cross(Vector3.UnitY, m.Facing));
            float outW = Vector3.Dot(d, m.Facing);
            float half = BayWidth * m.Scale.X / 2 - halfWide - .08f;
            return half > 0 && outW >= -.05f && outW <= .75f && Math.Abs(along) <= half;
        });
        if (!onShutter) return false;
        return AtWall(module, s, side, depth, room, palette, seed);
    }

    /// <summary>Stands something against the houses, facing the road.</summary>
    private bool AtWall(string module, float s, int side, float depth, float room, int palette = 0, int seed = 0)
    {
        var f = Path.At(s);
        var at = f.At((FacadeX(DistrictAt(s)) - depth) * side, KerbHeight);
        if (!Room(s, side, at, room)) return false;
        Modules.Add(new(module, at, f.Right * -side, Vector3.One, palette, 100, seed));
        return true;
    }

    /// <summary>Not in an opening, a bend, a stop, a crossing, road works or a shop's door, and nothing else within reach.</summary>
    private bool Room(float s, int side, Vector3 at, float room)
        => !Opening(s, side, 1.5f) && !Reserved(s, side) && !Route.Bends(s, 2) && !Works(s, side) && !ByShop(s, side, .4f)
        && !Alleys.Any(a => a.Side == side && Math.Abs(a.S - s) < a.Width / 2 + room)
        && !Modules.Any(m => OnGround(m.Module) && (m.Pos.X - at.X) * (m.Pos.X - at.X) + (m.Pos.Z - at.Z) * (m.Pos.Z - at.Z) < (room + .45f) * (room + .45f));

    private static bool OnGround(string m) => m.StartsWith("ph_") || m.StartsWith("dt_") || m.StartsWith("ped") || m is "lamp" or "stop_pole" or "shelter" or "queue_rail" or "kerb_rail" || m.StartsWith("signal") || m.StartsWith("works");
}