using Microsoft.Xna.Framework.Input;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;

namespace NightBus.Game;

/// <summary>The bag. Q opens it, the wheel turns it, and what is taken out can be turned about with the mouse.</summary>
public sealed partial class NightBusGame
{
    private readonly Bag _bag = new();
    private float _bagTour;

    /// <summary>A line or a question of a story is on the screen.</summary>
    private bool Spoken => _story != null && (_story.Line != null || _story.Choice != null);
    private bool _overLine;         // it was there before the bag was opened, and waits

    /// <summary>The bus drives on meanwhile, and the rain does not stop either.</summary>
    private bool BagAllowed => !_atTitle && _loader == null && _page == Page.None && !_brightness && !_log && !_panel && _eye == null && (_story == null || _story.Title == null && _shown > .5f);

    private void BagOn(float dt)
    {
        // Somebody begins to speak: one looks up.
        if (_bag.Open && (!BagAllowed || Spoken && !_overLine)) _bag.Shut();
        if (_o.Bag is { } how && BagAllowed)
        {
            // Without hands: a picture has it open at once, a clip goes through all of it.
            if (how != "tour") { if (Unpack()) 
            {
                if (how == "held") _bag.Take();
                else if (how != "open")
                {
                    string[] what = how.Split(':', 2);
                    _bag.Have(what[0], what.Length > 1 ? what[1] : "");
                    for (int i = 0; i < Bag.Slots; i++) if (_bag[i]?.Id == what[0]) { _bag.Pick(i); _bag.Take(); }
                }
                _bag.Settle();
            } }
            else BagTour(dt);
        }
        _bag.Update(dt);
        KeyTurns(dt);
        RoomOn(dt);
    }

    private void BagTour(float dt)
    {
        float was = _bagTour; _bagTour += dt;
        bool At(float t) => was < t && _bagTour >= t;
        if (At(1)) OpenBag();
        if (At(3) || At(3.6f) || At(4.2f) || At(4.8f) || At(5.4f)) TurnBag(_bag.Step(1));
        if (At(7)) TakeOut();
        if (_bagTour is > 8.2f and < 13) _bag.Spin(dt * 1.31f, dt * .5f * MathF.Cos((_bagTour - 8.2f) * 2.6f));
        if (At(13.4f) || At(15)) BagBack();
    }

    private bool Unpack() { if (!_bag.Unpack()) return false; _overLine = Spoken; return true; }
    private void OpenBag() { if (Unpack()) { _use = null; _messageUntil = 0; _sound.Zip(_settings, true); } }
    private void TurnBag(bool turned) { if (turned) _sound.Rustle(_settings); }
    private void TakeOut() { if (_bag.Take()) _sound.Rustle(_settings); }
    private void BagBack() { bool held = _bag.Held; _bag.Back(); if (held) _sound.Rustle(_settings); else _sound.Zip(_settings, false); }

    /// <summary>True when the bag has used the keys and nothing behind it should.</summary>
    private bool BagInput(bool click, int wheel, MouseState mouse)
    {
        if (!_bag.Open)
        {
            if (!Hit(Keys.Q) || !BagAllowed) return false;
            OpenBag();
        }
        else if (Hit(Keys.Q) || Hit(Keys.Escape)) BagBack();
        else if (_bag.Held && Hit(Keys.E) && KeyFits is { } home) UseKeys(home);
        else if (_bag.Held && Hit(Keys.E) && PutHere is { } spot) PutDown(spot);
        else if (_bag.Held) { if (IsActive && mouse.RightButton == ButtonState.Pressed && _mouse.RightButton == ButtonState.Released) BagBack(); }
        else
        {
            int step = (Hit(Keys.Right) || Hit(Keys.D) ? 1 : 0) - (Hit(Keys.Left) || Hit(Keys.A) ? 1 : 0);
            TurnBag(_bag.Step(step != 0 ? step : -Math.Sign(wheel)));
            for (int i = 0; i < Bag.Slots; i++) if (Hit(Keys.D1 + i)) TurnBag(_bag.Pick(i));
            if (Hit(Keys.Space) || Hit(Keys.Enter) || Hit(Keys.E) || click) TakeOut();
        }
        if (Turned() is var (x, y)) _bag.Spin(x * LookSpeed * 1.6f, y * LookSpeed * 1.6f);
        return true;
    }

    /// <summary>The words of the open bag, and a ring of dots where a place is empty.</summary>
    private void DrawBagWords()
    {
        int w = _pixels.Width, h = _pixels.Height;
        float a = _bag.Shown * (1 - _bag.Near);
        if (a <= 0) return;
        for (int i = 0; i < Bag.Slots; i++)
        {
            if (_bag[i] != null) continue;
            var p = _bag.Place(i, w / (float)h);
            int x = w / 2 + (int)MathF.Round(p.At.X * h), y = h / 2 - (int)MathF.Round(p.At.Y * h);
            float tall = p.Size * h * .40f, wide = tall * .72f;
            int dots = Math.Max(12, (int)(tall * .9f));
            for (int k = 0; k < dots; k++) { var (s, c) = MathF.SinCos(k * 2 * MathF.PI / dots); _pixels.Fill(x + (int)MathF.Round(s * wide), y + (int)MathF.Round(c * tall), 1, 1, Quiet * (p.Alpha * .8f)); }
            _pixels.Lozenge(x, y, 2, Faint * p.Alpha);
        }
        int under = h * 73 / 100, word = Math.Min(under + 42, _floor - 16);        // a low window has fewer rows
        for (int x = -190; x <= 190; x += 4) { float t = x / 190f; _pixels.Fill(w / 2 + x, under - (int)(t * t * 20), 1, 1, Name * (a * .75f * (1 - Math.Abs(t)))); }
        a *= _bag.Settled;
        var (thing, page) = (_bag.Current, _bag.PageAt(_bag.Chosen));
        _pixels.Centred(thing == null ? L("空", "Empty") : L(thing.Name, thing.English), Math.Min(under + 12, word - 28), (thing == null ? Faint : Words) * a, 2);
        if (page != null) _pixels.Centred(L(page.Word, page.WordEnglish), word, Quiet * a);
    }

    private List<(string Key, string What)> BagHints() => _bag.Held
        ? [.. KeyFits != null ? [("E", L("試試開門", "Try the door"))] : PutHere is { } spot ? [("E", L("放在", "Put it on ") + L(spot.Zh, spot.En))] : Array.Empty<(string, string)>(), ("", L("轉動", "Turn it")), ("Q", L("放回去", "Put it back"))]
        : [("", L("滾輪選擇", "Wheel: choose")), .. _bag.Current != null ? [(L("空白", "Space"), L("拿出來", "Take it out"))] : Array.Empty<(string, string)>(), ("Q", L("收起", "Close"))];
}
