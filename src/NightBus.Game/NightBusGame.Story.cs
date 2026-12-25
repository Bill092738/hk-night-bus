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
    private readonly List<(string Id, string Title, string About)> _stories = [];
    private bool _menu, _log;
    private int _menuAt, _logBack;
    private float[]? _eye;                  // standing camera
    private float _shown = 1, _shownTo = 1, _shownRate = 1;     // the script's own fade
    private (float Yaw, float Pitch, float ToYaw, float ToPitch, float T, float Seconds)? _turn;
    private PixelLayer _pixels = null!;

    private static readonly Color Name = new(236, 184, 104), Words = new(226, 221, 206), Quiet = new(172, 168, 156), Faint = new(120, 117, 108), Grey = new(44, 44, 47);

    bool IStage.Loading => _loader != null;
    Ride IStage.Ride => _ride;
    Scene IStage.Scene => _scene;
    void IStage.Load(Scene scene) => Open(scene);
    void IStage.SetWeather(WeatherMode mode) => _weather.Mode = mode;
    void IStage.SetRain(float strength) => _weather.Fixed = strength;
    void IStage.Sit(string seat) => Sit(_seats.Find(s => s.Id == seat)!);
    void IStage.Look(float right, float up, float seconds)
    {
        const float Rad = MathF.PI / 180;
        if (seconds <= 0) (_yaw, _pitch, _turn) = (right * Rad, up * Rad, null);
        else _turn = (_yaw, _pitch, right * Rad, up * Rad, 0, seconds);
    }
    void IStage.Camera(string kind, float[] at) => (_outside, _eye, _yaw, _pitch, _turn) = (kind == "outside", kind == "street" ? at : null, 0, 0, null);
    void IStage.Hold(string? preset) => _hold = preset;
    void IStage.Fade(bool visible, float seconds) => (_shownTo, _shownRate) = (visible ? 1 : 0, 1 / Math.Max(seconds, .01f));

    private void FindStories()
    {
        if (!Directory.Exists(Assets.Stories)) return;
        foreach (string folder in Directory.GetDirectories(Assets.Stories).Order(StringComparer.Ordinal).Where(f => File.Exists(Path.Combine(f, "story.json"))))
            try { var s = Story.Load(folder, Assets.FindRoot()); _stories.Add((s.Id, s.Title, s.About)); }
            catch (StoryException e) { Console.Error.WriteLine(e.Message); _stories.Add((Path.GetFileName(folder), Path.GetFileName(folder), "這個故事有錯誤，詳情見終端機")); }
    }

    /// <summary>Read afresh every time, so a story can be edited while the game is open.</summary>
    private void Tell(string id)
    {
        try
        {
            string folder = Path.Combine(Assets.Stories, id);
            if (!Directory.Exists(folder)) throw new StoryException($"no story {id} in {Path.GetFullPath(Assets.Stories)}");
            _story = new(Story.Load(folder, Assets.FindRoot()), this) { Auto = _o.Unattended };
            (_menu, _log, _panel, _hold) = (false, false, false, null);
            _story.Update(0);
        }
        catch (StoryException e) when (!_o.Unattended) { Console.Error.WriteLine(e.Message); (_story, _menu) = (null, true); Say("故事有錯誤，詳情見終端機"); }
    }

    private void FreeRide()
    {
        (_story, _menu, _hold) = (null, false, _o.Preset);
        Open(new Scene { Seed = _seed + 1, Weather = _weather.Mode, Rain = _weather.Fixed, Seat = _seat.Id, Roam = true });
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
        if (_story == null || _menu || _log) return;
        try { _story.Update(dt); }
        catch (StoryException e) when (!_o.Unattended) { Console.Error.WriteLine(e.Message); Say("故事有錯誤，詳情見終端機"); (_story, _menu) = (null, true); return; }
        if (_o.Unattended && _story.Choice != null && (_choiceAge += dt) > 2.4f) { _choiceAge = 0; _story.Pick(0); }
        if (!_story.Finished || _o.Unattended) return;
        (_story, _menu, _menuAt) = (null, true, 0);
    }
    private float _choiceAge;

    /// <summary>True when a page or the story has used the keys and the ride should not.</summary>
    private bool StoryInput(Func<Keys, bool> hit, bool click, int wheel)
    {
        int step = (hit(Keys.Down) || hit(Keys.S) ? 1 : 0) - (hit(Keys.Up) || hit(Keys.W) ? 1 : 0) - Math.Sign(wheel);
        bool go = hit(Keys.Space) || hit(Keys.Enter) || click;
        if (_menu)
        {
            int n = _stories.Count + 1 + (_story != null ? 1 : 0);
            _menuAt = ((_menuAt + step) % n + n) % n;
            for (int i = 0; i < Math.Min(n, 9); i++) if (hit(Keys.D1 + i)) (_menuAt, go) = (i, true);
            if (hit(Keys.Escape) || hit(Keys.M)) { _menu = false; return true; }
            if (!go) return true;
            int at = _story != null ? _menuAt - 1 : _menuAt;
            if (at < 0) _menu = false;                      // back to the story
            else if (at == 0) FreeRide();
            else Tell(_stories[at - 1].Id);
            return true;
        }
        if (hit(Keys.M) || hit(Keys.Escape) && _story != null) { (_menu, _log, _menuAt) = (true, false, 0); return true; }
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

    private const int BoxHeight = 78, Bottom = 14;
    private List<string> Wrap(string s, int width) => TextWrap.Lines(s, width, _pixels.Advance);

    private void DrawStory(StoryPlayer s)
    {
        int w = _pixels.Width, h = _pixels.Height, bw = Math.Min(w - 24, 500), x = (w - bw) / 2, y = h - Bottom - BoxHeight;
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
            if (s.Auto && !_o.Unattended) _pixels.Text("自動", x + bw - 56, y + 8, Faint);
            if (s.Log.Count <= 2 && !_o.Unattended) { const string help = "空白鍵 繼續　A 自動　L 對話記錄　Esc 選單"; _pixels.Text(help, w - _pixels.Measure(help) - 10, 8, Quiet); }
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
        _pixels.Centred("對話記錄", 12, Name);
        _pixels.Centred("↑↓ 翻看　L 返回", h - 20, Faint);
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

    private void DrawMenu()
    {
        int w = _pixels.Width, h = _pixels.Height;
        _pixels.Fill(0, 0, w, h, new Color(0, 0, 0, 150));
        List<(string Title, string About)> rows = [("自由乘車", "沒有劇情，隨機街道，坐到哪裡看到哪裡"), .. _stories.Select(s => (s.Title, s.About))];
        if (_story != null) rows.Insert(0, ("繼續", _story.Story.Title));
        const int Tall = 26, Wide = 260;
        int x = (w - Wide) / 2, y = Math.Max(60, h / 2 - rows.Count * (Tall + 4) / 2);
        _pixels.Centred("香港夜間巴士", y - 44, Words, 2);
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i == _menuAt;
            int oy = y + i * (Tall + 4);
            _pixels.Panel(x, oy, Wide, Tall, on ? new Color(92, 78, 54) : Grey, on ? .80f : .66f, 0);
            if (on) { _pixels.Fill(x + 1, oy, Wide - 2, 1, Name); _pixels.Fill(x + 1, oy + Tall - 1, Wide - 2, 1, Name); _pixels.Lozenge(x + 14, oy + 12, 3, Name); }
            _pixels.Text(rows[i].Title, x + 30, oy + 7, on ? Words : Quiet);
        }
        var about = Wrap(rows[Math.Min(_menuAt, rows.Count - 1)].About, 340);
        for (int i = 0; i < about.Count; i++) _pixels.Centred(about[i], y + rows.Count * (Tall + 4) + 12 + i * PixelLayer.Row, Quiet);
        _pixels.Centred("↑↓ 選擇　Enter 確定　Esc 返回", h - 20, Faint);
    }
}
