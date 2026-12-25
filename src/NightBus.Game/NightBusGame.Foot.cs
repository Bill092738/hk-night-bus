using System.Numerics;
using Microsoft.Xna.Framework.Input;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>On foot: at the terminus before the ride, and standing in the bus until a seat is chosen.</summary>
public sealed partial class NightBusGame
{
    private const float Reach = 2.7f;

    private Yard? _yard;                    // the terminus, while the player is still outside
    private Stroll? _stroll;
    private Vector3? _stand;                // eyes of the player standing in the aisle
    /// <summary>What the dot is on, in words, and what E does with it.</summary>
    private (string Name, Action Do)? _use;
    private bool _paid;

    private bool OnFoot => _stroll != null || _stand != null || _walk is { To: null };
    /// <summary>The view turns all the way round, not just as far as from a seat.</summary>
    private bool TurnsRound => _stroll != null || _stand != null;

    /// <summary>A free ride begins on the platform. The bus stands there with its doors shut.</summary>
    private void StartOnPlatform()
    {
        _yard = new(_layout);
        _stroll = new(_yard, Yard.Start);
        (_stand, _walk, _paid, _footfalls) = (null, null, false, 0);
        _ride.WaitForPlayer();
        // Looking back at the front of the bus.
        (_yaw, _pitch) = (MathF.PI * .955f, .04f);
        Say(L("走到前門，對準車門按 E 上車", "Walk to the front door, point at it and press E"));
    }

    private void LeaveFoot() => (_yard, _stroll, _stand) = (null, null, null);

    /// <summary>Without all that: in the seat, and off.</summary>
    private void SitAtOnce()
    {
        if (_walk is { To: null } or null) _seat = _seats.Find(s => s.Id == _scene.Seat && !s.Occupied) ?? _seat;
        LeaveFoot();
        (_walk, _yaw, _pitch) = (null, 0, 0);
        _ride.Waiting = null;
    }

    private void Board()
    {
        if (_stroll == null) return;
        _ride.Waiting = true;
        var (eye, _, _) = _stroll.Look(0, _yaw);
        _walk = Walk.Board(eye - new Vector3(0, 0, Yard.BusAt), _yaw);
        LeaveFoot();
        (_yaw, _footfalls, _paid) = (0, 0, false);
    }

    /// <summary>Walk from where one stands in the aisle.</summary>
    private void GoFrom(Vector3 eye, Seat? to)
    {
        _walk = to != null ? Walk.FromAisle(eye, _yaw, to) : Walk.ToOtherDeck(eye, _yaw);
        if (to != null) _seat = to;
        (_stand, _yaw, _footfalls) = (null, 0, 0);
    }

    private void StrollOn(float dt)
    {
        var k = Keyboard.GetState();
        bool on = IsActive && !_panel && !_o.Unattended;
        float ahead = 0, aside = 0;
        if (on)
        {
            ahead = (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up) ? 1 : 0) - (k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down) ? 1 : 0);
            aside = (k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right) ? 1 : 0) - (k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left) ? 1 : 0);
        }
        if (_o.Board) ahead = Lead(dt);
        if (_stroll == null) return;
        _stroll.Update(dt, _yaw, ahead, aside, on && (k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift)));
        if (_stroll.Footfalls != _footfalls) { _footfalls = _stroll.Footfalls; _sound.Footstep(_settings, false); }
    }

    // ---- a guided walk for clips and checks: --board ----

    private static readonly Vector2[] Trail = [new(-2.72f, 58), new(-2.78f, 53.8f), new(-3.02f, 52.3f), new(-2.55f, 51.2f)];
    private int _ledTo;

    private float Lead(float dt)
    {
        var at = _stroll!.At;
        if (_ledTo < Trail.Length && Vector2.Distance(at, Trail[_ledTo]) < .3f) _ledTo++;
        // At the end of it, face the door.
        var to = _ledTo < Trail.Length ? Trail[_ledTo] - at : new(1, -.15f);
        float turn = MathF.IEEERemainder(MathF.Atan2(to.X, to.Y) - _yaw, 2 * MathF.PI);
        _yaw += Math.Clamp(turn, -dt * 1.8f, dt * 1.8f);
        if (_ledTo < Trail.Length) return Math.Abs(turn) < .6f ? 1 : 0;
        _pitch += (-.12f - _pitch) * Math.Min(1, dt * 3);
        if (Math.Abs(turn) < .05f) { Aim(true); _use?.Do(); }
        return 0;
    }

    /// <summary>What the dot is on.</summary>
    private void Aim(bool roam)
    {
        (_looking, _use) = (null, null);
        if (_outside || _eye != null || _walk != null || !roam) return;
        if (_stroll != null)
        {
            var (eye, _, _) = _stroll.Look(0, _yaw);
            var ray = Ray.Looking(eye - new Vector3(0, 0, Yard.BusAt), _yaw, _pitch);
            if (ray.Box(Walk.FrontDoor.Lo, Walk.FrontDoor.Hi) is < Reach) _use = (L("上車", "Get on"), Board);
            else if (ray.Box(Walk.RearDoor.Lo, Walk.RearDoor.Hi) is < Reach) _use = (L("落車門", "Exit only"), () => Say(L("請由前門上車", "Please get on at the front")));
            return;
        }
        var from = _stand ?? _seat.Eye;
        bool upper = from.Y > 2.9f;
        var look = Ray.Looking(from, _yaw, _pitch);
        _looking = look.Seat(_seats.Where(s => s.Deck == (upper ? "upper" : "lower")), _stand == null ? _seat : null);
        if (_stand is { } stand)
        {
            var (lo, hi) = upper ? Walk.UpperStairs : Walk.LowerStairs;
            // The stairs hide the seats behind them.
            if (look.Box(lo, hi) is { } near && (_looking is not { } s || near < Vector3.Distance(from, new(s.X, s.Y + .6f, s.Z)))) { _looking = null; _use = (upper ? L("落樓梯", "Downstairs") : L("上樓梯", "Upstairs"), () => GoFrom(stand, null)); return; }
        }
        if (_looking is { } seat) _use = (L("坐這裡", "Sit here"), () => Sit(seat));
    }
}
