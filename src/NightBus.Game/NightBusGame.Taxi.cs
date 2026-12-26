using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>The taxi stand: getting into the back of a taxi and out again. The taxis do not go anywhere yet.</summary>
public sealed partial class NightBusGame
{
    private int? _cab;                      // the taxi the player sits in, or is getting into or out of; on foot otherwise, _stroll stays
    private Walk? _cabWalk;                 // on the way in or out
    private bool _cabOut;                   // out rather than in
    private readonly float[] _cabDoors = new float[Cab.Stand.Length], _cabLamps = new float[Cab.Stand.Length];
    private int _driverSays;
    private float _cabAge;

    private void EnterCab(int taxi)
    {
        if (_stroll == null || _cab != null) return;
        var (eye, _, _) = _stroll.Look(0, _yaw);
        (_cab, _cabOut, _footfalls, _use, _cabAge) = (taxi, false, 0, null, 0);
        _cabWalk = Walk.IntoTaxi(Cab.Into(taxi, eye), MathF.IEEERemainder(_yaw - Cab.Heading, 2 * MathF.PI));
        _yaw = 0;
        _sound.CarDoor(_settings, true);
    }

    private void LeaveCab()
    {
        if (_cab == null || _cabWalk != null) return;
        (_cabWalk, _cabOut, _footfalls, _use) = (Walk.OutOfTaxi(), true, 0, null);
        _sound.CarDoor(_settings, true);
    }

    /// <summary>Doors, lamps and whoever is on the way in or out.</summary>
    private void CabOn(float dt)
    {
        _cabAge += dt;
        for (int i = 0; i < _cabDoors.Length; i++)
        {
            // Open while somebody is between the kerb and the seat.
            bool open = _cab == i && _cabWalk is { Done: false } w && (_cabOut ? w.Look(0).Eye.X > -1.25f || _cabDoors[i] < .5f : w.Look(0).Eye.X < -.50f);
            float before = _cabDoors[i];
            _cabDoors[i] = Math.Clamp(before + (open ? dt : -dt) / Cab.DoorSeconds, 0, 1);
            if (before > 0 && _cabDoors[i] == 0) _sound.CarDoor(_settings, false);
            // The lamp comes on with the door and fades when it is shut; a little stays on for a passenger.
            float lamp = _cabDoors[i] > .02f ? 1 : _cab == i ? .42f : .07f;
            _cabLamps[i] += (lamp - _cabLamps[i]) * (1 - MathF.Exp(-dt / (lamp > _cabLamps[i] ? .08f : .7f)));
        }
        if (_o.Board && _cabWalk == null && _cabAge > 12) LeaveCab();      // a clip shows both ways
        if (_cab is not { } taxi || _cabWalk is not { } walk) return;
        // Nobody climbs through a shut door.
        if (!(_cabOut && _cabDoors[taxi] < .85f && walk.Look(0).Eye.X > -.70f)) walk.Update(dt);
        float back = MathF.Exp(-dt * 1.1f); _yaw *= back; _pitch *= back;
        if (walk.Footfalls != _footfalls) { _footfalls = walk.Footfalls; _sound.Footstep(_settings, false); }
        if (!walk.Done) return;
        _cabWalk = null;
        if (!_cabOut) { Say(L("對準車門按 E 下車", "Point at the door and press E to get out")); return; }
        SetDown(taxi);
    }

    /// <summary>Back on the kerb beside the taxi.</summary>
    private void SetDown(int taxi)
    {
        var at = Cab.OutOf(taxi, Cab.Beside);
        _stroll = new(_yard!, new(at.X, at.Z));
        _yaw = MathF.IEEERemainder(_yaw - MathF.PI / 2 + Cab.Heading, 2 * MathF.PI);
        (_cab, _cabWalk, _footfalls) = (null, null, 0);
    }

    private void AimInCab()
    {
        if (_cabWalk != null) return;
        var ray = Ray.Looking(Cab.Eye, _yaw, _pitch);
        if (ray.Box(Cab.Driver.Lo, Cab.Driver.Hi) != null) _use = (L("跟司機說話", "Talk to the driver"), Driver);
        else if (ray.Box(Cab.Door.Lo, Cab.Door.Hi) != null) _use = (L("下車", "Get out"), LeaveCab);
    }

    private void Driver()
    {
        (string, string)[] lines =
        [
            ("司機：還沒到交更的時候，先坐一會吧。", "Driver: My shift has not begun yet. Sit for a while."),
            ("司機：這麼大雨，坐在車裡總比站在外面好。", "Driver: In this weather it is better in here than out there."),
            ("司機：趕時間的話，對面就是巴士站。", "Driver: If you are in a hurry, the buses are right over there."),
        ];
        if (_weather.Rain < .1f && _driverSays % 3 == 1) _driverSays++;
        var (zh, en) = lines[_driverSays++ % 3];
        Say(L(zh, en));
    }

    /// <summary>The door of a taxi within reach, for somebody on foot.</summary>
    private bool AimAtCab(Vector3 eye)
    {
        for (int i = 0; i < Cab.Stand.Length; i++)
        {
            int taxi = i;
            var ray = Ray.Looking(Cab.Into(i, eye), _yaw - Cab.Heading, _pitch);
            if (ray.Box(Cab.Body.Lo, Cab.Body.Hi) is not < Reach) continue;
            if (ray.From.X > -.8f) _use = (L("的士", "Taxi"), () => Say(L("這邊的門鎖住了，請由左邊上車", "This side is locked. Please get in on the left")));
            else if (ray.Box(Cab.Door.Lo, Cab.Door.Hi) is < Reach) _use = (L("上車　的士", "Get in: taxi"), () => EnterCab(taxi));
            else _use = (L("的士", "Taxi"), () => Say(L("請由後門上車", "Please use the rear door")));
            return true;
        }
        return false;
    }

    private void ParkTaxis()
    {
        var f = _layout.Path.At(0);
        for (int i = 0; i < Cab.Stand.Length; i++)
        {
            var at = Cab.Stand[i];
            _traffic.Add(new("taxi_open", new(f.At(at.X, 0, at.Y), f.Forward, Vector3.UnitY, -f.Right, at.Y, 0), _cabLamps[i], i, Door: _cabDoors[i]));
        }
    }

    /// <summary>Which taxi the eyes are inside of, or -1.</summary>
    private int InCab => _cab is { } i && !_atTitle && (_cabWalk?.Look(0).Eye ?? Cab.Eye).X > -.74f ? i : -1;

    private View CabView(int taxi)
    {
        var (eye, roll, nod) = _cabWalk?.Look(Bobbing) ?? (Cab.Eye, 0, 0);
        float yaw = _yaw + (_cabWalk?.Heading ?? 0) + Cab.Heading, pitch = Math.Clamp(_pitch + (_cabWalk?.Pitch ?? 0) + nod, -1.2f, 1.2f);
        var o = _yard!.Origin;
        var at = Cab.OutOf(taxi, eye);
        var gaze = (o.Right * MathF.Sin(yaw) + o.Forward * MathF.Cos(yaw)) * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch);
        return new(o.At(at.X, at.Y, at.Z), gaze, Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(gaze, roll)), 68 * MathF.PI / 180, false);
    }

    /// <summary>For pictures and clips: --taxi N sits in one, with --board after walking up to it, and gets out again.</summary>
    private void StartAtTaxi(int taxi)
    {
        var beside = Cab.OutOf(taxi, Cab.Beside);
        _stroll = new(_yard!, new(beside.X + .3f, beside.Z - 1.0f));
        (_yaw, _pitch) = (-.29f, -.38f);
        if (_o.Board) return;
        (_cab, _cabWalk, _yaw, _pitch) = (taxi, null, _o.Yaw * MathF.PI / 180, _o.Pitch * MathF.PI / 180);
        _cabLamps[taxi] = .42f;
        Say("");
    }
}
