using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>Getting off at an interchange, and going on with the bus in front.</summary>
public sealed partial class NightBusGame
{
    private Transfer? _transfer;
    private bool _changing;                 // on foot on the platform of the interchange; _stroll walks there
    private bool _gettingOff;               // on the way from the seat to the platform
    private bool _toldToChange;
    private float _changeAge;

    /// <summary>In one's seat at the interchange, with the doors open.</summary>
    private bool CanGetOff => _story == null && _transfer != null && _ride.AtTransfer && _ride.Doors > .9f && _ride.StaysFor > 3 && _walk == null && !OnFoot && !_outside && _eye == null;

    private void GetOff()
    {
        if (!CanGetOff) return;
        _ride.Waiting = true;       // the driver waits until one is out
        (_walk, _gettingOff, _footfalls, _use) = (Walk.GetOff(_seat), true, 0, null);
    }

    /// <summary>Out of the door: from here on that bus is somebody else's.</summary>
    private void OnPlatform()
    {
        _transfer!.GotOff(_ride);
        _yard = new(_layout, _scene.Route.Highway!);
        _stroll = new(_yard, new(Walk.Off.X, Walk.Off.Z - Transfer.Behind));
        (_walk, _gettingOff, _changing, _boarding, _footfalls, _ledTo, _changeAge) = (null, false, true, null, 0, 0, 0);
        _yaw = MathF.IEEERemainder(_yaw - MathF.PI / 2, 2 * MathF.PI);
        string number = _scene.Route.Number;
        Say(L($"這輛車先開走。要繼續坐，就上前面那輛 {number}", $"This bus goes on without you. The {number} in front takes you further"));
    }

    private void ChangeOn(float dt)
    {
        if (_transfer == null) return;
        _transfer.Update(dt, _ride, _cars.Allows);
        _changeAge += dt;
        if (CanGetOff && !_toldToChange) { _toldToChange = true; Say(L("轉車站　按 F 下車，換前面那輛", "Interchange. Press F to get off and change to the bus in front")); }
        if (!_o.Transfer) return;
        // A clip does it all by itself.
        if (CanGetOff && _ride.StaysFor < Transfer.StaySeconds - 4) GetOff();
    }

    /// <summary>The way along the platform for a clip: first a look round at the bus that leaves.</summary>
    private Vector2[] PlatformTrail => _changeAge < 9 ? [new(-3.0f, -19)] : [new(-3.0f, -19), new(-2.62f, -12), new(-2.62f, 2), new(-2.6f, BusStop.FrontDoor + .1f)];

    private void AimOnPlatform(Vector3 eye)
    {
        var ray = Ray.Looking(eye, _yaw, _pitch);
        if (ray.Box(Walk.FrontDoor.Lo, Walk.FrontDoor.Hi) is < Reach) _use = (L("上車　", "Get on: ") + $"{_scene.Route.Number}　{L(_scene.Route.Destination, _scene.Route.Stops[^1].English)}", BoardAgain);
        else if (ray.Box(Walk.RearDoor.Lo, Walk.RearDoor.Hi) is < Reach) _use = (L("落車門", "Exit only"), () => Say(L("請由前門上車", "Please get on at the front")));
    }

    private void BoardAgain()
    {
        if (_stroll == null) return;
        var (eye, _, _) = _stroll.Look(0, _yaw);
        _walk = Walk.Board(eye, _yaw);
        LeaveFoot();
        (_yaw, _footfalls, _paid, _use) = (0, 0, false, null);
    }

    /// <summary>The other buses at the interchange, on the way they take through it.</summary>
    private void DriveOthers()
    {
        if (_transfer == null) return;
        foreach (var other in (Transfer.Other?[])[_transfer.Front, _transfer.Left])
        {
            if (other is not { } o) continue;
            Vector3 On(float s) { var f = _layout.Path.At(s); return f.At(o.Passing ? _transfer.Out(s) : 0, 0); }
            Vector3 a = On(o.S + Transfer.Axle), b = On(o.S - Transfer.Axle), ahead = Vector3.Normalize(a - b), right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY)), at = (a + b) / 2;
            _traffic.Add(new("bus", new(at, right, Vector3.Cross(right, ahead), ahead, o.S, o.Speed), Current.CabinLight, Livery: LiveryOf(_home), Blind: "dest", Door: o.Doors));
            _street.Moving.Add(new(at + ahead * 6.2f + Vector3.UnitY * .75f, ahead, new Vector3(1, .9f, .72f) * 3.2f, 0, .32f, o.S));
            _street.Moving.Add(new(at - ahead * 6.2f + Vector3.UnitY * 1.0f, -ahead, new Vector3(1, .05f, .03f) * 1.0f, 0, .3f, o.S));
        }
    }
}
