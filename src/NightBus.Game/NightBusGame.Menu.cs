using System.Diagnostics;
using Microsoft.Xna.Framework.Input;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace NightBus.Game;

/// <summary>The main menu, its pages, the settings, and the line that says what the keys do.</summary>
public sealed partial class NightBusGame
{
    private enum Page { None, Title, Pause, Stories, Chapter, Settings, Picture }

    /// <summary>One line of a page. Turn changes its value one step left or right; Go is Enter or a click.</summary>
    private sealed record Row(string Label, string About, Action? Go, string? Value = null, Action<int>? Turn = null);

    private Page _page;
    private int _row;
    private readonly Stack<(Page Page, int Row)> _trail = [];     // the pages behind this one
    private bool _atTitle;                  // the bus waits at its stop and the street is seen from outside
    private float _titleAge, _starting;
    private int _floor;                     // words over the picture stay above this row
    private readonly List<Rectangle> _rowAt = [];
    private Microsoft.Xna.Framework.Point _pointer;
    private long _lastFrame;
    private float _frameSeconds = 1 / 60f;

    private string L(string zh, string en) => _settings.English ? en : zh;

    // ---- the main menu's street ----

    private const float LeaveSeconds = .6f;
    private float TitleFade => _o.Unattended ? 1 : Math.Clamp(_titleAge / 1.5f, 0, 1) * Math.Clamp(1 - _starting / LeaveSeconds, 0, 1);

    /// <summary>From the middle of the road at the terminus: the bus on the right, night on the left, where the menu goes.</summary>
    private View TitleView()
    {
        var f = _layout.Path.At(Route.TerminusStop + 14);
        const float Rad = MathF.PI / 180;
        float yaw = (170 + .7f * MathF.Sin(_time * .11f)) * Rad, pitch = (8 + .4f * MathF.Sin(_time * .07f)) * Rad;
        var ahead = System.Numerics.Vector3.Normalize(f.Forward * MathF.Cos(yaw) + f.Right * MathF.Sin(yaw)) * MathF.Cos(pitch) + System.Numerics.Vector3.UnitY * MathF.Sin(pitch);
        return new(f.At(2.4f, 1.2f), ahead, System.Numerics.Vector3.UnitY, 62 * Rad, false);
    }

    private void TitleUpdate(float dt)
    {
        _time += dt; _titleAge += dt;
        _weather.Update(dt, 0);
        if (_starting <= 0 || (_starting += dt) < LeaveSeconds) return;
        (_atTitle, _page, _starting, _outside, _eye, _yaw, _pitch) = (false, Page.None, 0, false, null, 0, 0);
        _focused = false;
        StartOnPlatform();
    }

    /// <summary>Back to the terminus. After a free ride the street is still there; after a story another is built.</summary>
    private void ToTitle()
    {
        bool story = _story != null;
        KeepRide();
        _sound.Hush();
        _trail.Clear();
        _bag.Reset();
        LeaveFoot();
        _walk = null;
        (_story, _log, _panel, _atTitle, _starting, _titleAge, _hold, _outside, _eye, _turn, _shown, _shownTo) = (null, false, false, true, 0, 0, _o.Preset, false, null, null, 1, 1);
        Show(Page.Title);
        if (story) Open(Free(_o.Seed, _o.Weather, _o.Rain, _o.Seat));      // not the weather and seat the story left
        else (_lane, _ride) = (_home, NewRide());
    }

    // ---- pages ----

    private void Show(Page page, int row = 0) { _keptNow.Clear(); (_page, _row, _pointer, _messageUntil) = (page, row, Mouse.GetState().Position, 0); }

    private void Into(Page page) { _trail.Push((_page, _row)); Show(page); }

    private void Leave()
    {
        if (_trail.TryPop(out var back)) Show(back.Page, back.Row);
        else if (!_atTitle) Show(Page.None);
    }

    /// <summary>Change a setting now and for the next start.</summary>
    private void Change<T>(Action<Settings, T> set, T to)
    {
        set(_settings, to); set(_saved, to);
        _saved.Save();
        Pace();
        if (_gdm.IsFullScreen != _settings.Fullscreen) _gdm.ToggleFullScreen();
    }

    private void Pace()
    {
        IsFixedTimeStep = _settings.Fps > 0 && !_o.Unattended;
        if (_settings.Fps > 0) TargetElapsedTime = TimeSpan.FromSeconds(1.0 / _settings.Fps);
    }

    private List<Row> Rows() => _page switch
    {
        Page.Title =>
        [
            .. Latest() is { } last ? (Row[])[new(L("繼續", "Continue"), About(last), () => GoOn(last))] : [],
            new(L("開始乘車", "Take the bus"), L("沒有劇情。從總站上車，坐到哪裡看到哪裡", "No story. Get on at the terminus, pick a seat and look out of the window"), () => (_hub, _starting) = (false, float.Epsilon)),
            .. Common(),
        ],
        Page.Pause =>
        [
            new(L("繼續", "Carry on"), "", Leave),
            .. _story == null ? (Row[])[new(L("換一條街", "Another street"), L("產生一條新的街道，要等幾秒", "Builds a new street; takes a few seconds"), FreeRide)] : [],
            .. Common(),
        ],
        Page.Chapter => ChapterRows(),
        Page.Stories => [.. _stories.Select(Entry), new(L("返回", "Back"), "", Leave)],
        Page.Settings => SettingRows(),
        Page.Picture => PictureRows(),
        _ => [],
    };

    private Row[] Common() =>
    [
        new(L("故事", "Stories"), L("到總站去，每輛巴士帶你進入一個故事", "To the terminus: every bus there leads into a story"), ToTerminus),
        new(L("設定", "Settings"), L("語言、語音、音量、畫面、按鍵提示", "Language, voices, volume, picture, key hints"), () => Into(Page.Settings)),
        .. _atTitle ? (Row[])[] : [new(L("回主選單", "Main menu"), L("進度會自動保存", "Your progress is saved"), ToTitle)],
        new(L("離開遊戲", "Quit"), "", Exit),
    ];

    private Row Entry((string Id, Story? Story) x)
    {
        if (x.Story is not { } s) return new(x.Id, L("這個故事有錯誤，詳情見終端機", "This story has a mistake; the terminal says where"), null);
        var e = _settings.English ? s.English : null;
        return new(e?.Title ?? s.Title, e?.About ?? s.About + (_settings.English ? " (Chinese only)" : ""), () => { if (Kept(x.Id) is { CanGoOn: true }) { _chapter = x.Id; Into(Page.Chapter); } else Tell(x.Id); }, Mark(x.Id));
    }

    private static T Next<T>(T[] all, T now, int by) => all[((Array.IndexOf(all, now) + by) % all.Length + all.Length) % all.Length];

    private static Row Pick(string label, string about, string value, Action<int> turn) => new(label, about, null, value, turn);

    private List<Row> SettingRows()
    {
        var s = _settings;
        string Volume(int v) => v == 0 ? L("關", "Off") : $"{v * 10}%";
        return
        [
            Pick(L("文字", "Text"), L("選單、提示和故事的文字。街上的招牌一直是中文", "Menus, hints and stories. The signs in the street stay Chinese"), L("中文", "English"), _ => Change((x, v) => x.English = v, !s.English)),
            Pick(L("語音", "Voices"), L("故事對白和報站的語言，和文字分開選，下一句生效。語音由電腦合成", "For dialogue and stop announcements, from the next line on. The voices are computer-generated"),
                s.Voice switch { VoiceLanguage.Cantonese => L("粵語", "Cantonese"), VoiceLanguage.Mandarin => L("普通話", "Mandarin"), VoiceLanguage.English => L("英語", "English"), _ => L("關", "Off") },
                d => Change((x, v) => x.Voice = v, Next([VoiceLanguage.Cantonese, VoiceLanguage.Mandarin, VoiceLanguage.English, VoiceLanguage.Off], s.Voice, d))),
            Pick(L("語音音量", "Voice volume"), "", Volume(s.VoiceVolume), d => { Change((x, v) => x.VoiceVolume = v, Math.Clamp(s.VoiceVolume + d, 0, 10)); _sound.Sample(s); }),
            Pick(L("環境音量", "Sound volume"), L("雨、引擎、車門、街上的聲音", "Rain, engine, doors, the street"), Volume(s.SoundVolume), d => Change((x, v) => x.SoundVolume = v, Math.Clamp(s.SoundVolume + d, 0, 10))),
            Pick(L("按鍵提示", "Key hints"), L("乘車時常駐的按鍵說明", "What the keys do, always there during the ride"), s.Hints switch { HintPlace.Bottom => L("下方", "Bottom"), HintPlace.Top => L("上方", "Top"), _ => L("關", "Off") },
                d => Change((x, v) => x.Hints = v, Next([HintPlace.Bottom, HintPlace.Top, HintPlace.Off], s.Hints, d))),
            Pick(L("準星", "Dot"), L("畫面中央的小白點，對準可以互動的東西時會張開", "A white dot in the middle. It opens over things you can use"), s.Dot ? L("開", "On") : L("關", "Off"), _ => Change((x, v) => x.Dot = v, !s.Dot)),
            Pick(L("步行晃動", "View bobbing"), L("換座位時，畫面隨腳步起伏。覺得暈可以關掉", "The picture sways with every step on the way to another seat. Turn it off if it makes you dizzy"), s.Bobbing ? L("開", "On") : L("關", "Off"), _ => Change((x, v) => x.Bobbing = v, !s.Bobbing)),
            new(L("畫面…", "Picture..."), L("畫質、幀率、全螢幕、亮度", "Quality, frame rate, fullscreen, brightness"), () => Into(Page.Picture)),
            new(L("返回", "Back"), "", Leave),
        ];
    }

    private List<Row> PictureRows()
    {
        var s = _settings;
        string[] amount = _settings.English ? ["Few", "Some", "Many"] : ["少", "中", "多"], levels = _settings.English ? ["Low", "Medium", "High", "Highest"] : ["低", "中", "高", "最高"];
        string off = L("關", "Off"), on = L("開", "On");
        var shown = _renderer?.Output;
        // From a scale of one's own, the first step goes to the nearest on the list.
        float Scale(int by) => by > 0 ? Settings.Scales.Append(2).First(x => x > s.Scale + .001f || x >= 2) : Settings.Scales.Reverse().Append(.5f).First(x => x < s.Scale - .001f || x <= .5f);
        return
        [
            Pick(L("畫質", "Quality"), L("一次設好下面四項", "Sets the next four together"), s.Level < 0 ? L("自訂", "Custom") : levels[s.Level],
                d => Change((x, v) => x.Level = v, s.Level < 0 ? 2 : Math.Clamp(s.Level + d, 0, 3))),
            Pick(L("渲染精度", "Render scale"), shown == null ? "" : L("實際繪製 ", "Draws ") + $"{shown.Width * s.Scale:F0}×{shown.Height * s.Scale:F0}" + L("。最影響速度，顯示卡較弱就調低", ". Matters most for speed; lower it on a weak graphics card"), $"{s.Scale * 100:F0}%",
                d => Change((x, v) => x.Scale = v, Scale(d))),
            Pick(L("車窗倒影", "Window reflections"), L("車廂映在自己的玻璃上", "The cabin mirrored in its own glass"), s.Mirrors == 0 ? off : s.Mirrors == 1 ? L("粗", "Coarse") : L("細", "Fine"),
                d => Change((x, v) => x.Mirrors = v, Next([0, 1, 2], s.Mirrors, d))),
            Pick(L("車廂光影", "Cabin shadows"), L("路過的燈在車廂裡掃過的影子", "Shadows that sweep through the bus as lights pass"), s.Shadows ? on : off, _ => Change((x, v) => x.Shadows = v, !s.Shadows)),
            Pick(L("雨滴", "Raindrops"), L("空中雨絲的數量，不影響雨勢", "How many are drawn; it rains just as hard"), amount[s.Rain], d => Change((x, v) => x.Rain = v, Next([0, 1, 2], s.Rain, d))),
            Pick(L("幀率", "Frame rate"), L("調低可以省電、降低風扇聲", "Lower saves power and noise"), s.Fps == 0 ? L("跟隨螢幕", "As the screen") : $"{s.Fps}", d => Change((x, v) => x.Fps = v, Next(Settings.Rates, s.Fps, d))),
            Pick(L("全螢幕", "Fullscreen"), L("按 F11 也可以", "F11 does the same"), s.Fullscreen ? on : off, _ => Change((x, v) => x.Fullscreen = v, !s.Fullscreen)),
            new(L("畫面亮度…", "Brightness..."), L("配合你的螢幕。乘車時按 B 也可以", "To suit your screen. B does the same during the ride"), () => _brightness = true),
            new(L("返回", "Back"), "", Leave),
        ];
    }

    /// <summary>True when a page has used the keys and nothing behind it should.</summary>
    private bool MenuInput(Func<Keys, bool> hit, bool click, int wheel, MouseState mouse)
    {
        if (_page == Page.None)
        {
            if (_loader != null || !hit(Keys.M) && !hit(Keys.Escape)) return false;
            _log = false;
            Show(Page.Pause);
            return true;
        }
        if (_loader != null || _starting > 0) return true;
        var rows = Rows();
        _row = Math.Clamp(_row, 0, rows.Count - 1);
        int step = (hit(Keys.Down) || hit(Keys.S) ? 1 : 0) - (hit(Keys.Up) || hit(Keys.W) ? 1 : 0) - Math.Sign(wheel);
        _row = ((_row + step) % rows.Count + rows.Count) % rows.Count;
        // The mouse only takes over when it moves.
        int k = _pixels.Scale, over = _rowAt.FindIndex(r => r.Contains(mouse.X / k, mouse.Y / k));
        if (over >= rows.Count) over = -1;
        if (over >= 0 && (mouse.Position != _pointer || click)) _row = over;
        _pointer = mouse.Position;
        if (hit(Keys.Escape) || hit(Keys.M) && _page == Page.Pause) { Leave(); return true; }
        var row = rows[_row];
        int turn = (hit(Keys.Right) || hit(Keys.D) ? 1 : 0) - (hit(Keys.Left) || hit(Keys.A) ? 1 : 0);
        bool go = hit(Keys.Enter) || hit(Keys.Space);
        if (click && over >= 0)
        {
            if (row.Turn == null) go = true;
            else turn = mouse.X / k < _rowAt[over].Right - ValueWidth / 2 ? -1 : 1;
        }
        if (row.Turn != null) { if (go && turn == 0) turn = 1; if (turn != 0) row.Turn(turn); }
        else if (go) row.Go?.Invoke();
        return true;
    }

    // ---- drawing ----

    private const int ValueWidth = 112;

    private void DrawMenu()
    {
        int w = _pixels.Width, h = _pixels.Height;
        var rows = Rows();
        _row = Math.Clamp(_row, 0, rows.Count - 1);
        bool settings = _page is Page.Settings or Page.Picture, title = _page == Page.Title;
        float a = _atTitle ? TitleFade : 1;
        if (!_atTitle) _pixels.Fill(0, 0, w, h, new Color(0, 0, 0, settings ? 40 : 110));
        int wide = Math.Min(w - 40, settings ? 300 : 200), x = Math.Max(20, w / 14), head = title ? 74 : 36, foot = 58;
        int gap = settings ? 2 : 4, tall = Math.Clamp((h - head - foot) / rows.Count - gap, 13, settings ? 19 : 24);
        int y = title ? Math.Max(head, h / 2 - 40) : head;
        if (title)
        {
            _pixels.Text(L("香港夜間巴士", "HK Night Bus"), x, y - 52, Words * a, 2);
            _pixels.Text(L("HK Night Bus", "香港夜間巴士"), x + 1, y - 22, Quiet * (a * .8f));
        }
        else
        {
            _pixels.Text(_page switch { Page.Pause => _story?.Story.Title ?? L("暫停", "Paused"), Page.Stories => L("故事", "Stories"), Page.Chapter => Title(_chapter), Page.Picture => L("畫面", "Picture"), _ => L("設定", "Settings") }, x, y - 20, Name);
            if (_page == Page.Picture) { string fps = $"{1 / _frameSeconds:F0} fps"; _pixels.Text(fps, x + wide - _pixels.Measure(fps), y - 20, Quiet); }
        }
        _rowAt.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i == _row;
            int oy = y + i * (tall + gap), ty = oy + (tall - PixelLayer.Em) / 2;
            _rowAt.Add(new(x, oy, wide, tall + gap));
            _pixels.Panel(x, oy, wide, tall, on ? new Color(92, 78, 54) : Grey, (on ? .80f : .62f) * a, 0);
            if (on) { _pixels.Fill(x + 1, oy, wide - 2, 1, Name * a); _pixels.Fill(x + 1, oy + tall - 1, wide - 2, 1, Name * a); _pixels.Lozenge(x + 11, oy + tall / 2, 3, Name * a); }
            var ink = (on ? Words : Quiet) * a;
            _pixels.Text(rows[i].Label, x + 24, ty, ink);
            if (rows[i].Value is not { } value) continue;
            int mid = x + wide - ValueWidth / 2;
            _pixels.Text(value, mid - _pixels.Measure(value) / 2, ty, ink);
            for (int j = 0; j < 4 && on && rows[i].Turn != null; j++)
            {
                _pixels.Fill(mid - 48 + j, oy + tall / 2 - j, 1, 2 * j + 1, Name);
                _pixels.Fill(mid + 48 - j, oy + tall / 2 - j, 1, 2 * j + 1, Name);
            }
        }
        var about = Wrap(rows[_row].About, Math.Max(wide, 260));
        for (int i = 0; i < about.Count; i++) _pixels.Text(about[i], x + 2, y + rows.Count * (tall + gap) + 5 + i * PixelLayer.Row, Quiet * a);
    }

    private int KeyWidth(string key) => key == "" ? 11 : Math.Max(14, _pixels.Measure(key) + 7);

    /// <summary>A key as a small outlined box; an empty name draws a mouse.</summary>
    private void DrawKey(string key, int x, int y, float a)
    {
        int w = KeyWidth(key), h = 15;
        var line = Quiet * (a * .75f);
        _pixels.Fill(x + 1, y + 1, w - 2, h - 2, Color.Black * (a * .35f));
        int cut = key == "" ? 3 : 1;
        _pixels.Fill(x + cut, y, w - 2 * cut, 1, line); _pixels.Fill(x + cut, y + h - 1, w - 2 * cut, 1, line);
        _pixels.Fill(x, y + cut, 1, h - 2 * cut, line); _pixels.Fill(x + w - 1, y + cut, 1, h - 2 * cut, line);
        if (key == "")
        {
            foreach (int cx in (int[])[x + 1, x + w - 2]) { _pixels.Fill(cx, y + 1, 1, 2, line); _pixels.Fill(cx, y + h - 3, 1, 2, line); }
            _pixels.Fill(x + w / 2, y + 3, 1, 4, line);
        }
        else _pixels.Text(key, x + (w - _pixels.Measure(key) + 1) / 2, y + 2, Words * a);
    }

    /// <summary>The keys that do something right now, and what.</summary>
    private List<(string Key, string What)> Hints()
    {
        string space = L("空白", "Space");
        if (_page != Page.None)
        {
            List<(string, string)> menu = [("↑↓", L("選擇", "Choose"))];
            menu.AddRange(_page is Page.Settings or Page.Picture ? [("←→", L("調整", "Change")), ("Enter", L("確定", "OK"))] : [("Enter", L("確定", "OK"))]);
            if (_page != Page.Title) menu.Add(("Esc", L("返回", "Back")));
            return menu;
        }
        if (_log) return [("↑↓", L("翻看", "Scroll")), ("L", L("返回", "Back"))];
        if (_bag.Open) return BagHints();
        (string, string)[] bag = BagAllowed ? [("Q", L("背包", "Bag"))] : [];
        if (_cab != null) return [("", L("轉頭", "Look")), ("E", L("使用", "Use")), (space, _cabWalk != null ? L("略過", "Skip") : L("下車", "Get out")), .. bag, ("M", L("選單", "Menu"))];
        if (_changing && _stroll != null) return [("WASD", L("走動", "Walk")), ("Shift", L("快走", "Hurry")), ("", L("轉頭", "Look")), ("E", L("上車", "Get on")), (space, L("直接上前面的車", "Straight onto the next bus")), .. bag, ("M", L("選單", "Menu"))];
        if (_stroll?.Resting == true) return [("", L("轉頭", "Look")), ("WASD", L("起來", "Get up")), ("H", L("隱藏", "Hide")), .. bag, ("M", L("選單", "Menu"))];
        if (AtHome) return [("WASD", L("走動", "Walk")), ("Shift", L("快走", "Hurry")), (space, L("跳", "Jump")), ("", L("轉頭", "Look")), ("E", L("使用", "Use")), ("H", L("隱藏", "Hide")), .. bag, ("M", L("選單", "Menu"))];
        if (_stroll != null) return [("WASD", L("走動", "Walk")), ("Shift", L("快走", "Hurry")), ("", L("轉頭", "Look")), ("E", L("使用", "Use")), (space, L("上最近的車", "Nearest bus")), ("N", L("換街", "New street")), .. bag, ("M", L("選單", "Menu"))];
        if (_stand != null) return [("", L("轉頭", "Look")), ("E", L("坐下／上下樓", "Sit / stairs")), ("1-5", L("座位", "Seats")), (space, L("直接坐下", "Sit down now")), .. bag, ("M", L("選單", "Menu"))];
        if (_gettingOff) return [("", L("轉頭", "Look")), (space, L("略過", "Skip")), .. bag, ("M", L("選單", "Menu"))];
        if (_walk != null) return [("", L("轉頭", "Look")), (space, L("直接坐下", "Sit down now")), .. bag, ("M", L("選單", "Menu"))];
        (string, string)[] seat = [("1-5", L("座位", "Seats")), ("E", L("坐下", "Sit"))];
        if (_story is { } s)
        {
            List<(string, string)> keys = [];
            if (s.Choice != null) keys.AddRange([("↑↓", L("選擇", "Choose")), (space, L("確定", "OK"))]);
            else if (s.Line != null) keys.Add((space, L("繼續", "Go on")));
            else if (_scene.Roam) keys.AddRange([.. seat, ("R", L("天氣", "Weather"))]);
            return [.. keys, ("A", s.Auto ? L("停止自動", "Stop auto") : L("自動播放", "Auto")), ("L", L("對話記錄", "Log")), ("H", L("隱藏", "Hide")), .. bag, ("M", L("選單", "Menu"))];
        }
        return
        [
            ("", L("轉頭", "Look")), .. _outside || _eye != null ? [] : seat, .. CanGetOff ? [("F", L("下車轉車", "Get off and change"))] : Array.Empty<(string, string)>(), ("C", _outside ? L("回車內", "Get in") : L("車外", "Outside")),
            (space, _ride.Paused ? L("開車", "Drive") : L("停車", "Stop")), ("R", L("天氣", "Weather")), ("N", L("換街", "New street")),
            ("Tab", L("調參", "Tuning")), ("H", L("隱藏", "Hide")), .. bag, ("M", L("選單", "Menu")),
        ];
    }

    /// <summary>Pale and thin, along the edge of the picture; a little clearer in the first seconds of a ride.</summary>
    private void DrawHints(bool top)
    {
        const int Tall = 18, Space = 8, Gap = 4;
        int w = _pixels.Width, room = w - 24;
        float a = _page != Page.None || _log || _bag.Open ? .75f * (_atTitle ? TitleFade : 1) : float.Lerp(.85f, .5f, Math.Clamp((_ride.Clock - 10) / 4, 0, 1));
        var lines = new List<List<(string Key, string What, int Wide)>> { new() };
        int used = 0;
        foreach (var (key, what) in Hints())
        {
            int wide = KeyWidth(key) + Gap + _pixels.Measure(what) + Space;
            if (used + wide - Space > room && used > 0) { lines.Add([]); used = 0; }
            lines[^1].Add((key, what, wide));
            used += wide;
        }
        int y = top ? 5 : _pixels.Height - 4 - lines.Count * Tall;
        if (!top) _floor = y - 2;
        foreach (var line in lines)
        {
            int x = (w - line.Sum(i => i.Wide) + Space) / 2;
            foreach (var (key, what, wide) in line)
            {
                DrawKey(key, x, y, a);
                _pixels.Text(what, x + KeyWidth(key) + Gap, y + 2, Quiet * a);
                x += wide;
            }
            y += Tall;
        }
    }

    /// <summary>Smoothed, for the settings page.</summary>
    private void TimeFrame()
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastFrame != 0) _frameSeconds += ((float)Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds - _frameSeconds) * .08f;
        _lastFrame = now;
    }
}
