using System.Diagnostics;
using System.Numerics;
using FontStashSharp;
using ImGuiNET;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using GameTime = Microsoft.Xna.Framework.GameTime;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using XV2 = Microsoft.Xna.Framework.Vector2;

namespace NightBus.Game;

public sealed partial class NightBusGame : Microsoft.Xna.Framework.Game
{
    private static readonly string[] Quick = ["U01A", "U01D", "U05A", "L01A", "L09A"];
    private const float LookSpeed = .0025f;

    private readonly Options _o;
    private readonly Microsoft.Xna.Framework.GraphicsDeviceManager _gdm;
    private Assets _assets = null!;
    private Renderer _renderer = null!;
    private Street _street = null!;
    private StreetLayout _layout = null!;
    private ImGuiLayer _imgui = null!;
    private SpriteBatch _batch = null!;
    private readonly FontSystem _fonts = new();
    private List<Seat> _seats = null!;
    private readonly Dictionary<string, Preset> _presets = [];
    private Ride _ride = new(Route.Default);

    private ulong _seed;
    private Seat _seat = null!;
    private Seat? _looking;
    private Walk? _walk;             // on the way to _seat
    private int _footfalls;
    private float _yaw, _pitch, _time, _now;
    private bool _outside, _panel, _hud, _focused;
    private string? _hold;
    private readonly Settings _settings, _saved;      // in use, and on disk: options given for one run are not kept
    private bool _brightness;        // the brightness page is open
    private Texture2D _white = null!;
    private MouseState _mouse;
    private string _message = "";
    private float _messageUntil;
    private readonly HashSet<Keys> _held = [], _pressed = [];     // pressed since the last update, so that a tap between two slow frames is not lost
    private Process? _ffmpeg;
    private byte[] _frame = [];
    private string _silent = "";
    private int _frames;
    private readonly Stopwatch _bench = new();
    private readonly List<double> _frameMs = [];
    public bool Failed { get; private set; }

    public NightBusGame(Options o)
    {
        _o = o;
        _hub = o.Hub;
        var saved = o.Unattended ? new() : Settings.Load();
        _saved = saved ?? new();
        _settings = _saved.Copy();
        _brightness = saved == null || o.Brightness;
        if (o.Gamma is { } gamma) _settings.Gamma = gamma;
        if (o.Level is { } level) _settings.Level = level;
        if (o.Scale is { } scale) _settings.Scale = scale;
        if (o.English is { } english) _settings.English = english;
        if (o.Glide) _settings.Bobbing = false;
        if (o.Voice is { } voice) _settings.Voice = voice;
        _settings.Hints = o.Hints ?? (o.Unattended ? HintPlace.Off : _settings.Hints);
        if (o.Fullscreen) _settings.Fullscreen = true;
        _gdm = new(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef, PreferredBackBufferWidth = o.Width, PreferredBackBufferHeight = o.Height,
            SynchronizeWithVerticalRetrace = !o.Unattended, HardwareModeSwitch = false, IsFullScreen = _settings.Fullscreen && !o.Unattended,
        };
        Pace();
        Window.Title = "香港夜間巴士 HK Night Bus";
        Window.AllowUserResizing = true;
        Window.KeyDown += (_, e) => { if (_held.Add(e.Key)) _pressed.Add(e.Key); if (_panel) _imgui?.Key(e.Key, true); };
        Window.KeyUp += (_, e) => { _held.Remove(e.Key); if (_panel) _imgui?.Key(e.Key, false); };
        Window.TextInput += (_, e) => { if (_panel) _imgui?.Type(e.Character); };
        (_outside, _panel, _hud, _hold) = (o.Outside, o.Panel, o.Hud, o.Preset);
        (_yaw, _pitch) = (o.Yaw * MathF.PI / 180, o.Pitch * MathF.PI / 180);
    }

    protected override void LoadContent()
    {
        // Just enough to show something; the rest happens behind the loading picture.
        string root = Assets.FindRoot();
        _batch = new(GraphicsDevice);
        _white = new(GraphicsDevice, 1, 1); _white.SetData([Color.White]);
        _fonts.AddFont(File.ReadAllBytes(Path.Combine(root, "fonts/LXGWWenKaiTC-Bold.ttf")));
        _dots.AddFont(File.ReadAllBytes(Path.Combine(root, "fonts/FusionPixel12-zh_hk.ttf")));
        _dots.AddFont(File.ReadAllBytes(Path.Combine(root, "fonts/LXGWWenKaiTC-Bold.ttf")));      // for the rare character the pixel font lacks
        _pixels = new(GraphicsDevice, _dots);
        _picture = new(GraphicsDevice);
        _seats = Seat.Load(Path.Combine(root, "seats.json"));
        _seat = _seats.Find(s => s.Id == _o.Seat) ?? throw new ArgumentException($"no seat {_o.Seat}");
        foreach (string f in Directory.GetFiles(Path.Combine(root, "presets"), "*.json")) _presets[Path.GetFileNameWithoutExtension(f)] = Preset.Load(f);
        if (_hold != null && !_presets.ContainsKey(_hold)) throw new ArgumentException($"no preset {_hold}");
        FindStories();
        if (!_o.Unattended && !_o.Remote) _saves = new(Path.Combine(Settings.Folder, "saves"));
        _eye = _o.Eye;
        // Without a window there is no menu, unless its picture is wanted.
        _atTitle = _o.Page is "title" or "stories" or "settings" or "picture" || _o.Page == null && !_o.Direct && !_o.Unattended;
        _page = _o.Page switch { "stories" => Page.Stories, "settings" => Page.Settings, "picture" => Page.Picture, "pause" => Page.Pause, _ => _atTitle ? Page.Title : Page.None };
        if (_atTitle && _page != Page.Title) _trail.Push((Page.Title, 0));
        _sound = new(Path.Combine(root, "sounds"), Path.Combine(root, "voice"), silent: _o.Unattended);
        if (_o.Remote) { if (Listen() is { } order) Follow(order); else Exit(); }
        else if (_o.Story != null) Tell(_o.Story);
        else Open(new Scene { Seed = _o.Seed, Route = Way(_o.Seed), At = _o.S ?? (_o.Unattended && !_atTitle && !_o.Platform ? 150 : null), Seat = _o.Seat, Weather = _o.Weather, Rain = _o.Rain, Preset = _hold, Roam = true });
    }

    private void ResizeTargets()
    {
        var pp = GraphicsDevice.PresentationParameters;
        int w = _o.Unattended ? _o.Width : pp.BackBufferWidth, h = _o.Unattended ? _o.Height : pp.BackBufferHeight;
        if (_renderer.Size != (w, h, _settings.Scale, _settings.Mirrors)) _renderer.Resize(w, h, _settings.Scale, _settings.Mirrors);
    }

    private Loader? _loader;
    private LoadingScreen _picture = null!;
    private readonly FontSystem _dots = new();
    private readonly Stopwatch _loading = new(), _sinceFrame = new();
    private double _longestGap;
    private float _loadAge, _leaving;
    private bool _signalSet;
    private Save? _putBack;

    /// <summary>Build a street in the background. Until it is there, only the loading picture is drawn.</summary>
    /// <param name="from">Afterwards put everything where it was in this save.</param>
    private void Open(Scene scene, Save? from = null)
    {
        _putBack = from;
        if (_story == null) _bag.Reset(); else _bag.Shut(elsewhere: true);
        (_scene, _seed) = (scene, scene.Seed);
        _opening = null;
        _street?.Dispose();
        _street = null!;
        (_loadAge, _leaving, _longestGap) = (0, 0, 0);
        FillDepot();
        var depot = _depot.Select(d => (d, About(d))).ToList();
        _loading.Restart(); _sinceFrame.Restart();
        _loader = new(l =>
        {
            if (_assets == null)
            {
                var a = new Assets(GraphicsDevice, l);
                l.GpuNow(() => _assets = a);
                l.Gpu(() => _imgui = new(GraphicsDevice, Math.Max(1, _o.Height / 1080f)));
                l.Gpu(() => _renderer = new(GraphicsDevice, a));
                l.Gpu(ResizeTargets);
            }
            var layout = scene.Build();
            var street = new Street(GraphicsDevice, layout, _assets!, l);
            l.Gpu(() => { RouteSigns.Draw(GraphicsDevice, _assets!, layout, _fonts, _dots, depot); (_layout, _street) = (layout, street); if (street.Life is { } life) _renderer.LampColours = [.. life.Tints.Select(t => new Microsoft.Xna.Framework.Vector3(t.X, t.Y, t.Z))]; });
        });
        if (!_o.Unattended) return;
        _loader.Finish();
        Opened();
    }

    private void Opened()
    {
        _loader = null; Loader.Tidy();
        if (_o.WhichFlat > 0 && _o.Eye != null || _o.Room) new Loader(l => _street.Unlock(l, GraphicsDevice)).Finish();      // to look at the room from anywhere
        _lane = _home;
        _ride = NewRide();
        _ride.WaitAtEnd = _story != null;
        _cars = new(_layout);
        if (_scene.At is { } at) { _ride.Start(at); _cars.CatchUp(_ride.S, _ride.Speed); }
        if (_o.Signal is { } t && !_signalSet) { _ride.SetSignal(t); _signalSet = true; }
        _weather = new(_seed, _scene.Weather) { Fixed = _scene.Rain };
        _weather.Settle();
        (_seat, _walk) = (_seats.Find(s => s.Id == _scene.Seat)!, null);
        LeaveFoot();
        _riders = Riders.All;
        _vanished.Clear();
        if (_story != null) (_hold, _outside, _eye, _yaw, _pitch, _turn, _shown, _shownTo, _shownRate) = (_scene.Preset, false, null, 0, 0, null, _o.Unattended ? 1 : 0, 1, 1 / StoryPlayer.DefaultFade);
        else (_shown, _shownTo) = (1, 1);
        (_focused, _titleAge) = (false, 0);
        if (_story == null && !_atTitle && _putBack == null && _scene.At == null && (_hub || _o.Platform || !_o.Direct && !_o.Unattended)) StartOnPlatform();
        if (_o.Walk != null && _story == null && !_o.Platform) Sit(_seats.Find(x => x.Id == _o.Walk && !x.Occupied) ?? throw new ArgumentException($"no free seat {_o.Walk}"));
        if (_putBack is { } save) { _putBack = null; PutBack(save); }
        Console.WriteLine($"seed {_seed}: {_street.Triangles:N0} triangles, {_street.Emitters.Count} lights, built in {_loading.ElapsedMilliseconds} ms" + (_o.Unattended ? "" : $", longest gap between frames {_longestGap:F0} ms"));
    }

    /// <summary>One frame of loading. The picture stays a moment, so that it never just flashes by.</summary>
    private void LoadUpdate(float dt)
    {
        _longestGap = Math.Max(_longestGap, _sinceFrame.Elapsed.TotalMilliseconds);
        _sinceFrame.Restart();
        _loadAge += dt;
        if (_leaving == 0 && _loader!.Pump(5) && _loadAge > 1.2f) _leaving = float.Epsilon;
        if (_leaving > 0 && (_leaving += dt) > .5f) Opened();
    }

    private void DrawLoading()
    {
        var pp = GraphicsDevice.PresentationParameters;
        int w = pp.BackBufferWidth, h = pp.BackBufferHeight;
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        if (_brightness) { BrightnessPage(w, h); return; }
        float alpha = Math.Clamp(Math.Min(_loadAge / .4f, 1 - _leaving / .4f), 0, 1);
        // Words first: going back to the window's own buffer wipes it.
        _pixels.Begin(w, h, null);
        _pixels.Centred(L("載入中", "Loading"), _pixels.Height * 80 / 100, Quiet * alpha);
        _pixels.End(null);
        _picture.Draw(w, h, _loadAge, alpha);
    }

    private Preset Current => _hold != null ? _presets[_hold] : _homely > 0 ? Preset.Lerp(OfDistrict, _presets["room"], _homely) : OfDistrict;
    private Preset OfDistrict =>
        Preset.Lerp(Preset.Lerp(Preset.Lerp(_presets["oldtown"], _presets["walled"], _scene.Route.WalledBlend(Here)), _presets["seafront"], Route.SeafrontBlend(Here)), _presets["highway"], _scene.Route.HighwayBlend(Here));
    /// <summary>1 in the furnished room, which has a look of its own; eyes get used to it in a second.</summary>
    private float _homely;
    /// <summary>Where the picture is taken from: the bus, or the camera that stands somewhere of its own.</summary>
    private float Here => _eye != null && !_atTitle ? _eye[0] : _ride.S;

    private BusPose Pose()
    {
        // Ride height comes from both axles, so the body pitches with the slope.
        const float Axle = 3.6f;
        // At the terminus every bus has a lane of its own; they come together on the way out.
        Frame Way(float s) { var f = _layout.Path.At(s); return s > Terminus.Merged ? f : f with { Pos = f.Pos + f.Right * Terminus.Way(_lane, s) }; }
        Frame a = Way(_ride.S + Axle), b = Way(_ride.S - Axle);
        float k = Math.Clamp(_ride.Speed / 5, 0, 1);
        float bounce = (MathF.Sin(_time * 7.3f) * .4f + MathF.Sin(_time * 11.9f + 1)) * .0035f * k;
        // Lean out of the bend.
        float lean = -Vector3.Dot(b.Forward, a.Right) / (2 * Axle) * _ride.Speed * _ride.Speed * .012f;
        float roll = lean + (MathF.Sin(_time * 1.7f) + MathF.Sin(_time * 2.9f + 2) * .6f) * .0035f * k;
        var fwd = Vector3.Normalize(a.Pos - b.Pos);
        var right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY) + Vector3.UnitY * roll);
        var up = Vector3.Cross(right, fwd);
        return new((a.Pos + b.Pos) / 2 + up * bounce, right, up, fwd, _ride.S, _ride.Speed);
    }

    private Weather _weather = null!;
    private Sound _sound = null!;
    private readonly float[] _signals = new float[8];
    private readonly List<Vehicle> _traffic = [];
    private Traffic _cars = null!;

    /// <summary>People on the crossing, and two taxis on the side street: they pull up at the red, wait, and drive across when it turns green.</summary>
    private void MoveTraffic(float phase)
    {
        _traffic.Clear();
        _street.Moving.Clear();
        foreach (var c in _cars.Cars)
        {
            var right = Vector3.Normalize(Vector3.Cross(c.Forward, Vector3.UnitY));
            _traffic.Add(new(c.Model, new(c.Pos, right, Vector3.Cross(right, c.Forward), c.Forward, c.S, c.Speed), 0));
            _street.Moving.Add(new(c.Pos + c.Forward * (c.Length / 2 + .12f) + Vector3.UnitY * .66f, c.Forward, new Vector3(1, .9f, .72f) * 3.2f, 0, .32f, c.S));
            _street.Moving.Add(new(c.Pos - c.Forward * (c.Length / 2 + .12f) + Vector3.UnitY * .75f, -c.Forward, new Vector3(1, .05f, .03f) * 1.0f, 0, .3f, c.S));
        }
        // Now and then a car on the flyovers.
        foreach (var j in _scene.Route.Junctions.Where(j => j.Flyover))
        {
            var f = _layout.Path.At(j.S);
            for (int i = 0; i < 4; i++)
            {
                const float Span = 2 * StreetLayout.FlyoverFar, V = 10.5f;
                int dir = i % 2 == 0 ? 1 : -1;
                float x = (_ride.Clock * V + i * 97 + j.S * 13) % (Span + 190) - StreetLayout.FlyoverFar;
                if (x > StreetLayout.FlyoverFar - 3 || x < 3 - StreetLayout.FlyoverFar) continue;
                var d = f.Right * dir; var pos = f.At(x * dir, StreetLayout.FlyoverTop, 1.7f * dir);
                _traffic.Add(new(i == 1 ? "taxi" : i == 3 ? "van" : $"car{i}", new(pos, Vector3.Cross(d, Vector3.UnitY), Vector3.UnitY, d, j.S, V), 0));
                _street.Moving.Add(new(pos + d * 2.5f + Vector3.UnitY * .65f, d, new Vector3(1, .9f, .7f) * 2.4f, 0, .3f, j.S));
                _street.Moving.Add(new(pos - d * 2.5f + Vector3.UnitY * .72f, -d, new Vector3(1, .05f, .03f) * .9f, 0, .3f, j.S));
            }
        }
        const float Far = 57, Wait = 12.2f, Arrive = 4, Settle = 15, Go = Signals.SideFrom + .8f;
        foreach (var j in _scene.Route.Junctions.Where(j => j.Signals))
        {
            for (int i = 0; i < Signals.Walkers; i++)
            {
                float at = Signals.WalkerAt(_ride.Clock, _layout.SignalOffset, i), before = Signals.WalkerAt(_ride.Clock - .05f, _layout.SignalOffset, i);
                bool walking = at != before;
                var f = _layout.Path.At(j.NearCrossing + .45f + i * .38f);
                float x = (at - .5f) * Signals.WalkDistance;
                // Step up at the kerb.
                float kerb = Math.Clamp((Math.Abs(x) - _scene.Route.RoadHalf(j.S) + .1f) / .2f, 0, 1) * StreetLayout.KerbHeight;
                var d = f.Right * (walking ? MathF.Sign(at - before) : at < .5f ? 1 : -1);
                _traffic.Add(new("walker", new(f.At(x, kerb), Vector3.Cross(d, Vector3.UnitY), Vector3.UnitY, d, j.S, 0), 0,
                    (i * 5 + 2) % Cast.Street.Length, !walking ? -1 : (at > before ? at : 1 - at) * Signals.WalkDistance + i * .3f, i % 3 != 0));
            }
            // Where the bus turns, the street it turns into is one-way: taxis only come from the other side and go ahead of it.
            var cross = j.Turn == Turn.None ? default : _layout.Path.Crossing(j);
            foreach (int dir in j.Turn == Turn.None ? (int[])[1, -1] : [j.Way])
            {
                float t = phase - (dir > 0 ? 0 : 2.5f), x, v = 0;
                if (t < Arrive) continue;
                if (t < Settle) { float u = 1 - (t - Arrive) / (Settle - Arrive); x = -Wait - (Far - Wait) * u * u; v = 2 * (Far - Wait) * u / (Settle - Arrive); }
                else if (t < Go) x = -Wait;
                else { float g = t - Go; x = -Wait + (g < 5 ? .8f * g * g : 20 + 8 * (g - 5)); v = Math.Min(8, 1.6f * g); }
                if (x > Far) continue;
                Vector3 d, pos;
                if (j.Turn == Turn.None) { var f = _layout.Path.At(j.S); (d, pos) = (f.Right * dir, f.At(x * dir, 0, 1.75f * dir)); }
                else
                {
                    // Out of its lane into the middle of the narrower street.
                    float over = Math.Clamp((x + 8) / 16, 0, 1), lane = Junction.RoadHalf / 2 * (1 - over * over * (3 - 2 * over)) * dir;
                    var f = x < Junction.ArcRadius ? cross with { Forward = cross.Right * dir, Right = -cross.Forward * dir, Pos = cross.Pos + cross.Right * (dir * x) } : _layout.Path.At(j.S + Junction.ArcHalf + x - Junction.ArcRadius);
                    (d, pos) = (f.Forward, f.At(-lane, 0));
                }
                _traffic.Add(new("taxi", new(pos, Vector3.Cross(d, Vector3.UnitY), Vector3.UnitY, d, j.S, v), 0));
                _street.Moving.Add(new(pos + d * 2.5f + Vector3.UnitY * .65f, d, new Vector3(1, .9f, .7f) * 2.4f, 0, .3f, j.S));
                _street.Moving.Add(new(pos - d * 2.5f + Vector3.UnitY * .72f, -d, new Vector3(1, .05f, .03f) * .9f, 0, .3f, j.S));
            }
        }
    }

    /// <summary>People running across, or a taxi that will not start.</summary>
    private void MoveHappening()
    {
        if (_ride.Past is var (was, since)) Show(was, since);
        if (_ride.Now is var (now, seconds)) Show(now, seconds);
    }

    private void Show(Happening what, float held)
    {
        if (what.Kind == HappeningKind.Crossing)
            for (int i = 0; i < 2; i++)
            {
                // Two together under one umbrella and none, the second half a step behind.
                float t = held - i * .45f, wide = 2 * (_scene.Route.RoadHalf(what.S) + 1.2f), gone = Math.Clamp(t * 1.75f, 0, wide), x = gone - wide / 2;
                if (gone >= wide && held > Ride.CrossingSeconds + 3) continue;
                var f = _layout.Path.At(what.S + i * .7f);
                float kerb = Math.Clamp((Math.Abs(x) - _scene.Route.RoadHalf(what.S) + .1f) / .2f, 0, 1) * StreetLayout.KerbHeight;
                bool walking = gone > 0 && gone < wide;
                _traffic.Add(new("walker", new(f.At(x, kerb), -f.Forward, Vector3.UnitY, f.Right, what.S, 0), 0, ((int)(_seed % 12) + i * 5 + (int)what.S) % Cast.Street.Length, walking ? gone * .8f + i * .3f : -1, i == 0));
            }
        if (what.Kind != HappeningKind.Taxi) return;
        float drive = Math.Max(0, held - Ride.StalledSeconds + 1.5f), ahead = drive < 5 ? .9f * drive * drive : 22.5f + 9 * (drive - 5);
        var g = _layout.Path.At(what.S + ahead);
        _traffic.Add(new("taxi", new(g.Pos, g.Right, Vector3.UnitY, g.Forward, what.S + ahead, Math.Min(9, 1.8f * drive)), 0));
        _street.Moving.Add(new(g.Pos - g.Forward * 2.5f + Vector3.UnitY * .72f, -g.Forward, new Vector3(1, .05f, .03f) * .9f, 0, .3f, what.S + ahead));
        // Hazard lights, until it is under way.
        if (drive < 2 && _time * 1.5f % 1 < .5f)
            foreach (int side in (int[])[-1, 1])
                foreach (int end in (int[])[-1, 1])
                    _street.Moving.Add(new(g.At(side * .72f, .72f, end * 2.42f), g.Forward * end, new Vector3(1, .45f, .05f) * 1.6f, 0, .16f, what.S));
    }

    private float Bobbing => _settings.Bobbing ? 1 : 0;

    private Vector3 EyeInBus() => _walk?.Look(Bobbing).Eye ?? _stand ?? _seat.Eye;

    private View Camera(BusPose b)
    {
        Vector3 World(Vector3 p) => b.Pos + b.Right * p.X + b.Up * p.Y + b.Forward * p.Z;
        if (_atTitle) return TitleView();
        if (_eye is { } stand)
        {
            var f = _layout.Path.At(stand[0]);
            var ahead = Vector3.Normalize(f.Forward * MathF.Cos(_yaw) + f.Right * MathF.Sin(_yaw)) * MathF.Cos(_pitch) + Vector3.UnitY * MathF.Sin(_pitch);
            return new(f.At(stand[1], stand[2], Math.Min(stand[0], 0)), ahead, Vector3.UnitY, 62 * MathF.PI / 180, false);
        }
        if (_cab is { } taxi) return CabView(taxi);
        if (_stroll != null)
        {
            var (feet, lean, dip) = _stroll.Look(Bobbing, _yaw);
            var o = _yard!.Origin;
            float up = Math.Clamp(_pitch + dip, -1.3f, 1.3f);
            var gaze = (o.Right * MathF.Sin(_yaw) + o.Forward * MathF.Cos(_yaw)) * MathF.Cos(up) + Vector3.UnitY * MathF.Sin(up);
            return new(o.At(feet.X, feet.Y, feet.Z), gaze, Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(gaze, lean)), 68 * MathF.PI / 180, false);
        }
        if (_outside)
        {
            float s = Math.Max(_ride.S + 17, 2);
            var f = _layout.Path.At(s);
            var eye = f.At(1.5f + Terminus.Way(_lane, s), 2.0f);
            var to = Vector3.Normalize(World(new(0, 2.6f, 4)) - eye);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_yaw);
            return new(eye, Vector3.Transform(to, turn), Vector3.UnitY, 62 * MathF.PI / 180, false);
        }
        // Someone walking looks where they go; the mouse turns the head from there.
        var (at, roll, nod) = _walk?.Look(Bobbing) ?? (_stand ?? _seat.Eye, 0, 0);
        float yaw = _yaw + (_walk?.Heading ?? 0), pitch = Math.Clamp(_pitch + (_walk?.Pitch ?? 0) + nod, -1.3f, 1.3f), cp = MathF.Cos(pitch);
        var dir = b.Right * (MathF.Sin(yaw) * cp) + b.Up * MathF.Sin(pitch) + b.Forward * (MathF.Cos(yaw) * cp);
        return new(World(at), dir, Vector3.Transform(b.Up, Quaternion.CreateFromAxisAngle(dir, roll)), 68 * MathF.PI / 180, at.X > -1.2f);        // still on the step outside until past the glass
    }

    protected override void OnExiting(object sender, Microsoft.Xna.Framework.ExitingEventArgs e) { KeepRide(); base.OnExiting(sender, e); }

    private bool Hit(Keys key) => _pressed.Contains(key);

    protected override void Update(GameTime gt)
    {
        Advance(gt);
        Listen(gt);
        _pressed.Clear();
        base.Update(gt);
    }

    /// <summary>Tell the sound what there is to hear now.</summary>
    private void Listen(GameTime gt)
    {
        float dt = _o.Unattended ? _frames > 0 || _loader != null ? 1f / _o.Fps : 0 : (float)gt.ElapsedGameTime.TotalSeconds;
        bool there = _loader == null && _street != null, inside = !_atTitle && !_outside && _eye == null && _stroll == null && EyeInBus().X > -1.2f, taxi = InCab >= 0, shop = Roof != null;
        float eyes = _atTitle ? 14 : _outside ? 17 : _eye != null ? Math.Abs(_eye[0] - _ride.S) : _changing && _stroll != null ? Vector2.Distance(_stroll.At, new(0, Math.Clamp(_stroll.At.Y, -6, 5))) : _stroll != null ? Vector2.Distance(_stroll.At, new(Terminus.X(_lane), Math.Clamp(_stroll.At.Y, Terminus.Stop(_lane) - 6, Terminus.Stop(_lane) + 5))) : 0, at = _eye != null && !_atTitle ? _eye[0] : _stroll != null ? _stroll.At.Y + (_changing ? _ride.S : 0) : _ride.S;
        _sound.Update(_settings, dt, !there ? null : taxi ? new(true, false, _weather.Rain, _weather.Wet, 0, _cabDoors[_cab!.Value], _weather.Mode == WeatherMode.Storm || _weather.Rain > .93f) { Taxi = true } : shop && _yard!.Homes.FirstOrDefault(h => h.Holds(_stroll!.At) || h.Plan.Keyed && h.Stair.Level(_stroll.At) != null) is { } home ? new(true, false, _weather.Rain, _weather.Wet, 0, home.Door.Open, _weather.Mode == WeatherMode.Storm || _weather.Rain > .93f) { Muffled = home.Plan.Keyed ? Math.Max(.001f, home.Muffled(_stroll!.At)) : 1, Window = home.Plan.Keyed ? Life?.Window ?? 0 : 0 } : shop ? new(true, false, _weather.Rain, _weather.Wet, 0, .55f, false) { Taxi = true } : new(inside, inside && EyeInBus().Y > 2.4f, _weather.Rain * (1 - (_scene.Route.Highway?.Covered(_ride.S) ?? 0)), _weather.Wet, _ride.Speed, _ride.Doors, _weather.Mode == WeatherMode.Storm || _weather.Rain > .93f),
            _ride, _scene.Route, _seed, eyes, at, _page != Page.None && !_atTitle || _brightness, _story is { } y && (y.Line != null || y.Choice != null), _atTitle ? TitleFade : _story != null ? .25f + .75f * _shown : 1);
    }

    private void Advance(GameTime gt)
    {
        float dt = _o.Unattended ? 1f / _o.Fps : Math.Min((float)gt.ElapsedGameTime.TotalSeconds, .1f);
        _now += dt;
        // An unattended run advances exactly one step per drawn frame, so recordings are repeatable.
        if (_brightness && !_o.Unattended) BrightnessInput(dt);
        if (_loader != null) { LoadUpdate(dt); return; }
        if (TakeOrder() || BuildPicked()) return;
        if (_brightness && !_o.Unattended) return;
        // An open menu stops everything behind it; the main menu only keeps the bus at its stop.
        if (_atTitle) TitleUpdate(dt);
        if (_page != Page.None && !_o.Unattended || _atTitle) { if (!_o.Unattended) Input(); return; }
        if (!_o.Unattended || _frames > 0) { _time += dt; _ride.Room = Math.Min(_cars.Allows(_ride.S), _transfer?.Room(_ride.S) ?? float.MaxValue); _ride.Update(dt); ChangeOn(dt); _cars.Update(dt, _ride.S, _ride.Speed); _weather.Update(dt, _ride.Speed); }
        if (!_o.Unattended || _frames > 0) CabOn(dt);
        if (_stroll != null && _cab == null && (!_o.Unattended || _frames > 0)) StrollOn(dt);
        if (_walk != null && (!_o.Unattended || _frames > 0)) WalkOn(dt);
        if (_boarded is { } id && (_boardedIn -= dt) <= 0) { _boarded = null; Tell(id); return; }
        if ((_o.Board || _o.Transfer) && _boarding?.Story == null && _stand is { } aisle && _walk == null) GoFrom(aisle, _seats.Find(x => x.Id == (_o.Walk ?? _scene.Seat)));
        if (_story == null && _ride.Ended > Ride.FadeSeconds) FreeRide();
        if (_loader == null) StoryUpdate(dt);
        BagOn(dt);
        KeepNow(dt);
        if (_o.Dot && _loader == null && !_bag.Open) Aim(true);
        if (!_o.Unattended && _loader == null) Input();
    }

    private void Input()
    {
        var pp = GraphicsDevice.PresentationParameters;
        if (_renderer != null) ResizeTargets();
        if (_panel && _imgui!.Typing) _pressed.RemoveWhere(k => k != Keys.Tab);      // a number typed in the panel is not a seat
        var mouse = Mouse.GetState();
        bool click = IsActive && !_panel && mouse.LeftButton == ButtonState.Pressed && _mouse.LeftButton == ButtonState.Released;
        int wheel = IsActive && !_panel ? mouse.ScrollWheelValue - _mouse.ScrollWheelValue : 0;
        bool roam = _story == null || _scene.Roam && _story.Line == null && _story.Choice == null, inStory = _story != null;
        if (Hit(Keys.F11)) Change((s, v) => s.Fullscreen = v, !_gdm.IsFullScreen);
        if (Hit(Keys.F12)) Screenshot(Path.Combine(Pictures, $"shot_{_seed}_{_ride.S:F0}_{_seat.Id}_{DateTime.Now:HHmmss}.png"));
        if (_page == Page.None && BagInput(click, wheel, mouse)) { _mouse = mouse; return; }
        if (MenuInput(Hit, click, wheel, mouse) || StoryInput(Hit, click, wheel) || _loader != null) { (_mouse, _focused) = (mouse, false); IsMouseVisible = true; return; }
        _mouse = mouse;
        if (Hit(Keys.Tab)) { _panel = !_panel; _focused = false; _imgui!.Release(); }
        if (Hit(Keys.C) && !inStory && !OnFoot && _ride.Waiting == null) { _outside = !_outside; _yaw = _pitch = 0; }
        if (_cab != null) { if (Hit(Keys.Space)) { if (_cabWalk != null) _cabWalk.Skip(); else LeaveCab(); } }
        else if (AtHome) { if (Hit(Keys.Space)) { if (_stroll!.Resting) _stroll.Rise(); else _stroll.Jump(); } }
        else if (OnFoot && !inStory && Hit(Keys.Space)) SitAtOnce();
        else if (_walk != null && (Hit(Keys.Space) || Hit(Keys.Enter))) _walk.Skip();
        else if (Hit(Keys.Space) && !inStory) _ride.Paused = !_ride.Paused;
        if (Hit(Keys.F)) GetOff();
        if (Hit(Keys.N) && !inStory) { FreeRide(); return; }
        if (Hit(Keys.R) && roam) { _weather.Mode = (WeatherMode)(((int)_weather.Mode + 1) % 6); Say(L("天氣　", "Weather: ") + (_settings.English ? WeatherNamesEnglish : WeatherNames)[(int)_weather.Mode]); }
        if (Hit(Keys.B)) { _brightness = true; _focused = false; }
        if (AtHome) { if (Hit(Keys.H)) _homeHints = !_homeHints; }
        else if (Hit(Keys.H) && !(_hud = !_hud)) Say(L("文字已隱藏，再按 H 顯示", "Text hidden. Press H to bring it back"));
        for (int i = 0; i < Quick.Length && roam && _walk == null && _stroll == null; i++) if (Hit(Keys.D1 + i)) Sit(_seats.Find(s => s.Id == Quick[i])!);

        Aim(roam);
        if (_roll != null && wheel != 0) _roll(Math.Sign(wheel));
        if (_use is { } use && (Hit(Keys.E) || click)) use.Do();

        if (Turned() is not var (x, y) || _turn != null) return;
        float limit = _cab != null ? Cab.YawLimit : _seat.YawLimit * MathF.PI / 180, turned = _yaw + x * LookSpeed;
        _yaw = TurnsRound ? MathF.IEEERemainder(turned, 2 * MathF.PI) : Math.Clamp(turned, -limit, limit);
        _pitch = Math.Clamp(_pitch - y * LookSpeed, -1.2f, 1.2f);
    }

    /// <summary>How far the mouse has moved since the last look, in pixels. It is kept in the middle of the window and out of sight.</summary>
    private (int X, int Y)? Turned()
    {
        var pp = GraphicsDevice.PresentationParameters;
        bool capture = IsActive && !_panel;
        IsMouseVisible = !capture;
        (int, int)? moved = null;
        if (capture)
        {
            int cx = pp.BackBufferWidth / 2, cy = pp.BackBufferHeight / 2;
            var m = Mouse.GetState();
            if (_focused) moved = (m.X - cx, m.Y - cy);
            Mouse.SetPosition(cx, cy);
        }
        _focused = capture;
        return moved;
    }

    private void BrightnessInput(float dt)
    {
        var k = Keyboard.GetState();
        var m = Mouse.GetState();
        var pp = GraphicsDevice.PresentationParameters;
        if (_loader == null) ResizeTargets();
        IsMouseVisible = true;
        float turn = (k.IsKeyDown(Keys.Right) ? 1 : 0) - (k.IsKeyDown(Keys.Left) ? 1 : 0);
        float g = _settings.Gamma + turn * dt * .35f + (m.ScrollWheelValue - _mouse.ScrollWheelValue) / 120f * .02f;
        var bar = Bar(pp.BackBufferWidth, pp.BackBufferHeight);
        if (IsActive && m.LeftButton == ButtonState.Pressed && Math.Abs(m.Y - bar.Center.Y) < pp.BackBufferHeight / 24)
            g = Settings.Min + (m.X - bar.X) / (float)bar.Width * (Settings.Max - Settings.Min);
        _settings.Gamma = Math.Clamp(g, Settings.Min, Settings.Max);
        if (Hit(Keys.L)) Change((s, v) => s.English = v, !_settings.English);
        if (Hit(Keys.Enter) || Hit(Keys.B) || Hit(Keys.Escape) || Hit(Keys.Space)) { _brightness = false; Change((s, v) => s.Gamma = v, _settings.Gamma); }
        _mouse = m;
        _pressed.Clear();       // the key that closed this page must not also work on the next
    }

    private static Microsoft.Xna.Framework.Rectangle Bar(int w, int h) => new(w * 3 / 10, h * 70 / 100, w * 4 / 10, Math.Max(2, h / 270));

    /// <summary>Three signs on black: the first should vanish, the second just show. The street is as dark as the author meant when they do.</summary>
    private void BrightnessPage(int w, int h)
    {
        _batch.Begin();
        _batch.Draw(_white, new Microsoft.Xna.Framework.Rectangle(0, 0, w, h), Color.Black);
        Color Grey(float v) { float c = MathF.Pow(v, 1 / _settings.Gamma); return new(c, c * .93f, c * .82f); }
        void Text(string s, float size, float x, float y, Color c)
        {
            var f = _fonts.GetFont(h * size);
            var m = f.MeasureString(s);
            _batch.DrawString(f, s, new XV2(w * x - m.X / 2, h * y - m.Y / 2), c);
        }
        var ink = new Color(150, 140, 122);
        Text(L("畫面亮度", "Brightness"), .040f, .5f, .14f, ink);
        Text(L("調到左邊的「夜」剛好看不見，中間的隱約可見", "Until the left 夜 is just gone and the middle one just shows"), .024f, .5f, .21f, ink);
        foreach (var (x, v, label) in ((float, float, string)[])[(.28f, .022f, L("看不見", "gone")), (.5f, .060f, L("隱約可見", "just shows")), (.72f, .20f, L("看得清楚", "clear"))])
        {
            Text("夜", .20f, x, .43f, Grey(v));
            Text(label, .020f, x, .58f, ink * .7f);
        }
        var bar = Bar(w, h);
        _batch.Draw(_white, bar, new Color(70, 65, 56));
        int knob = h / 45, at = bar.X + (int)((_settings.Gamma - Settings.Min) / (Settings.Max - Settings.Min) * bar.Width);
        _batch.Draw(_white, new Microsoft.Xna.Framework.Rectangle(at - knob / 4, bar.Center.Y - knob / 2, knob / 2, knob), new Color(214, 176, 104));
        Text(L("暗", "Dark"), .022f, .27f, .70f, ink); Text(L("亮", "Bright"), .022f, .73f, .70f, ink);
        Text(L("拖動滑塊或按 ← →　　Enter 確定　　之後可以在設定裡再調", "Drag or press ← →      Enter: done      Also in the settings later"), .022f, .5f, .82f, ink);
        Text(L("L　English", "L　中文"), .022f, .5f, .88f, ink * .8f);
        _batch.End();
    }

    private static readonly string[] WeatherNames = ["自動", "雨停", "小雨", "中雨", "大雨", "暴雨"], WeatherNamesEnglish = ["automatic", "clear", "light rain", "rain", "heavy rain", "rainstorm"];

    private void Sit(Seat s)
    {
        _outside = false;
        if (_stand is { } eye && !s.Occupied) { GoFrom(eye, s); return; }
        if (s == _seat || s.Occupied) return;
        // Whoever changes their mind on the way starts from the seat they were heading for.
        (_walk, _seat, _footfalls) = (new(_seat, s), s, 0);
    }

    private void WalkOn(float dt)
    {
        _walk!.Update(dt);
        // Looking about is allowed, but the head comes back to where the feet go.
        if (_turn == null) { float back = MathF.Exp(-dt * 1.1f); _yaw *= back; _pitch *= back; }
        if (_walk.Footfalls != _footfalls) { _footfalls = _walk.Footfalls; _sound.Footstep(_settings, _walk.OnStairs); }
        if (_walk.Paid && !_paid) { _paid = true; if (_walk.To == null && _ride.Waiting == true) _sound.Tap(_settings); }
        if (!_walk.Done) return;
        if (_gettingOff) { OnPlatform(); return; }
        if (_walk.To != null) { _walk = null; _ride.Waiting = null; return; }        // seated: off we go
        // Left standing, looking the way the feet point.
        (_stand, _yaw) = (_walk.EndHeading > 0 && _walk.Look(0).Eye.Y > 3 ? Walk.UpperStand : Walk.LowerStand, MathF.IEEERemainder(_yaw + _walk.EndHeading, 2 * MathF.PI));
        _walk = null;
        if (_boarding is { Story: { } story }) { TakeStory(story); return; }
        Say(L("選個座位坐下，巴士就開車", "Take a seat and the bus will leave"));
    }

    protected override void Draw(GameTime gt)
    {
        if (_loader != null) { DrawLoading(); base.Draw(gt); return; }
        TimeFrame();
        _homely = _eye != null ? _o.WhichFlat > 0 ? 1 : 0 : Math.Clamp(_homely + (AtHome ? 1 : -1) * (_o.Unattended ? 1f / _o.Fps : (float)gt.ElapsedGameTime.TotalSeconds) / .9f, 0, 1);
        if (_o.Bench > 0) { GraphicsDevice.SetRenderTarget(null); _bench.Restart(); }
        var pose = Pose();
        float phase = _ride.SignalPhase;
        for (int i = 0; i < _signals.Length; i++) _signals[i] = Signals.On((Lens)i, phase) ? 1 : 0;
        MoveTraffic(phase);
        MoveHappening();
        StandLoose();
        ParkBuses();
        ParkTaxis();
        DriveOthers();
        _renderer.Covered = _scene.Route.Highway?.Covered(Here) ?? 0;
        (_renderer.Gamma, _renderer.Shadows, _renderer.Drops) = (_settings.Gamma, _settings.Shadows, _settings.Rain switch { 0 => .25f, 1 => .5f, _ => 1 });
        _renderer.Draw(_street, Current, Camera(pose), pose, new(_ride.Doors, _ride.NextStop, _signals, _riders, LiveryOf(_lane), _lane == _home ? "dest" : $"dest_{_lane}", InCab, Roof, _changing ? 0 : _yard?.Door?.Open ?? 0, _changing ? null : _yard?.Homes.Select(h => h.Door.Open).Concat(_yard.Homes.Where(h => h.Bath != null).Select(h => h.Bath!.Open)).ToArray()), _traffic, _weather, _time, _atTitle ? TitleFade : (_o.Unattended && _story == null ? 1 : _ride.Fade) * _shown);
        if (!_atTitle) _renderer.DrawBag(_bag, _time, _settings.English);
        var output = _renderer.Output;
        GraphicsDevice.SetRenderTarget(output);
        if (_brightness) BrightnessPage(output.Width, output.Height);
        else
        {
            bool boxed = _story != null && (_story.Line != null || _story.Choice != null || _story.Title != null);
            bool menu = _page != Page.None;
            _pixels.Begin(output.Width, output.Height, boxed || menu ? output : null);
            if (_log && !menu) DrawLog(_story!);
            else if (menu) DrawMenu();
            _floor = _pixels.Height - 8;
            if (menu || _log || _hud && Labels && _settings.Hints != HintPlace.Off && _story?.Title == null) DrawHints(!menu && !_log && _settings.Hints == HintPlace.Top);
            if (!menu && !_log)
            {
                if (_bag.Shown > 0) DrawBagWords();
                if (_hud && !boxed && !_bag.Open) Hud(_pixels.Width, _pixels.Height);
                if (_story != null && !_bag.Open) DrawStory(_story);
            }
            if (_now < _messageUntil && !boxed && !_bag.Open) _pixels.Centred(_message, _floor - 18, Quiet);
            _pixels.End(output);
            DrawDot(output.Width, output.Height, (float)gt.ElapsedGameTime.TotalSeconds);
        }
        if (_panel && !_brightness) Panel(output.Width, output.Height, (float)gt.ElapsedGameTime.TotalSeconds);
        GraphicsDevice.SetRenderTarget(null);
        if (!_o.Unattended)
        {
            _batch.Begin(blendState: BlendState.Opaque);
            _batch.Draw(output, GraphicsDevice.Viewport.Bounds, Color.White);
            _batch.End();
        }
        _frames++;
        if (_o.Record != null) { RecordFrame(); _yaw += _o.Pan * MathF.PI / 180 / _o.Fps; }
        else if (_o.Bench > 0) BenchFrame();
        else if (_o.Screenshot != null && _frames == (_o.Unattended ? 30 : 90)) { Screenshot(_o.Screenshot); if (_o.Exit) Exit(); }
        base.Draw(gt);
    }

    private Texture2D? _dot, _ring;
    private float _aim;             // 1 when the dot is on something that can be used

    /// <summary>Where the player looks: a white dot in the middle, which opens into a ring over anything that can be used.</summary>
    private void DrawDot(int w, int h, float dt)
    {
        bool boxed = _story != null && (_story.Line != null || _story.Choice != null || _story.Title != null);
        if (!_settings.Dot || !_hud || _page != Page.None || _log || _panel || _bag.Open || boxed || _story != null && (_eye != null || _outside) || _o.Unattended && !_o.Dot) return;
        _aim += Math.Clamp((_use != null ? 1 : 0) - _aim, -dt * 9, dt * 9);
        Texture2D Round(Func<float, float> white, Func<float, float> dark)
        {
            const int N = 64;
            var t = new Texture2D(GraphicsDevice, N, N);
            var px = new Color[N * N];
            for (int i = 0; i < px.Length; i++)
            {
                float r = new Vector2(i % N - 31.5f, i / N - 31.5f).Length() / 32, a = white(r);
                px[i] = new Color(a, a, a, Math.Max(a, dark(r)));      // premultiplied: white in the middle, a breath of black round it
            }
            t.SetData(px);
            return t;
        }
        static float Step(float from, float to, float r) { float t = Math.Clamp((r - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
        _dot ??= Round(r => 1 - Step(.42f, .56f, r), r => .45f * (1 - Step(.5f, 1, r)));
        _ring ??= Round(r => Step(.66f, .74f, r) * (1 - Step(.80f, .88f, r)), r => .30f * Step(.55f, .7f, r) * (1 - Step(.85f, 1, r)));
        float size = Math.Max(8, h / 95f), big = size * (1.4f + .8f * _aim);
        _batch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);
        void At(Texture2D t, float d, float a) => _batch.Draw(t, new XV2(w / 2f, h / 2f), null, Color.White * a, 0, new XV2(32), d / 64, SpriteEffects.None, 0);
        At(_dot, size, .80f);
        if (_aim > .01f) At(_ring, big, .85f * _aim);
        _batch.End();
    }

    private void Hud(int w, int h)
    {
        var stops = _scene.Route.Stops;
        int y = Math.Min(h * 84 / 100, _floor - 38);
        string Named(BusStop b) => L(b.Name, b.English);
        if (!Labels) { }
        else if (_eye == null && _cab == null && _ride.Phase == RidePhase.DoorsOpen) _pixels.Centred(Named(stops[_ride.NextStop]), y, Words);
        else if (_eye == null && _ride.NextStop > 0 && _ride.S - stops[_ride.NextStop - 1].S is > 4 and < 38) _pixels.Centred(L("下一站　", "Next stop: ") + Named(stops[_ride.NextStop]), y, Words);
        if (_use is not { Name: var sit }) return;
        int x = (w - KeyWidth("E") - 5 - _pixels.Measure(sit)) / 2;
        DrawKey("E", x, h * 56 / 100, 1);
        _pixels.Text(sit, x + KeyWidth("E") + 5, h * 56 / 100 + 2, Words);
    }

    private void Panel(int w, int h, float dt)
    {
        _imgui.Begin(dt, w, h, Mouse.GetState());
        ImGui.SetNextWindowPos(new(16, 16), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(400, 640) * ImGui.GetIO().FontGlobalScale, ImGuiCond.FirstUseEver);
        ImGui.Begin("Look (Tab to close)");
        string region = _hold ?? (_homely > .5f ? "room" : _scene.Route.HighwayBlend(_ride.S) > .5f ? "highway" : Route.SeafrontBlend(_ride.S) > .5f ? "seafront" : _scene.Route.WalledBlend(_ride.S) < .5f ? "oldtown" : "walled");
        ImGui.Text($"{ImGui.GetIO().Framerate:F0} fps   seed {_seed}   {_ride.S / 1000:F3} km   {_ride.Speed * 3.6f:F0} km/h");
        ImGui.Text($"Editing preset: {region}");
        bool hold = _hold != null;
        if (ImGui.Checkbox("Hold this preset", ref hold)) _hold = hold ? region : null;
        ImGui.SameLine();
        bool stop = _ride.Paused;
        if (ImGui.Checkbox("Stop bus", ref stop)) _ride.Paused = stop;
        SeedPicker();
        var p = _presets[region];
        void F(string label, Func<Preset, float> get, Action<Preset, float> set, float min, float max)
        {
            float v = get(p);
            if (ImGui.SliderFloat(label, ref v, min, max)) set(p, v);
        }
        ImGui.SeparatorText("Weather");
        int mode = (int)_weather.Mode;
        if (ImGui.Combo("mode", ref mode, "Auto\0Clear\0Light\0Moderate\0Heavy\0Storm\0")) _weather.Mode = (WeatherMode)mode;
        float strength = _weather.Rain;
        if (ImGui.SliderFloat("rain", ref strength, 0, 1)) _weather.Fixed = strength;
        ImGui.Text($"wet {_weather.Wet:F2}   puddles {_weather.Puddles:F2}   glass {_weather.Glass:F2}");
        ImGui.SeparatorText("Air");
        F("fogDensity", x => x.FogDensity, (x, v) => x.FogDensity = v, 0, .08f);
        var fog = new Vector3(p.FogColor[0], p.FogColor[1], p.FogColor[2]) * 5;
        if (ImGui.ColorEdit3("fogColor (x5)", ref fog)) p.FogColor = [fog.X / 5, fog.Y / 5, fog.Z / 5];
        F("glowAmount", x => x.GlowAmount, (x, v) => x.GlowAmount = v, 0, 4);
        ImGui.SeparatorText("Lights");
        F("sodiumWarmth", x => x.SodiumWarmth, (x, v) => x.SodiumWarmth = v, 0, 1);
        F("sodiumIntensity", x => x.SodiumIntensity, (x, v) => x.SodiumIntensity = v, 0, 3);
        F("neonIntensity", x => x.NeonIntensity, (x, v) => x.NeonIntensity = v, 0, 3);
        F("windowIntensity", x => x.WindowIntensity, (x, v) => x.WindowIntensity = v, 0, 3);
        F("ambient", x => x.Ambient, (x, v) => x.Ambient = v, 0, 4);
        F("cabinLight", x => x.CabinLight, (x, v) => x.CabinLight = v, 0, 1);
        F("viewDistance", x => x.ViewDistance, (x, v) => x.ViewDistance = v, 20, 400);
        F("cabinWarmth", x => x.CabinWarmth, (x, v) => x.CabinWarmth = v, 0, 1);
        F("groundRelief", x => x.GroundRelief, (x, v) => x.GroundRelief = v, 0, 3);
        F("groundGloss", x => x.GroundGloss, (x, v) => x.GroundGloss = v, 0, 3);
        F("cityGlow", x => x.CityGlow, (x, v) => x.CityGlow = v, 0, 4);
        F("cabinStreetLight", x => x.CabinStreetLight, (x, v) => x.CabinStreetLight = v, 0, 6);
        F("windowReflection", x => x.WindowReflection, (x, v) => x.WindowReflection = v, 0, 3);
        ImGui.SeparatorText("Bloom");
        F("bloomThreshold", x => x.BloomThreshold, (x, v) => x.BloomThreshold = v, 0, 4);
        F("bloomAmount", x => x.BloomAmount, (x, v) => x.BloomAmount = v, 0, 2);
        ImGui.SeparatorText("Wet road and glass");
        F("wetness", x => x.Wetness, (x, v) => x.Wetness = v, 0, 1);
        F("waterReflection", x => x.WaterReflection, (x, v) => x.WaterReflection = v, 0, 3);
        F("streakLength", x => x.StreakLength, (x, v) => x.StreakLength = v, .1f, 3);
        F("puddles", x => x.Puddles, (x, v) => x.Puddles = v, 0, 1);
        F("rainStreaks", x => x.RainStreaks, (x, v) => x.RainStreaks = v, 0, 3);
        F("glassWater", x => x.GlassWater, (x, v) => x.GlassWater = v, 0, 2);
        F("rainFog", x => x.RainFog, (x, v) => x.RainFog = v, 0, 2);
        F("rainAmount", x => x.RainAmount, (x, v) => x.RainAmount = v, 0, 1);
        F("dropSize", x => x.DropSize, (x, v) => x.DropSize = v, .4f, 2.5f);
        ImGui.SeparatorText("Grade");
        if (region == "room") { F("roomBright", x => x.RoomBright, (x, v) => x.RoomBright = v, 0, 6); F("roomReflections", x => x.RoomReflections, (x, v) => x.RoomReflections = v, 0, 3); }
        F("exposure", x => x.Exposure, (x, v) => x.Exposure = v, .2f, 3);
        F("temperature", x => x.Temperature, (x, v) => x.Temperature = v, -1, 1);
        F("contrast", x => x.Contrast, (x, v) => x.Contrast = v, .7f, 1.5f);
        F("grain", x => x.Grain, (x, v) => x.Grain = v, 0, .15f);
        F("vignette", x => x.Vignette, (x, v) => x.Vignette = v, 0, 1);
        string file = _assets.Path($"presets/{region}.json");
        if (ImGui.Button("Save")) { p.Save(file); Say($"saved {region}.json"); }
        ImGui.SameLine();
        if (ImGui.Button("Revert")) { _presets[region] = Preset.Load(file); Say($"reloaded {region}.json"); }
        ImGui.End();
        _imgui.End();
    }

    private void Say(string s) { _message = s; _messageUntil = _now + 3; }

    /// <summary>Where F12 saves. A Mac app is started from the root of the disk, where nothing can be written.</summary>
    private static string Pictures => OperatingSystem.IsMacOS() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "HK Night Bus") : "out";

    private void Screenshot(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        using (var s = File.Create(file)) _renderer.Output.SaveAsPng(s, _renderer.Output.Width, _renderer.Output.Height);
        Say(file);
        Console.WriteLine($"saved {file} (seed {_seed}, {_ride.S:F1} m, seat {_seat.Id})");
    }

    private void RecordFrame()
    {
        int w = _renderer.Output.Width, h = _renderer.Output.Height;
        if (_ffmpeg == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_o.Record!))!);
            var psi = new ProcessStartInfo("ffmpeg") { RedirectStandardInput = true };
            foreach (string a in (string[])["-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{w}x{h}", "-r", $"{_o.Fps}", "-i", "-",
                "-c:v", "libx264", "-preset", "fast", "-crf", "19", "-pix_fmt", "yuv420p", "-movflags", "+faststart", _silent = Path.Combine(Path.GetTempPath(), $"nightbus_{Environment.ProcessId}.mp4")]) psi.ArgumentList.Add(a);
            _ffmpeg = Process.Start(psi)!;
            _frame = new byte[w * h * 4];
        }
        _renderer.Output.GetData(_frame);
        _ffmpeg.StandardInput.BaseStream.Write(_frame);
        if (_frames % 90 == 89) GC.Collect();           // reading the picture back leaves a copy of every frame behind
        if (_frames < _o.Seconds * _o.Fps) return;
        _ffmpeg.StandardInput.Close();
        _ffmpeg.WaitForExit();
        Failed = _ffmpeg.ExitCode != 0;
        if (!Failed)
        {
            // Picture and sound were made separately, in step.
            string wav = Path.ChangeExtension(_silent, ".wav");
            _sound.Save(wav);
            var join = new ProcessStartInfo("ffmpeg");
            foreach (string a in (string[])["-y", "-loglevel", "error", "-i", _silent, "-i", wav, "-c:v", "copy", "-c:a", "aac", "-b:a", "160k", "-shortest", "-movflags", "+faststart", _o.Record!]) join.ArgumentList.Add(a);
            using var p = Process.Start(join)!;
            p.WaitForExit();
            Failed = p.ExitCode != 0;
            File.Delete(wav);
        }
        File.Delete(_silent);
        Console.WriteLine(Failed ? "ffmpeg failed" : $"recorded {_o.Record}: {_frames} frames");
        Exit();
    }

    private readonly Color[] _pixel = new Color[1];
    private void BenchFrame()
    {
        // Reading one pixel back forces the GPU to finish, so this is whole-frame time rather than submit time.
        _renderer.Output.GetData(0, new Rectangle(0, 0, 1, 1), _pixel, 0, 1);
        if (_frames > 20) _frameMs.Add(_bench.Elapsed.TotalMilliseconds);
        if (_frames < _o.Bench + 20) return;
        _frameMs.Sort();
        Console.WriteLine($"{_frameMs.Count} frames at {_o.Width}x{_o.Height} x{_settings.Scale}: median {_frameMs[_frameMs.Count / 2]:F2} ms, 99% {_frameMs[(int)(_frameMs.Count * .99)]:F2} ms");
        Exit();
    }
}
