using System.Collections.Concurrent;
using System.Text.Json;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>
/// The window beside the workbench, --remote: it shows what is asked for on standard input, so that the next place or line does not
/// need another start of the game. Nothing is saved, and it closes when the workbench does.
/// </summary>
public sealed partial class NightBusGame
{
    private BlockingCollection<PreviewOrder>? _orders;

    /// <summary>Starts listening and waits for the first order, because the first street is to be the right one.</summary>
    private PreviewOrder? Listen()
    {
        var orders = _orders = [];
        new Thread(() =>
        {
            while (Console.In.ReadLine() is { } line)
                try { if (JsonSerializer.Deserialize<PreviewOrder>(line, RouteFile.Json) is { } o) orders.Add(o); }
                catch (JsonException e) { Console.Error.WriteLine(e.Message); }
            orders.CompleteAdding();
        }) { IsBackground = true }.Start();
        return orders.TryTake(out var first, Timeout.Infinite) ? first : null;
    }

    /// <summary>True if the street changes, or the game is to end.</summary>
    private bool TakeOrder()
    {
        if (_orders == null) return false;
        if (_orders.IsCompleted) { Exit(); return true; }
        PreviewOrder? last = null;
        while (_orders.TryTake(out var o)) last = o;        // only the newest counts
        if (last == null) return false;
        Follow(last);
        return true;
    }

    private void Follow(PreviewOrder o)
    {
        _settings.English = o.English;
        (_page, _atTitle, _log, _panel, _hold, _outside, _eye, _brightness) = (Page.None, false, false, false, null, false, null, false);
        _trail.Clear();
        _sound.Hush();
        if (o.Story != null) { Tell(o.Story, line: o.Line); return; }
        _story = null;
        var route = o.Route ?? RouteMaker.Make(o.Seed);
        if (route.Problems() is { Count: > 0 } wrong) { Console.Error.WriteLine(string.Join("; ", wrong)); return; }
        float end = route.Stops[^1].S;
        // The bus waits a little before a place somebody is sent to look at.
        float? at = o.Eye is { } e ? Math.Clamp(e[0] - 60, Route.TerminusStop, end) : o.At is { } s ? Math.Clamp(s, Route.TerminusStop, end) : null;
        (_eye, _yaw, _pitch) = (o.Eye, o.Yaw * MathF.PI / 180, 0);
        Open(new Scene { Seed = o.Seed, Route = route, At = at, Seat = _o.Seat, Roam = true });
    }
}
