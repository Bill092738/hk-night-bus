using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;

namespace NightBus.Game;

/// <summary>The stage a story plays on, and the box its words appear in.</summary>
public sealed partial class NightBusGame : IStage
{
    private StoryPlayer? _story;
    private Scene _scene = new();
    private readonly List<(string Id, Story? Story)> _stories = [];      // null if it cannot be read
    private bool _log;
    private int _logBack;
    private float[]? _eye;                  // standing camera
    private float _shown = 1, _shownTo = 1, _shownRate = 1;     // the script's own fade
    private (float Yaw, float Pitch, float ToYaw, float ToPitch, float T, float Seconds)? _turn;
    private Riders _riders;
    private readonly HashSet<string> _vanished = [];
    private PixelLayer _pixels = null!;

    private static readonly Color Name = new(236, 184, 104), Words = new(226, 221, 206), Quiet = new(172, 168, 156), Faint = new(120, 117, 108), Grey = new(44, 44, 47);

    bool IStage.Loading => _loader != null;
    Ride IStage.Ride => _ride;
    Scene IStage.Scene => _scene;
    void IStage.Load(Scene scene) => Open(scene);
    void IStage.SetWeather(WeatherMode mode) => _weather.Mode = mode;
    void IStage.SetRain(float strength) => _weather.Fixed = strength;
    void IStage.Sit(string seat) => Sit(_seats.Find(s => s.Id == seat)!);
    void IStage.Place(string seat) => (_seat, _walk, _scene) = (_seats.Find(s => s.Id == seat)!, null, _scene with { Seat = seat });
    bool IStage.Moving => _walk != null;
    void IStage.Look(float right, float up, float seconds)
    {
        const float Rad = MathF.PI / 180;
        if (seconds <= 0) (_yaw, _pitch, _turn) = (right * Rad, up * Rad, null);
        else _turn = (_yaw, _pitch, right * Rad, up * Rad, 0, seconds);
    }
    void IStage.Camera(string kind, float[] at) => (_outside, _eye, _yaw, _pitch, _turn) = (kind == "outside", kind == "street" ? at : null, 0, 0, null);
    void IStage.Hold(string? preset) => _hold = preset;
    void IStage.Fade(bool visible, float seconds) => (_shownTo, _shownRate) = (visible ? 1 : 0, 1 / Math.Max(seconds, .01f));

    void IStage.Show(Riders riders) => _riders = riders;
    void IStage.Vanish(string who) => _vanished.Add(who);
    void IStage.Have(string thing, string page) => _bag.Have(thing, page);
    void IStage.Lose(string thing) => _bag.Lose(thing);

    /// <summary>The scene's people who are not part of the street.</summary>
    private void StandLoose()
    {
        foreach (var p in _scene.People.Where(p => p.Loose && !_vanished.Contains(p.Who)))
        {
            var (at, d) = _scene.Stand(p, _layout.Path);
            _traffic.Add(new("walker", new(at, Vector3.Cross(d, Vector3.UnitY), Vector3.UnitY, d, p.At, 0), 0, Array.IndexOf(Cast.Street, p.Who), -1, p.Umbrella));
        }
    }

    float IStage.Speak(int line) => _story != null && _settings.Voice != VoiceLanguage.Off && _story.Story.Spoken.TryGetValue(_settings.Voice, out var lines)
        ? _sound.Say(Path.Combine(_story.Story.Folder, "voice", lines[line].File(_settings.Voice))) : 0;
    bool IStage.Speaking => _sound.Speaking;
    void IStage.Hush() => _sound.Hush();

    private void FindStories()
    {
        if (!Directory.Exists(Assets.Stories)) return;
        foreach (string folder in Directory.GetDirectories(Assets.Stories).Order(StringComparer.Ordinal).Where(f => File.Exists(Path.Combine(f, "story.json"))))
            try { var s = Story.Load(folder, Assets.FindRoot()); _stories.Add((s.Id, s)); }
            catch (StoryException e) { Console.Error.WriteLine(e.Message); _stories.Add((Path.GetFileName(folder), null)); }
    }

    /// <summary>Read afresh every time, so a story can be edited while the game is open.</summary>
    /// <param name="save">Go on from this save instead of beginning.</param>
    private void Tell(string id, Save? save = null, int line = 0)
    {
        try
        {
            string folder = Path.Combine(Assets.Stories, id);
            if (!Directory.Exists(folder)) throw new StoryException($"no story {id} in {Path.GetFullPath(Assets.Stories)}");
            var story = Story.Load(folder, Assets.FindRoot(), _settings.English);
            _endings = _saves?.Load(SaveFolder.NameOf(new() { Story = id }), Complain)?.Endings ?? [];
            _story = new(story, this) { Auto = _o.Unattended };
            (_page, _atTitle, _log, _panel, _hold) = (Page.None, false, false, false, null);
            _sound.Hush();
            _bag.Reset();
            _sound.StoryVoices = Path.Combine(_story.Story.Folder, "voice");
            if (save?.Find(story) is { } mark)
            {
                _story.Resume(mark);
                // A save from an older script knows the place, but not what the picture looked like there.
                Open(story.Scenes[mark.Scene], save.Progress!.Script == story.Original.Fingerprint || mark.Step == save.Progress.Step ? save : save with { Stage = save.Stage! with { Dark = false } });
            }
            else { if (line > 1) _story.StartAt(story.Original.StepAt(line)); _story.Update(0); }
        }
        catch (StoryException e) when (!_o.Unattended) { Broken(e); }
    }

    private void Broken(StoryException e)
    {
        Console.Error.WriteLine(e.Message);
        if (_page == Page.None) ToTitle();
        Say(L("故事有錯誤，詳情見終端機", "This story has a mistake; the terminal says where"));
    }

    /// <summary>The route of a free ride comes from the seed, like the street.</summary>
    private Route Way(ulong seed) => _o.Fixed ? Route.Default : RouteMaker.Make(seed);

    private Scene Free(ulong seed, WeatherMode weather, float? rain, string seat) => new() { Seed = seed, Route = Way(seed), Weather = weather, Rain = rain, Seat = seat, Preset = _o.Preset, Roam = true };

    private void FreeRide()
    {
        KeepRide();
        (_story, _page, _atTitle, _hold) = (null, Page.None, false, _o.Preset);
        Open(Free(_seed + 1, _weather.Mode, _weather.Fixed, _seat.Id));
    }

    private void StoryUpdate(float dt)
    {
        _shown += Math.Clamp(_shownTo - _shown, -dt * _shownRate, dt * _shownRate);
        if (_turn is { } t)
        {
            float k = Math.Min(1, t.T + dt / t.Seconds), e = k * k * (3 - 2 * k);
            (_yaw, _pitch) = (t.Yaw + (t.ToYaw - t.Yaw) * e, t.Pitch + (t.ToPitch - t.Pitch) * e);
            _turn = k < 1 ? t with { T = k } : null;
        }
        // Whoever looks into the bag while a line stands there takes their time over it.
        if (_story == null || _log || _bag.Open && Spoken) return;
        try { _story.Update(dt); }
        catch (StoryException e) when (!_o.Unattended) { Broken(e); return; }
        if (_o.Unattended && _story.Choice != null && (_choiceAge += dt) > 2.4f) { _choiceAge = 0; _story.Pick(0); }
        if (!_story.Finished || _o.Unattended) return;
        KeepEnding();
        ToTitle();
    }
    private float _choiceAge;

    /// <summary>True when the story has used the keys and the ride should not.</summary>
    private bool StoryInput(Func<Keys, bool> hit, bool click, int wheel)
    {
        int step = (hit(Keys.Down) || hit(Keys.S) ? 1 : 0) - (hit(Keys.Up) || hit(Keys.W) ? 1 : 0) - Math.Sign(wheel);
        bool go = hit(Keys.Space) || hit(Keys.Enter) || click;
        if (_story == null) return false;
        if (hit(Keys.L)) { _log = !_log; _logBack = 0; return true; }
        if (_log) { _logBack = Math.Clamp(_logBack - step, 0, Math.Max(0, _story.Log.Count - 1)); if (go) _log = false; return true; }
        if (hit(Keys.A)) _story.Auto = !_story.Auto;
        if (_story.Choice is { } c)
        {
            if (step != 0) _story.Move(step);
            for (int i = 0; i < c.Options.Count; i++) if (hit(Keys.D1 + i)) { _story.Pick(i); return true; }
        }
        if (go) _story.Next();
        return false;
    }

    // ---- drawing, on the coarse grid ----

    private const int BoxHeight = 78;
    private List<string> Wrap(string s, int width) => TextWrap.Lines(s, width, _pixels.Advance);

    private void DrawStory(StoryPlayer s)
    {
        int w = _pixels.Width, h = _pixels.Height, bw = Math.Min(w - 24, 500), x = (w - bw) / 2, y = _floor - 4 - BoxHeight;
        if (s.Title is { } title)
        {
            float a = Math.Clamp(Math.Min(s.TitleAge / .8f, (StoryPlayer.TitleSeconds - s.TitleAge) / .8f), 0, 1);
            string[] parts = title.Split(['|', '｜'], 2);
            _pixels.Centred(parts[^1].Trim(), h / 2 - 14, Words * a, 2);
            if (parts.Length > 1) _pixels.Centred(parts[0].Trim(), h / 2 - 36, Name * a);
            int half = (int)(70 * Math.Clamp(s.TitleAge / 1.2f, 0, 1));
            for (int i = -half; i <= half; i += 2) _pixels.Fill(w / 2 + i, h / 2 + 20, 1, 1, Name * (a * .7f));
        }
        if (s.Line is { } line)
        {
            _pixels.Panel(x, y, bw, BoxHeight, Grey, .66f);
            for (int i = 30; i < bw - 30; i += 2) { _pixels.Fill(x + i, y, 1, 1, Faint); _pixels.Fill(x + i, y + BoxHeight - 1, 1, 1, Faint * .5f); }
            int top = y + 11;
            if (line.Speaker is { } who)
            {
                int n = _pixels.Measure(who) / 2;
                _pixels.Centred(who, y + 8, Name);
                foreach (int side in (int[])[-1, 1])
                {
                    _pixels.Lozenge(w / 2 + side * (n + 10), y + 14, 2, Name);
                    for (int i = 0; i < 20; i++) if (i % 2 == 0) _pixels.Fill(w / 2 + side * (n + 15 + i), y + 14, 1, 1, Name * (1 - i / 20f));
                }
                top = y + 28;
            }
            // Laid out in full first, so nothing moves while it is being typed.
            var rows = Wrap(line.Text, bw - 76);
            if (line.Speaker == null) top = y + (BoxHeight - rows.Count * PixelLayer.Row) / 2 + 2;
            int left = s.Shown, from = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                int at = line.Text.IndexOf(rows[i], from, StringComparison.Ordinal), show = Math.Clamp(left - at, 0, rows[i].Length);
                _pixels.Text(rows[i][..show], (w - _pixels.Measure(rows[i])) / 2, top + i * PixelLayer.Row, line.Speaker == null ? Quiet : Words);
                from = at + rows[i].Length;
            }
            if (!s.Typing && s.Choice == null)
            {
                int bob = (int)(_time * 2.5f) % 2;
                for (int j = 0; j < 4; j++) _pixels.Fill(w / 2 - 3 + j, y + BoxHeight - 9 + bob + j, 7 - 2 * j, 1, Name);
            }
            if (s.Auto && !_o.Unattended) _pixels.Text(L("自動", "Auto"), x + bw - 56, y + 8, Faint);
        }
        if (s.Choice is { } c)
        {
            const int Tall = 22, Gap = 4;
            int cw = Math.Max(150, c.Options.Max(o => _pixels.Measure(o.Text)) + 44), cx = x + bw - cw - 8, cy = y - 10 - c.Options.Count * (Tall + Gap);
            for (int i = 0; i < c.Options.Count; i++)
            {
                bool on = i == s.Selected;
                int oy = cy + i * (Tall + Gap), ox = on ? cx - 6 : cx;
                _pixels.Panel(ox, oy, cw, Tall, on ? new Color(92, 78, 54) : Grey, on ? .78f : .66f, 0);
                if (on) { _pixels.Fill(ox + 1, oy, cw - 2, 1, Name); _pixels.Fill(ox + 1, oy + Tall - 1, cw - 2, 1, Name); _pixels.Lozenge(ox + 12, oy + 10, 3, Name); }
                else _pixels.Text($"{i + 1}", ox + 9, oy + 5, Faint);
                _pixels.Text(c.Options[i].Text, ox + 26, oy + 5, on ? Words : Quiet);
            }
        }
    }

    private void DrawLog(StoryPlayer s)
    {
        int w = _pixels.Width, h = _pixels.Height, x = w / 2 - 210;
        _pixels.Fill(0, 0, w, h, new Color(0, 0, 0, 205));
        _pixels.Centred(L("對話記錄", "What was said"), 12, Name);
        int y = h - 34;
        foreach (var (who, text) in s.Log.AsEnumerable().Reverse().Skip(_logBack))
        {
            var rows = Wrap(text, 340);
            y -= rows.Count * PixelLayer.Row + 5;
            if (y < 32) break;
            if (who != null) _pixels.Text(who, x + 62 - _pixels.Measure(who), y, Name);
            for (int i = 0; i < rows.Count; i++) _pixels.Text(rows[i], x + 76, y + i * PixelLayer.Row, who == null ? Quiet : Words);
        }
    }
}
