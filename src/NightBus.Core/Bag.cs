using System.Numerics;

namespace NightBus.Core;

/// <summary>One state a thing can be in. Word is what comes to mind on looking at it.</summary>
public sealed record Page(string Key, string Word, string WordEnglish);

/// <summary>Something to carry: item_ID in assets/modules and assets/textures. The first of its pages is how one gets it.</summary>
public sealed record Thing(string Id, string Name, string English, params Page[] Pages)
{
    public string Model => "item_" + Id;

    /// <summary>Everybody has one. A made-up name for it: no brand is ever mentioned.</summary>
    public static readonly Thing Player = new("player", "音樂機", "Music player", new Page("", "耳機線又打結了。", "The cord is in knots again."));

    /// <summary>Everybody has these too.</summary>
    public static readonly Thing Keys = new("keys", "鑰匙串", "Keys", new Page("", "一把是家裡的。另一把，記不起了。", "One is for home. The other, I can't recall."));

    /// <summary>Somebody's supper, in foil. It lies about in the room over the lane.</summary>
    public static readonly Thing Burger = new("burger", "錫紙漢堡", "Burger in foil", new Page("", "還是暖的。", "Still warm."));

    /// <summary>What the inspector of "Fourteen Upstairs" counts on. The pages are in the order of make_item_textures.py.</summary>
    public static readonly Thing Board = new("board", "記錄板", "Clipboard",
        new Page("", "今晚這一頁，還沒有寫。", "Tonight's page is still blank."),
        new Page("7", "上層七個。跟錢箱對得上。", "Seven upstairs. It agrees with the fare box."),
        new Page("8-7", "八，劃掉。七個。", "Eight, crossed out. Seven."),
        new Page("7-14", "十四。跟司機寫的一樣。", "Fourteen. The same as the driver's."),
        new Page("8-7-14", "十四。跟司機寫的一樣。", "Fourteen. The same as the driver's."),
        new Page("all", "每一頁，都是你的字。", "Every page is in your hand."));

    public static readonly Thing[] All = [Player, Keys, Board, Burger];
    /// <summary>What everybody carries, in the order of the places.</summary>
    public static readonly Thing[] Everybodys = [Player, Keys];
    public static Thing? Find(string id) => Array.Find(All, t => t.Id == id);
    public int PageOf(string key) => Array.FindIndex(Pages, p => p.Key == key);
}

/// <summary>
/// The bag: five places on an arc in the air, seen only while it is open. Turning it brings the next place to the middle;
/// taking the thing there out leaves it alone in front of the eyes, to be turned about. Knows nothing of keys or pictures.
/// </summary>
public sealed class Bag
{
    public const int Slots = 5;
    private const float ShowSeconds = .28f, NearSeconds = .38f, Limit = 1.35f;
    /// <summary>How a thing hangs there, so that some of its side shows.</summary>
    public const float RestYaw = -.36f, RestPitch = .10f;

    private readonly Thing?[] _things = new Thing?[Slots];
    private readonly int[] _pages = new int[Slots];
    private int _goal;                  // counts on over the ends, so that the arc never runs back
    private float _turn, _shown, _near;

    public Bag() => Reset();

    /// <summary>Closed, with what everybody has.</summary>
    public void Reset()
    {
        Array.Clear(_things); Array.Clear(_pages);
        Thing.Everybodys.CopyTo(_things, 0);
        Shut(elsewhere: true);
        (_goal, _turn) = (0, 0);
    }

    /// <summary>Put a thing into the first empty place, or turn the one that is there to another page.</summary>
    public void Have(string id, string page = "")
    {
        if (Thing.Find(id) is not { } thing || thing.PageOf(page) is not (>= 0 and var p)) return;
        int at = Array.IndexOf(_things, thing);
        if (at < 0 && (at = Array.IndexOf(_things, null)) < 0) return;
        (_things[at], _pages[at]) = (thing, p);
    }

    public void Lose(string id)
    {
        int at = Array.FindIndex(_things, t => t?.Id == id);
        if (at < 0) return;
        if (at == Chosen) Held = false;
        (_things[at], _pages[at]) = (null, 0);
    }

    /// <summary>What there is besides the things everybody has, for a save: name and page.</summary>
    public Dictionary<string, string> Extra => Enumerable.Range(0, Slots).Where(i => _things[i] is { } t && !Thing.Everybodys.Contains(t)).ToDictionary(i => _things[i]!.Id, i => PageAt(i)!.Key);

    public bool Full => Array.IndexOf(_things, null) < 0;
    public Thing? this[int slot] => _things[slot];
    public int PageNumber(int slot) => _pages[slot];
    public Page? PageAt(int slot) => _things[slot]?.Pages[_pages[slot]];
    public bool Open { get; private set; }
    /// <summary>The chosen thing is out of the bag.</summary>
    public bool Held { get; private set; }
    public int Chosen => Mod(_goal);
    public Thing? Current => _things[Chosen];

    /// <summary>0 away, 1 there; both eased.</summary>
    public float Shown => Smooth(_shown);
    public float Near => Smooth(_near);
    /// <summary>1 once the chosen place has come to rest in the middle.</summary>
    public float Settled => Math.Clamp(1 - Math.Abs(_goal - _turn) * 2.5f, 0, 1);
    /// <summary>How the thing in the hand is turned, in radians.</summary>
    public float Yaw { get; private set; } = RestYaw;
    public float Pitch { get; private set; } = RestPitch;

    private static int Mod(int i) => (i % Slots + Slots) % Slots;
    private static float Smooth(float t) => t * t * (3 - 2 * t);

    /// <summary>True if it was closed.</summary>
    public bool Unpack() { if (Open) return false; (Open, Held) = (true, false); return true; }

    /// <summary>One step back: what is in the hand goes into the bag, or the bag is closed.</summary>
    public void Back() { if (Held) Held = false; else Open = false; }

    /// <summary>Closed because somebody speaks; it still fades. Elsewhere there is nothing left of it to see.</summary>
    public void Shut(bool elsewhere = false) { Open = Held = false; if (elsewhere) Settle(); }

    /// <summary>True if the arc turns.</summary>
    public bool Step(int places) { if (!Open || Held || places == 0) return false; _goal += Math.Sign(places); return true; }

    /// <summary>Straight to a place, the shorter way round.</summary>
    public bool Pick(int slot)
    {
        if (!Open || Held || slot is < 0 or >= Slots || slot == Chosen) return false;
        int way = Mod(slot - Chosen);
        _goal += way > Slots / 2 ? way - Slots : way;
        return true;
    }

    /// <summary>True if there was something to take.</summary>
    public bool Take()
    {
        if (!Open || Held || Current == null) return false;
        (Held, Yaw, Pitch) = (true, RestYaw, RestPitch);
        return true;
    }

    /// <summary>All the way round sideways, but never upside down.</summary>
    public void Spin(float yaw, float pitch) { if (Held) (Yaw, Pitch) = (MathF.IEEERemainder(Yaw + yaw, 2 * MathF.PI), Math.Clamp(Pitch + pitch, -Limit, Limit)); }

    public void Update(float dt)
    {
        _shown = Math.Clamp(_shown + (Open ? dt : -dt) / ShowSeconds, 0, 1);
        _near = Math.Clamp(_near + (Held ? dt : -dt) / NearSeconds, 0, 1);
        _turn += (_goal - _turn) * (1 - MathF.Exp(-dt * 11));
        if (Math.Abs(_goal - _turn) < .001f) _turn = _goal = Chosen;
        if (Held) return;
        // Back in its place it hangs as before, the shorter way round.
        float k = 1 - MathF.Exp(-dt * 9);
        Yaw += MathF.IEEERemainder(RestYaw - Yaw, 2 * MathF.PI) * k; Pitch += (RestPitch - Pitch) * k;
    }

    /// <summary>For a picture without a window: everything where it will be in the end.</summary>
    public void Settle() => (_shown, _near, _turn) = (Open ? 1 : 0, Held ? 1 : 0, _goal);

    /// <summary>Where a place of the arc is.</summary>
    /// <param name="At">From the middle of the picture, right and up, in heights of the picture.</param>
    /// <param name="Size">Height of the thing there, in heights of the picture.</param>
    /// <param name="Aside">0 in the middle, 1 for the neighbours, 2 for the outer two; negative on the left.</param>
    public readonly record struct Spot(Vector2 At, float Size, float Alpha, float Aside);

    /// <param name="aspect">Width of the picture by its height: a narrow one brings the outer places closer.</param>
    public Spot Place(int slot, float aspect = 16 / 9f)
    {
        float d = slot - _turn; d -= Slots * MathF.Round(d / Slots);
        float a = Math.Abs(d), middle = MathF.Exp(-1.5f * d * d), near = Near, shown = Shown;
        var at = new Vector2(.75f * MathF.Sin(d * .55f) * Math.Min(1, aspect / 1.6f), .075f - .11f * MathF.Pow(a / 2, 3));
        float size = .11f + .42f * middle, alpha = (.55f + .45f * middle) * Math.Clamp((2.5f - a) / .4f, 0, 1);
        if (slot == Chosen) { at = Vector2.Lerp(at, new(0, .035f), near); size += (.80f - size) * near; }
        else alpha *= 1 - near;
        // It comes up out of the bag, and goes down into it.
        return new(at - new Vector2(0, .09f * (1 - shown)), size, alpha * shown, d);
    }
}
