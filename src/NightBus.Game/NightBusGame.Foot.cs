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
        _stroll = new(_yard, _o.Block ? StreetLayout.BlockTour[0] : _hub ? Terminus.Arrival : Terminus.ByLaneZero);
        (_stand, _walk, _paid, _footfalls, _ledTo, _keyLed, _unlocking) = (null, null, false, 0, 0, 0, null);
        (_homeHints, _landings) = (false, 0);
        foreach (var h in _yard.Homes) h.Locked &= !_street.Unlocked;
        _ride = NewRide();
        _ride.WaitForPlayer();
        // Looking back at the front of the bus, or down the platforms with the board on the right.
        (_yaw, _pitch) = _hub ? (MathF.PI * -.965f, .02f) : (MathF.PI * .955f, .04f);
        Say(_hub ? L("每輛巴士一個故事。資訊板上有月台，跟着地上的線走", "Every bus is a story. The board shows the bays; follow the lines on the ground") : L("走到前門，對準車門按 E 上車", "Walk to the front door, point at it and press E"));
        if (_o.Taxi is { } taxi) StartAtTaxi(taxi - 1);
        if (_o.Stairs) (_stroll, _yaw, _pitch) = (new(_yard, new(-27.6f, 65.2f)), -1.9f, 0);
        if (_o.Flat && _o.WhichFlat > 0 && _o.Eye == null) { var up = _yard.Homes[_o.WhichFlat].Stair; (_stroll, _yaw, _pitch) = (new(_yard, up.Place(0, -1.4f)), MathF.Atan2(up.Into.X, up.Into.Y), 0); }
        if (_o.Room && RoomHome is { } room) { room.Locked = false; (_stroll, _yaw, _pitch) = (new(_yard, room.Stair.Place(-2.2f, 1.9f)), _o.Yaw == 0 ? .6f : _o.Yaw * MathF.PI / 180, _o.Pitch * MathF.PI / 180); }
        if (_o.Shop is { } visit) (_stroll, _yaw, _pitch) = (new(_yard, Visit(visit)[0]), visit is ShopKind.Bakery or ShopKind.Convenience ? -2.2f : -.3f, 0);
        if (_o.Eye != null) (_yaw, _pitch) = (_o.Yaw * MathF.PI / 180, _o.Pitch * MathF.PI / 180);
    }

    /// <summary>The room one stands in at the terminus, as a box that was a bus: stretched to fit.</summary>
    private BusPose? Roof
    {
        get
        {
            if (_stroll == null || _changing || _yard == null) return null;
            var o = _yard.Origin;
            if (Yard.Inside(_stroll.At) is { } shop) return new(o.At(StreetLayout.TerminusLeft - 3, .1f, shop.At), o.Forward * (1.27f / shop.Half), Vector3.UnitY, o.Right * 2, 0, 0);
            if (_yard.Climb(_stroll.At) == null) return null;
            var stair = _yard.Stairs.First(s => s.Level(_stroll.At) != null);
            Vector3 way = o.Right * stair.Into.X + o.Forward * stair.Into.Y;
            // With the flat it is all one: from the wall across to the right side of the stairs, and out to the glass.
            if (stair.Flat is { } flat) { var c = stair.Place((Flat.Far + Stairway.Half) / 2, (5.77f - flat.Pane) / 2); return new(o.At(c.X, .1f, c.Y), Vector3.Cross(way, Vector3.UnitY) * (2.54f / (Stairway.Half - Flat.Far)), Vector3.UnitY * .6f, way * (12.1f / (5.77f + flat.Pane)), 0, 0); }
            var at = stair.Place((Stairway.Left + Stairway.Half) / 2, 3);
            return new(o.At(at.X, .1f, at.Y), Vector3.Cross(way, Vector3.UnitY) * 1.4f, Vector3.UnitY * .7f, way * 2, 0, 0);
        }
    }
    private bool _doorOpens;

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
        else if (_o.Eye == null && (_o.Board || _changing && _o.Transfer)) ahead = Lead(dt);
        if (_stroll == null) return;
        _stroll.Update(dt, _yaw, ahead, aside, on && (k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift)));
        if (_yard?.Door is { } door && door.Opening != _doorOpens) { _doorOpens = door.Opening; _sound.ShopDoor(_settings, _doorOpens); }
        if (_changing) { if (_stroll.Footfalls != _footfalls) { _footfalls = _stroll.Footfalls; _sound.Footstep(_settings, false); } return; }
        if (_stroll.Landings != _landings) { _landings = _stroll.Landings; _sound.Footstep(_settings, true); }
        // The bus one is nearest to is the one that is drawn with everything; the others are parked.
        int near = _depot.Select(d => d.Lane).MinBy(i => Terminus.Walk(_stroll.At, i) - (i == _lane ? .6f : 0));
        if (near != _lane) Drive(near);
        if (_stroll.Footfalls != _footfalls) { _footfalls = _stroll.Footfalls; _sound.Footstep(_settings, false); }
    }

    private static readonly Vector2[] StairTrail = [.. new (float Aside, float Deep)[] { (0, -.8f), (0, 5.15f), (-.91f, 5.15f), (-.91f, 1.80f), (-.91f, 5.0f), (0, 5.15f), (0, -.6f) }.Select(p => new Vector2(StreetLayout.TerminusLeft - p.Deep, 64.5f + p.Aside))];

    /// <summary>Up the stairs and all round the flat: --flat. It opens the door on the landing.</summary>
    private Vector2[] FlatTrail()
    {
        var home = _yard!.Homes[_o.WhichFlat];
        (float Aside, float Deep)[] up = [(0, -.8f), (0, 5.15f), (-.91f, 5.15f), (-.91f, 1.92f)], down = [(-2.1f, 1.9f), (-.91f, 1.90f), (-.91f, 5.15f), (0, 5.15f), (0, -.6f)];
        (float Aside, float Deep)[] trail = home.Bath == null
            ? [.. up, (-1.9f, 1.90f), (-2.3f, .9f), (-2.75f, 0), (-2.6f, 1.6f), (-3.1f, 2.9f), (-3.1f, 4.9f), (-3.1f, 2.7f), .. down]
            : [.. up, (-2.0f, 1.90f), (-2.2f, .95f), (-3.4f, .87f), (-2.2f, .90f), (-2.35f, 2.3f), (-3.2f, 2.75f), (-3.1f, 3.5f), (-3.1f, 4.6f), (-3.1f, 2.9f), (Flat.Bath, 2.9f), (Flat.Bath + .02f, 4.3f), (Flat.Bath, 2.9f), .. down];
        return [.. trail.Select(p => home.Stair.Place(p.Aside, p.Deep))];
    }

    /// <summary>A walk into a shop for a clip: --shop. It begins outside.</summary>
    private static Vector2[] Visit(ShopKind kind)
    {
        var s = HomeShop.Of(kind);
        return kind switch
        {
            ShopKind.Ramen => [new(-27.4f, 86), new(-28.2f, 88), s.Place(-.62f, .9f), s.Place(-.72f, -.4f), s.Place(-.92f, -1.4f), s.Place(-1.12f, -3.4f)],
            ShopKind.Izakaya => [new(-26.6f, 57), s.Place(1.05f, 1.0f), s.Place(1.05f, -.35f), s.Place(.52f, -1.1f), s.Place(.52f, -4.9f)],
            ShopKind.Bakery => [new(-27.4f, 77.6f), s.Place(-.87f, 1.3f), s.Place(-.87f, -.8f), s.Place(-.62f, -1.5f), s.Place(-.62f, -3.45f), s.Place(-.1f, -3.55f)],
            _ => [new(-27.3f, 73.2f), s.Place(1.05f, 2.2f), s.Place(1.0f, -.75f), s.Place(.82f, -1.4f), s.Place(1.0f, -3.4f), s.Place(.25f, -4.27f), s.Place(-.05f, -4.27f)],
        };
    }

    // ---- a guided walk for clips and checks: --board ----

    private int _ledTo;
    private float _keyLed;
    private int Goal => _o.Bay is { } c ? Terminus.Bays - 1 - (c - 'A') : 0;

    private float Lead(float dt)
    {
        var at = _stroll!.At;
        float door = Terminus.Stop(Goal) + BusStop.FrontDoor, kerb = Terminus.Kerb(Goal);
        Vector2[] Trail = _changing ? PlatformTrail : _o.Flat ? FlatTrail() : _o.Stairs ? StairTrail : _o.Shop is { } visit ? Visit(visit)[1..] : _o.Block ? StreetLayout.BlockTour : _o.Tour ? StreetLayout.LaneTour : [.. _hub ? Terminus.Path(Goal).Skip(1) : [new(kerb - .9f, door + 5)], new(kerb - .55f, door + .1f)];
        if (_ledTo < Trail.Length && Vector2.Distance(at, Trail[_ledTo]) < (_o.Tour ? .6f : .3f)) _ledTo++;
        if ((_o.Tour || _o.Stairs || _o.Shop != null) && _ledTo == Trail.Length) return 0;
        if (_o.Flat && _yard!.Homes[_o.WhichFlat] is var home)
        {
            if (_ledTo == 4 && home.Locked)
            {
                // As somebody would do it by hand: open the bag, find the keys, take them out, use them.
                float was = _keyLed; _keyLed += dt; bool At(float t) => was < t && _keyLed >= t;
                if (At(.5f)) OpenBag(); if (At(1.1f)) TurnBag(_bag.Pick(1)); if (At(1.9f)) TakeOut(); if (At(3.2f) && KeyFits is { } fits) UseKeys(fits);
                return 0;
            }
            if (_ledTo == 4 && !home.Door.Opening) TurnDoor(home);
            if (home.Door is { Opening: true, Open: < .98f }) return 0;
            if (_ledTo == 14 && home.Bath is { } bath) { if (!bath.Opening) TurnBath(home); if (bath.Open < .98f) return 0; }
        }
        // At first a look back at the bus that is leaving.
        if (_changing && _changeAge < 9 && _ledTo == Trail.Length) { float back = MathF.IEEERemainder(1.15f - _yaw, 2 * MathF.PI); _yaw += Math.Clamp(back, -dt * 1.2f, dt * 1.2f); return 0; }
        // At the end of it, face the door.
        var to = _ledTo < Trail.Length ? Trail[_ledTo] - at : new(1, -.15f);
        float turn = MathF.IEEERemainder(MathF.Atan2(to.X, to.Y) - _yaw, 2 * MathF.PI);
        _yaw += Math.Clamp(turn, -dt * 1.8f, dt * 1.8f);
        if (_o.Stairs && _yard!.Climb(at) is { } here) _pitch += (Math.Clamp((_yard.Ground(at + Vector2.Normalize(to) * .4f) - here) * 1.1f, -.42f, .25f) - _pitch) * Math.Min(1, dt * 3);
        if (_ledTo < Trail.Length) return Math.Abs(turn) < .6f ? 1 : 0;
        _pitch += (-.12f - _pitch) * Math.Min(1, dt * 3);
        if (Math.Abs(turn) < .05f) { Aim(true); _use?.Do(); }
        return 0;
    }

    /// <summary>In the room over the lane. There the words along the edge are put away until H asks for them, and Space is for jumping.</summary>
    private bool AtHome => !_atTitle && !_changing && _stroll is { } s && _yard?.Homes.Any(h => h.Plan.Keyed && h.Holds(s.At)) == true;
    private bool _homeHints;
    private bool Labels => _homeHints || !AtHome || _page != Page.None || _bag.Open;
    private int _landings;

    // ---- the door with a lock: turning the key takes as long as it takes to read the room behind it ----

    private const float KeySeconds = 1.55f;
    private Loader? _opening;
    private float _keyAge;
    private Yard.Home? _unlocking;

    /// <summary>The keys are in the hand, before a door they fit.</summary>
    private Yard.Home? KeyFits => _bag is { Held: true, Current: { } thing } && thing == Thing.Keys && _opening == null && _stroll is { } s ? _yard?.Homes.FirstOrDefault(h => h.Locked && h.Beside(s.At)) : null;

    private void UseKeys(Yard.Home home)
    {
        _bag.Shut(); _sound.Key(_settings);
        (_unlocking, _keyAge) = (home, 0);
        var street = _street;
        _opening = new(l => { if (!street.Unlocked) street.Unlock(l, GraphicsDevice); });
    }

    private void KeyTurns(float dt)
    {
        if (_opening == null) return;
        _keyAge += dt;
        if (_o.Unattended && _keyAge >= KeySeconds) _opening.Finish();
        if (!_opening.Pump(2) || _keyAge < KeySeconds) return;
        _opening = null;
        // Whoever has gone away meanwhile finds it unlocked.
        if (_unlocking is not { } home || _yard?.Homes.Contains(home) != true) return;
        home.Locked = false;
        if (_stroll != null && home.Turn(_stroll.At)) { _lever = 1; _sound.Home(_settings, "knob", .30f); }
    }

    private void TurnDoor(Yard.Home home)
    {
        if (home.Plan.Keyed) _lever = 1;
        if (home.Locked) { _sound.Home(_settings, "knob", .26f); Say(L("鎖着。記不起是哪一把鑰匙了", "Locked. I can't recall which key it is")); }
        else if (home.Turn(_stroll!.At)) { if (home.Plan.Keyed && home.Door.Opening) _sound.Home(_settings, "knob", .30f); else _sound.HouseDoor(_settings, home.Door.Opening); }
    }

    private void TurnBath(Yard.Home home)
    {
        if (home.TurnBath(_stroll!.At)) _sound.HouseDoor(_settings, home.Bath!.Opening);
    }

    /// <summary>The dot is on this door, from its hinge to its edge.</summary>
    private bool Points(Vector3 eye, (Vector2 A, Vector2 B) leaf)
    {
        var (a, b) = leaf; const float Thick = .06f, Low = Stairway.Top, High = Stairway.Top + 2;
        return Ray.Looking(eye, _yaw, _pitch).Box(new(Math.Min(a.X, b.X) - Thick, Low, Math.Min(a.Y, b.Y) - Thick), new(Math.Max(a.X, b.X) + Thick, High, Math.Max(a.Y, b.Y) + Thick)) is < Reach;
    }

    private bool AimAtFlatDoor(Vector3 eye)
    {
        var at = _stroll!.At;
        if (_yard?.Homes.FirstOrDefault(h => h.BesideBath(at)) is { } inside && Points(eye, inside.BathLeaf))
        {
            _use = (inside.Bath!.Opening ? L("關門", "Shut the door") : L("開門", "Open the door"), () => TurnBath(inside));
            return true;
        }
        if (_yard?.Homes.FirstOrDefault(h => h.Beside(at)) is not { } home || !Points(eye, home.Leaf)) return false;
        if (home == _unlocking && _opening != null) return true;
        _use = (home.Door.Opening ? L("關門", "Shut the door") : L("開門", "Open the door"), () => TurnDoor(home));
        return true;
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
            if (AimInRoom() || AimAtFlatDoor(eye) || AimAtCab(eye)) return;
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
