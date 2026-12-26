using System.Numerics;
using NightBus.Core;

namespace NightBus.Site;

/// <summary>What crosses over ordinary streets, in few faces: footbridges with their stairs, and flyovers.</summary>
public static partial class Street
{
    private static void Bridges(StreetLayout l)
    {
        Vector3 stone = new(.20f, .195f, .185f), up = Vector3.UnitY, white = new(.92f, 1, .86f);
        foreach (var b in l.Footbridges)
        {
            var f = l.Path.At(b.S); Vector3 wide = f.Right * (b.Right - b.Left), deep = f.Forward * (2 * Route.BridgeHalf), at = f.At(b.Left, 0) with { Y = 0 } - deep / 2, back = -deep / 2;
            Vector3 paint = (b.Seed % 4) switch { 0 => new(.24f, .22f, .17f), 1 => new(.10f, .17f, .13f), 2 => new(.12f, .16f, .21f), _ => new(.20f, .20f, .19f) };
            foreach (float y in (float[])[b.Y - .02f, b.Y + 2.6f]) Face(at + up * y, wide, deep, stone * .6f, Kind.Plain);
            foreach (var side in (Vector3[])[default, deep]) { Face(at + side + up * (b.Y - .72f), wide, up * .84f, paint, Kind.Plain); Face(at + side + up * (b.Y + .2f), wide, up * .85f, paint * .8f, Kind.Plain); }
            if (!l.Route.Dark(b.S))
                for (float x = 1.5f; x < b.Right - b.Left - 1; x += 3.2f) { Vector3 c = at + deep / 2 + f.Right * x + up * (b.Y + 2.45f); Face(c - f.Right * .6f - f.Forward * .06f, f.Right * 1.2f, f.Forward * .12f, white, Kind.Glow, 5); Light(c, 5, 1, 0); }
            for (float x = 0; x < b.Right - b.Left + .1f; x += 2) Face(at + f.Right * x + up * b.Y, f.Right * .08f, up * 2.6f, new(.12f, .13f, .13f), Kind.Plain);
            if (!b.Stairs) continue;
            float run = Route.BridgeFloor * StreetLayout.StairRun + 1.3f;
            foreach (float x in (float[])[b.Left, b.Right - StreetLayout.StairWidth])
            {
                Vector3 head = f.At(x, 0, b.Way * Route.BridgeHalf) with { Y = b.Y }, down = f.Forward * (b.Way * run) - up * (b.Y - .1f), over = f.Right * StreetLayout.StairWidth;
                Face(head, over, down, stone, Kind.Plain);
                foreach (var e in (Vector3[])[default, over]) Face(head + e - up * .2f, down, up * 1.1f, paint, Kind.Plain);
                Post(head + over / 2, b.Y);
            }
            if (l.Route.Highway is { } h) foreach (float x in (float[])[h.Middle(b.S), h.DeckLeft(b.S) - .75f, h.DeckRight(b.S) + .75f]) Post(f.At(x, 0) with { Y = b.Y - .7f }, b.Y - .7f);
            void Post(Vector3 top, float high) { Vector3 foot = top - up * high, i = f.Right * .28f, j = f.Forward * .4f; Face(foot - i - j, 2 * i, up * high, stone, Kind.Plain); Face(foot - i - j, 2 * j, up * high, stone, Kind.Plain); Face(foot + i - j, 2 * j, up * high, stone, Kind.Plain); }
        }
        foreach (var j in l.Route.Junctions.Where(j => j.Flyover))
        {
            var f = l.Path.At(j.S); const float Far = StreetLayout.FlyoverFar, Half = StreetLayout.FlyoverHalf, Low = StreetLayout.FlyoverLow, Top = StreetLayout.FlyoverTop;
            Vector3 At(float x, float y, float z) => f.At(x, 0, z) with { Y = y };
            Vector3 wide = f.Right * (2 * Far);
            Face(At(-Far, Low, -2.1f), wide, f.Forward * 4.2f, stone * .6f, Kind.Plain); Face(At(-Far, Top, -Half), wide, f.Forward * (2 * Half), stone * .4f, Kind.Plain);
            foreach (int s in (int[])[-1, 1]) { Face(At(-Far, Low, 2.1f * s), wide, f.Forward * (.5f * s) + up * .75f, stone * .7f, Kind.Plain); Face(At(-Far, Low + .75f, 2.6f * s), wide, f.Forward * (1.1f * s) + up * .05f, stone * .6f, Kind.Plain); Face(At(-Far, Low + .8f, Half * s), wide, up * 1.15f, stone, Kind.Plain); }
            foreach (float x in (float[])[-52, -32, -13.5f, 13.5f, 32, 52]) { Face(At(x - .75f, 0, -.48f), f.Right * 1.5f, up * Low, stone * .8f, Kind.Plain); foreach (float e in (float[])[-.75f, .75f]) Face(At(x + e, 0, -.48f), f.Forward * .96f, up * Low, stone * .8f, Kind.Plain); }
            foreach (float x in StreetLayout.FlyoverLamps) Face(At(x - .34f, Low - .06f, -.12f), f.Right * .68f, f.Forward * .24f, new(1, .52f, .14f), Kind.Glow, 7);
        }
    }
}
