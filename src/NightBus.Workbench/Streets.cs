using System.Numerics;
using NightBus.Core;
using Route = NightBus.Core.Route;

namespace NightBus.Workbench;

/// <summary>What a street is to have. Null does not matter.</summary>
public sealed record Wanted(ulong From = 1, string? Road = null, int? Lanes = null, bool? Roundabout = null, bool? Interchange = null, bool? Tunnel = null, bool? Flyover = null, bool? Footbridge = null, int? Turns = null, int? MinStops = null);

public sealed record Place(string Kind, float S, string Name, string English, float X, float Z, int Side = 0);

public static class Streets
{
    public const int Scan = 3000, Most = 40;

    public static string Road(Route r) => r.Highway is not { } h ? "streets" : h.Level ? "trunk" : "expressway";
    private static int Turns(Route r) => r.Junctions.Count(j => j.Turn != Turn.None);

    public static object Find(Wanted w)
    {
        bool Fits(Route r) => (w.Road == null || w.Road == Road(r)) && (w.Lanes == null || r.Highway?.Lanes == w.Lanes)
            && (w.Roundabout == null || w.Roundabout == (r.Highway is { RoundFrom: true } or { RoundTo: true })) && (w.Interchange == null || w.Interchange == (r.Highway?.HasInterchange == true))
            && (w.Tunnel == null || w.Tunnel == (r.Highway?.HasTunnel == true)) && (w.Flyover == null || w.Flyover == r.Junctions.Any(j => j.Flyover)) && (w.Footbridge == null || w.Footbridge == r.Footbridges.Count > 0)
            && (w.Turns == null || w.Turns == Turns(r)) && (w.MinStops == null || r.Stops.Count >= w.MinStops);
        var found = new List<object>();
        ulong seed = w.From, end = w.From + Scan;
        // In slices, so that an easy wish does not have to wait for all of them.
        while (seed < end && found.Count < Most)
        {
            ulong first = seed; int n = (int)Math.Min(250, end - seed);
            var routes = new Route[n];
            Parallel.For(0, n, i => routes[i] = RouteMaker.Make(first + (ulong)i));
            for (int i = 0; i < n && found.Count < Most; i++, seed++) if (Fits(routes[i])) found.Add(new { seed, number = routes[i].Number, destination = routes[i].Destination, english = routes[i].Stops[^1].English, length = routes[i].Length });
        }
        return new { found, next = seed };
    }

    /// <summary>A street as the page shows it: facts, a plan, what stands where, and what is wrong.</summary>
    public static object Describe(ulong seed, Route r)
    {
        var problems = r.Problems();
        if (problems.Count > 0) return new { seed, route = r, problems = problems.Select(p => Words.Of(p)) };
        var l = new StreetLayout(seed, r);
        problems.AddRange(LayoutCheck.Run(l).Distinct());
        var h = r.Highway;
        Place At(string kind, float s, string name = "", string english = "", int side = 0) { var p = l.Path.At(s).Pos; return new(kind, s, name, english, p.X, p.Z, side); }
        var places = new List<Place> { At("walled", r.WalledFrom) };
        places.AddRange(r.Stops.Select(b => At(b.Major ? "major" : "stop", b.S, b.Name, b.English)));
        places.AddRange(r.Junctions.Select(j => At(j.Turn switch { Turn.Left => "left", Turn.Right => "right", _ => j.Flyover ? "flyover" : j.Signals ? "signals" : "side" }, j.S, j.Name, j.English)));
        places.AddRange(r.Footbridges.Select(b => At("footbridge", b)));
        places.AddRange(r.Happenings.Select(e => At(e.Kind.ToString().ToLowerInvariant(), e.S)));
        if (h != null)
        {
            places.Add(At(h.Level ? "trunk" : "expressway", h.From, h.Level ? "" : h.Name, h.Level ? "" : h.English));
            places.Add(At("wideend", h.To));
            if (h.RoundFrom) places.Add(At("roundabout", h.From + Roundabout.Span / 2f));
            if (h.RoundTo) places.Add(At("roundabout", h.To - Roundabout.Span / 2f));
            if (h.HasInterchange) places.Add(At("interchange", h.Interchange));
            if (h.HasTunnel) places.AddRange([At("tunnel", h.TunnelFrom), At("tunnelend", h.TunnelTo)]);
        }
        places.AddRange(l.Shops.Select(x => At(x.Kind.ToString().ToLowerInvariant(), x.S, side: x.Side)));
        foreach (var m in l.Modules.Where(m => m.Module == Stairway.Module))
        {
            int near = Enumerable.Range(0, r.Length).MinBy(s => Vector3.DistanceSquared(l.Path.At(s).Pos, m.Pos)); var f = l.Path.At(near);
            places.Add(new("stairs", near, "", "", m.Pos.X, m.Pos.Z, Vector3.Dot(m.Pos - f.Pos, f.Right) < 0 ? -1 : 1));
        }
        return new
        {
            seed, route = r, problems = problems.Select(p => Words.Of(p)),
            facts = new { length = r.Length, stops = r.Stops.Count, turns = Turns(r), road = Road(r), lanes = h?.Lanes ?? 0, houses = l.Plots.Count, signs = l.Signs.Count, shops = l.Shops.Count, modules = l.Modules.Count },
            places = places.OrderBy(p => p.S),
            // x, z and the way it looks, every two metres.
            path = Enumerable.Range(0, r.Length / 2 + 1).SelectMany(i => { var f = l.Path.At(i * 2); return (float[])[Round(f.Pos.X), Round(f.Pos.Z), MathF.Round(f.Forward.X, 3), MathF.Round(f.Forward.Z, 3)]; }),
            wide = h == null ? null : Enumerable.Range(0, (h.To - h.From) / 4 + 1).SelectMany(i => { float s = Math.Min(h.From + i * 4, h.To); return (float[])[s, Round(h.DeckLeft(s)), Round(h.DeckRight(s))]; }),
            houses = l.Masses.Where(m => !m.Raised).SelectMany(m => { var b = m.Inward * m.Depth; return new[] { m.A, m.B, m.B + b, m.A + b }.SelectMany(v => (float[])[Round(v.X), Round(v.Z)]); }),
        };
    }

    private static float Round(float v) => MathF.Round(v, 1);
}
