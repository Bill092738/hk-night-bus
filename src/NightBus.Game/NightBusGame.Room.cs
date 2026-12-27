using System.Numerics;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>Using things in the furnished room: lamps, window, blind, water, drawers, and putting down what one carries. What there is comes from RoomLife.</summary>
public sealed partial class NightBusGame
{
    private RoomLife? Life => _street?.Life;
    private Yard.Home? RoomHome => _yard?.Homes.FirstOrDefault(h => h.Plan.Keyed);
    private float _lever;                   // the handle of the front door goes down and comes up again
    private Action<int>? _roll;             // what the wheel does with what the dot is on
    private float _roomAge;

    /// <summary>The eyes and the way they look, in the room.</summary>
    private (Vector3 Eye, Vector3 Way)? RoomLook
    {
        get
        {
            if (RoomHome is not { } home || _stroll == null) return null;
            var (eye, _, _) = _stroll.Look(0, _yaw); return (home.Into(eye), home.Turned(Ray.Looking(eye, _yaw, _pitch).Towards));
        }
    }

    private static int Zone(Vector3 p) => p.Z > -3.445f ? 0 : p.X > .465f ? 1 : 2;

    private bool AimInRoom()
    {
        _roll = null;
        if (!AtHome || Life is not { } life || RoomHome is not { } home || RoomLook is not var (eye, way)) return false;
        bool Open(Vector3 p) => Zone(p) == Zone(eye) || (Zone(p) != 1 && Zone(eye) != 1) || home.Bath!.Open > .6f;
        var (fixture, spot) = life.Aim(eye, way, Open);
        if (spot is { Thing: { } thing })
        {
            _use = (L("拿起　", "Pick up: ") + L(thing.Name, thing.English), () => { if (_bag.Full) { Say(L("背包滿了", "The bag is full")); return; } if (RoomLife.Lift(spot) is var (t, page)) { _bag.Have(t.Id, page); _sound.Home(_settings, t == Thing.Burger ? "foil" : "rustle", .30f); Say(L("放進背包：", "In the bag: ") + L(t.Name, t.English)); } });
            return true;
        }
        if (fixture == null) { if (!_stroll!.Resting) return false; _use = (L("起來", "Get up"), _stroll.Rise); return true; }
        if (fixture.Kind == RoomLife.Kind.Rest) { if (_stroll!.Resting) { _use = (L("起來", "Get up"), _stroll.Rise); return true; } _use = (L(fixture.Words.Zh, fixture.Words.En), () => { _stroll.Rest(home.OutOf(fixture.Eye)); _sound.Rustle(_settings); var see = home.OutOf(fixture.Id == "bed" ? new(.62f, 1.22f, 1.5f) : new(-.4f, 1.1f, -2.8f)) - home.OutOf(fixture.Eye); _gaze = (MathF.Atan2(see.X, see.Z), MathF.Atan2(see.Y, new Vector2(see.X, see.Z).Length()), 1.2f); }); return true; }
        if (fixture.Kind == RoomLife.Kind.Blind) _roll = n => life.Raise(n);
        _use = (L(fixture.Words.Zh, fixture.Words.En), () => _sound.Home(_settings, life.Use(fixture), .34f));
        return true;
    }

    /// <summary>Where the thing in the hand would go, if one put it down now.</summary>
    private RoomLife.Spot? PutHere => AtHome && _bag is { Held: true, Current: not null } && RoomLook is var (eye, way) ? Life?.Free(eye, way) : null;

    private void PutDown(RoomLife.Spot spot)
    {
        var (thing, page) = (_bag.Current!, _bag.PageAt(_bag.Chosen)!.Key); var (eye, way) = RoomLook!.Value;
        RoomLife.Put(spot, thing, page, eye + way * .38f - Vector3.UnitY * .10f); _bag.Lose(thing.Id); _bag.Shut();
        _sound.Home(_settings, thing == Thing.Burger ? "foil" : "rustle", .22f); _landing = .36f;
        Say(L("放在", "Put on ") + L(spot.Zh, spot.En));
    }
    private float _landing;
    private (float Yaw, float Pitch, float Left) _gaze;       // lying down or sitting, the head turns to what there is to see

    /// <summary>Every frame, wherever the player is.</summary>
    private void RoomOn(float dt)
    {
        if (Life is not { } life) { _sound.Water(_settings, 0, 0, 0, 0, 0); return; }
        _roomAge += dt;
        foreach (var (at, what) in _o.Do) if (_roomAge - dt < at && _roomAge >= at) { if (what.StartsWith("raise:")) life.Raise(int.Parse(what[6..])); else if (life.Find(what) is { } f) _sound.Home(_settings, life.Use(f), .34f); }
        if (_gaze.Left > 0) { float k = Math.Min(1, dt * 3.2f); _yaw += MathF.IEEERemainder(_gaze.Yaw - _yaw, 2 * MathF.PI) * k; _pitch += (_gaze.Pitch - _pitch) * k; _gaze.Left -= dt; }
        life.Update(dt); _lever = Math.Max(0, _lever - dt / .55f);
        if (_landing > 0 && (_landing -= dt) <= 0) _sound.Home(_settings, "put_down", .30f);
        // Water, the machine on the wall and the slats, as loud as they are near.
        bool here = AtHome && _page == Page.None; var ears = RoomLook?.Eye ?? default; float Near(string id) => life.Find(id) is { } f && here ? f.At / (1 + .55f * Vector3.DistanceSquared(ears, (f.Lo + f.Hi) / 2)) * (Zone((f.Lo + f.Hi) / 2) != Zone(ears) && RoomHome!.Bath!.Open < .5f && (Zone(ears) == 1 || Zone((f.Lo + f.Hi) / 2) == 1) ? .25f : 1) : 0;
        _sound.Water(_settings, Math.Max(Near("tap_sink"), Near("tap_basin")), Near("tap_shower"), Near("aircon"), here && life.BlindMoves ? 1 : 0, dt);
        _renderer.RoomNow = Shown(life);
    }

    private RoomState Shown(RoomLife life)
    {
        var poses = new List<(string Part, Matrix4x4 Pose)>(); var now = DateTime.Now; poses.AddRange(life.Poses(_o.Unattended ? 1.6f : (float)now.TimeOfDay.TotalHours));
        static Matrix4x4 About(Vector3 p, Matrix4x4 m) => Matrix4x4.CreateTranslation(-p) * m * Matrix4x4.CreateTranslation(p);
        float open = RoomHome?.Door.Open ?? 0; var leaf = About(new(1.599f, 0, -2.21f), Matrix4x4.CreateRotationY(Flat.Swing * open));
        poses.Add(("front_leaf", leaf)); poses.Add(("front_lever", About(new(1.63f, 1.045f, -1.654f), Matrix4x4.CreateRotationX(-.62f * MathF.Sin(MathF.PI * MathF.Pow(_lever, .7f)))) * leaf));
        poses.Add(("bath_leaf", About(new(1.31f, 0, -3.49f), Matrix4x4.CreateRotationY(Flat.BathSwing * (RoomHome?.Bath?.Open ?? 0)))));
        var flow = new Dictionary<string, float>();
        foreach (string id in (string[])["sink", "basin", "shower"])
            if (life.Find("tap_" + id) is { } tap)
            {
                // A stream reaches down first and gets thicker then; when the tap is shut it breaks off at the top.
                float f = tap.At; flow["stream_" + id] = f; var top = life.Mouth(id);
                poses.Add(("stream_" + id, About(top, id == "shower" ? Matrix4x4.CreateScale(1, Math.Max(.02f, f), 1) : Matrix4x4.CreateScale(.45f + .55f * f, Math.Clamp(f * 1.6f, .02f, 1), .45f + .55f * f))));
            }
        var things = life.Spots.Where(s => s.Thing != null).Select(s =>
        {
            var (flat, up) = s.Thing!.Id switch { "burger" => (false, .034f), "keys" => (true, .012f), "board" => (true, .011f), _ => (true, .014f) }; float t = s.Down * s.Down * (3 - 2 * s.Down);
            var at = Vector3.Lerp(s.Hand, s.At + Vector3.UnitY * up, t) + Vector3.UnitY * (s.Down < 1 ? .07f * MathF.Sin(MathF.PI * t) : 0);
            var pose = (flat ? Matrix4x4.CreateRotationX(-MathF.PI / 2 * t) : Matrix4x4.Identity) * Matrix4x4.CreateRotationY(s.Yaw * MathF.PI / 180 + (1 - t) * .8f) * Matrix4x4.CreateTranslation(at);
            var l = life.Lit; var light = new Vector3(s.Light[0], s.Light[1], s.Light[2]) * l[0]; for (int i = 1; i < 8; i++) light += life.Tints[i] * (s.Light[i + 2] * l[i]);
            return (s.Thing.Model, Math.Max(0, s.Thing.PageOf(s.Page)), pose, light);
        }).ToArray();
        return new(life.Lit, poses.ToLookup(p => p.Part, p => p.Pose), things, flow);
    }
}
