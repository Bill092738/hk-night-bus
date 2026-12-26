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
    private bool TurnsRound => _cab == null && (_stroll != null || _stand != null);

    /// <summary>On foot at the terminus. The buses stand there with their doors shut. For a story one arrives by the board, for the free ride by its bus.</summary>
    private void StartOnPlatform()
    {
        (_lane, _boarding, _boarded, _cab, _cabWalk) = (_home, null, null, null, null);
        _yard = new(_layout, Buses());
        _stroll = new(_yard, _hub ? Terminus.Arrival : Terminus.ByLaneZero);
        (_stand, _walk, _paid, _footfalls, _ledTo) = (null, null, false, 0, 0);
        _ride = NewRide();
        _ride.WaitForPlayer();
        // Looking back at the front of the bus, or down the platforms with the board on the right.
        (_yaw, _pitch) = _hub ? (MathF.PI * -.965f, .02f) : (MathF.PI * .955f, .04f);
        Say(_hub ? L("每輛巴士一個故事。資訊板上有月台，跟着地上的線走", "Every bus is a story. The board shows the bays; follow the lines on the ground") : L("走到前門，對準車門按 E 上車", "Walk to the front door, point at it and press E"));
        if (_o.Taxi is { } taxi) StartAtTaxi(taxi - 1);
        if (_o.Ramen) (_stroll, _yaw, _pitch) = (new(_yard, new(-27.4f, 86)), -.3f, 0);
    }

    private void LeaveFoot() => (_yard, _stroll, _stand, _cab, _cabWalk, _changing) = (null, null, null, null, null, false);

    /// <summary>Without all that: in the seat, and off. From the platform it is the nearest bus.</summary>
    private void SitAtOnce()
    {
        if (_gettingOff) { _walk?.Skip(); return; }
        if (_stroll != null && !_changing && _depot.Find(d => d.Lane == _lane) is not { Story: null }) { if (_depot.Find(d => d.Lane == _lane) is { Story: { } story }) Choose(story, () => Tell(story)); return; }
        if (_boarding is { Story: { } on }) { TakeStory(on); return; }
        if (_walk is { To: null } or null) _seat = _seats.Find(s => s.Id == _scene.Seat && !s.Occupied) ?? _seat;
        LeaveFoot();
        (_walk, _yaw, _pitch) = (null, 0, 0);
        _ride.Waiting = null;
    }

    private void Board(Departure bus)
    {
        if (_stroll == null) return;
        Drive(bus.Lane);
        _boarding = bus;
        _ride.Waiting = true;
        var (eye, _, _) = _stroll.Look(0, _yaw);
        _walk = Walk.Board(eye - InLane(bus.Lane), _yaw);
        LeaveFoot();
        (_yaw, _footfalls, _paid, _use) = (0, 0, false, null);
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
        bool on = IsActive && !_panel && !_bag.Open && !_o.Unattended;
        float ahead = 0, aside = 0;
        if (on)
        {
            ahead = (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up) ? 1 : 0) - (k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down) ? 1 : 0);
            aside = (k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right) ? 1 : 0) - (k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left) ? 1 : 0);
        }
        if (_o.Board && _o.Taxi is { } taxi) { if (_cabAge is > 1.5f and < 2) EnterCab(taxi - 1); }
        else if (_o.Board || _changing && _o.Transfer) ahead = Lead(dt);
        if (_stroll == null) return;
        _stroll.Update(dt, _yaw, ahead, aside, on && (k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift)));
        if (_changing) { if (_stroll.Footfalls != _footfalls) { _footfalls = _stroll.Footfalls; _sound.Footstep(_settings, false); } return; }
        // The bus one is nearest to is the one that is drawn with everything; the others are parked.
        int near = _depot.Select(d => d.Lane).MinBy(i => Terminus.Walk(_stroll.At, i) - (i == _lane ? .6f : 0));
        if (near != _lane) Drive(near);
        if (_stroll.Footfalls != _footfalls) { _footfalls = _stroll.Footfalls; _sound.Footstep(_settings, false); }
    }

    // ---- a guided walk for clips and checks: --board ----

    private int _ledTo;
    private int Goal => _o.Bay is { } c ? Terminus.Bays - 1 - (c - 'A') : 0;

    private float Lead(float dt)
    {
        var at = _stroll!.At;
        float door = Terminus.Stop(Goal) + BusStop.FrontDoor, kerb = Terminus.Kerb(Goal);
        Vector2[] Trail = _changing ? PlatformTrail : _o.Ramen ? [new(-28.2f, 88), new(StreetLayout.TerminusLeft + .9f, StreetLayout.RamenAt - .62f), new(StreetLayout.TerminusLeft - .4f, StreetLayout.RamenAt - .72f), new(StreetLayout.TerminusLeft - 1.4f, StreetLayout.RamenAt - .92f), new(StreetLayout.TerminusLeft - 3.4f, StreetLayout.RamenAt - 1.12f)] : _o.Tour ? StreetLayout.LaneTour : [.. _hub ? Terminus.Path(Goal).Skip(1) : [new(kerb - .9f, door + 5)], new(kerb - .55f, door + .1f)];
        if (_ledTo < Trail.Length && Vector2.Distance(at, Trail[_ledTo]) < (_o.Tour ? .6f : .3f)) _ledTo++;
        if ((_o.Tour || _o.Ramen) && _ledTo == Trail.Length) return 0;
        // At first a look back at the bus that is leaving.
        if (_changing && _changeAge < 9 && _ledTo == Trail.Length) { float back = MathF.IEEERemainder(1.15f - _yaw, 2 * MathF.PI); _yaw += Math.Clamp(back, -dt * 1.2f, dt * 1.2f); return 0; }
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
        if (_cab != null) { AimInCab(); return; }
        if (_stroll != null)
        {
            var (eye, _, _) = _stroll.Look(0, _yaw);
            if (_changing) { AimOnPlatform(eye); return; }
            if (AimAtCab(eye)) return;
            foreach (int lane in Buses())
            {
                var ray = Ray.Looking(eye - InLane(lane), _yaw, _pitch);
                bool front = ray.Box(Walk.FrontDoor.Lo, Walk.FrontDoor.Hi) is < Reach;
                if (!front && ray.Box(Walk.RearDoor.Lo, Walk.RearDoor.Hi) is not < Reach) continue;
                var bus = _depot.Find(d => d.Lane == lane);
                if (bus == null) _use = (L("暫停載客", "Not in service"), () => Say(L("這輛車今晚不開", "This bus does not run tonight")));
                else if (!front) _use = (L("落車門", "Exit only"), () => Say(L("請由前門上車", "Please get on at the front")));
                else if (bus.Story is { } id) _use = (L("上車　", "Get on: ") + $"{bus.Number}　{Title(id)}", () => Choose(id, () => Board(bus)));
                else _use = (L("上車　", "Get on: ") + $"{bus.Number}　{About(bus)}", () => Board(bus));
                return;
            }
            var board = Terminus.Board;
            if (Ray.Looking(eye, _yaw, _pitch).Box(new(board.X - .1f, .8f, board.Y - 1.7f), new(board.X + .1f, 2.9f, board.Y + 1.7f)) is < 4) _use = (L("班次總表", "All departures"), () => Into(Page.Stories));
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
