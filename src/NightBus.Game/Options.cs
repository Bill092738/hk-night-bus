using System.Globalization;

namespace NightBus.Game;

public sealed class Options
{
    public ulong Seed = 1234;
    public float? S, Signal, Rain;
    public Core.WeatherMode Weather;
    /// <summary>Standing camera: metres along the street, sideways, up; heading comes from yaw and pitch.</summary>
    public float[]? Eye;
    public string Seat = "U01A";
    public string? Preset, Screenshot, Record, Story, Page, Walk;
    public float Seconds = 30, Yaw, Pitch, Pan;
    /// <summary>These win over the saved settings for this run.</summary>
    public float? Scale;
    public int? Level;
    public bool? English;
    public Core.VoiceLanguage? Voice;
    public HintPlace? Hints;
    public int Width = 1920, Height = 1080, Fps = 60, Bench;
    public bool Outside, Exit, Panel, Hud = true, Fullscreen, Brightness, Glide, Dot, Fixed, Platform, Board, Hub;
    /// <summary>The bay to walk to, A to E.</summary>
    public char? Bay;
    /// <summary>The taxi to sit in, 1 to 3.</summary>
    public int? Taxi;
    /// <summary>A walk through the back lanes by itself.</summary>
    public bool Tour;
    /// <summary>Shows what the workbench asks for on standard input.</summary>
    public bool Remote;
    /// <summary>The same round the block behind the platforms.</summary>
    public bool Block;
    /// <summary>Goes up the stairs next to the convenience store and down again by itself.</summary>
    public bool Stairs;
    /// <summary>Goes on through the door at the top of them, looks round the flat and comes out again. Not in the help: it gives something away.</summary>
    public bool Flat;
    /// <summary>Which of them, from 0.</summary>
    public int WhichFlat;
    /// <summary>Begin in the furnished room, its door unlocked.</summary>
    public bool Room;
    /// <summary>In the room without hands, for clips: --do lantern@1,window@2.5,raise:-4@3.</summary>
    public (float At, string What)[] Do = [];
    /// <summary>Walks into this shop at the terminus by itself.</summary>
    public Core.ShopKind? Shop;
    /// <summary>Changes buses at the interchange by itself.</summary>
    public bool Transfer;
    /// <summary>The bag: open, held, tour, or a thing in the hand with its page, board:7.</summary>
    public string? Bag;
    /// <summary>Asked for a place to be, so the main menu is skipped.</summary>
    public bool Direct;
    /// <summary>For the player's screen; null takes the saved value, or 1 without a window.</summary>
    public float? Gamma;

    public bool Unattended => Record != null || Bench > 0 || (Screenshot != null && Exit);

    private const string Help = """
        usage: NightBus [options]
          --seed N            route and street (default: another one every time, 1234 without a window)
          --n28               the fixed route N28 instead of the one that belongs to the seed
          --km X              start X km along the street, already moving
          --seat ID           seat from assets/seats.json, e.g. U01A, L05D (default U01A)
          --outside           follow camera instead of a seat
          --eye S,X,Y         stand in the street instead: metres along, right of centre, up
          --signal T          start the traffic lights T seconds into their 48 s cycle (0 green, 25 crossing)
          --weather NAME      auto (default), clear, light, moderate, heavy, storm
          --rain X            hold the rain at X, 0 to 1
          --yaw D --pitch D   turn the head, degrees; --pan D keeps turning by D a second in a recording, to look for flicker
          --preset NAME       hold one preset (seafront, oldtown, walled) instead of blending by district
          --screenshot F.png  save one frame; with --exit it runs without a window
          --record F.mp4      record a clip without a window (needs ffmpeg); --seconds N, --fps N
          --level N           picture quality for this run, 0 low to 3 highest (default as saved, or 2)
          --bench N           render N frames without a window and report frame time
          --size WxH          output size (default 1920x1080)
          --scale X           pixels drawn per pixel shown, each way (default as saved, or 1.5)
          --story ID          play a story from the stories folder
          --page NAME         open title, stories, settings, picture or pause
          --lang zh|en        language of the menus, hints and stories
          --voice yue|cmn|en|off  language of the voices
          --platform          begin on foot at the terminus; --board also gets on by itself and takes the seat of --walk or --seat
          --hub               begin on foot by the board; --bay A to E also walks to that bay and gets on
          --taxi N            begin in the back of a taxi, 1 to 3; with --board get in first
          --lanes             begin on foot and walk through the back lanes by itself
          --shop NAME         begin on foot and walk into a shop by itself: convenience, ramen, izakaya or bakery
          --stairs            begin on foot and climb the stairs beside the convenience store by itself
          --transfer          get off at the interchange and change buses by itself; needs --km shortly before it
          --bag HOW           open, held (the first thing), tour (a clip of all of it), or a thing and its page: board:7-14
          --walk ID           walk from --seat to this seat; --glide does it without view bobbing
          --hints PLACE       key hints at the bottom, top or off (off without a window); --dot shows the dot in the middle
          --brightness        start on the brightness page; --gamma X sets it for this run (default 1, or as saved)
          --panel --no-hud --fullscreen --exit
          --remote            for the workbench: takes orders on standard input, saves nothing
        """;

    public static Options? Parse(string[] a)
    {
        var o = new Options();
        bool seeded = false;
        try
        {
            for (int i = 0; i < a.Length; i++)
            {
                string Next() => ++i < a.Length ? a[i] : throw new FormatException($"{a[i - 1]} needs a value");
                float F() => float.Parse(Next(), CultureInfo.InvariantCulture);
                switch (a[i])
                {
                    case "--seed": o.Seed = ulong.Parse(Next()); seeded = true; break;
                    case "--km": o.S = F() * 1000; o.Direct = true; break;
                    case "--seat": o.Seat = Next(); o.Direct = true; break;
                    case "--outside": o.Outside = o.Direct = true; break;
                    case "--weather":
                        o.Weather = Enum.TryParse<Core.WeatherMode>(Next(), true, out var w) && Enum.IsDefined(w) ? w : throw new FormatException($"no weather {a[i]}");
                        break;
                    case "--rain": o.Rain = Math.Clamp(F(), 0, 1); break;
                    case "--signal": o.Signal = F(); o.Direct = true; break;
                    case "--eye":
                        o.Eye = [.. Next().Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture))];
                        if (o.Eye.Length != 3) throw new FormatException("--eye needs S,X,Y");
                        o.Direct = true;
                        break;
                    case "--yaw": o.Yaw = F(); break;
                    case "--pan": o.Pan = F(); break;
                    case "--pitch": o.Pitch = F(); break;
                    case "--preset": o.Preset = Next(); break;
                    case "--screenshot": o.Screenshot = Next(); break;
                    case "--record": o.Record = Next(); break;
                    case "--seconds": o.Seconds = F(); break;
                    case "--fps": o.Fps = int.Parse(Next()); break;
                    case "--bench": o.Bench = int.Parse(Next()); break;
                    case "--scale": o.Scale = Math.Clamp(F(), .25f, 2); break;
                    case "--size": var p = Next().Split('x'); (o.Width, o.Height) = (int.Parse(p[0]), int.Parse(p[1])); break;
                    case "--story": o.Story = Next(); o.Direct = true; break;
                    case "--page":
                        o.Page = Next();
                        if (o.Page is not ("title" or "stories" or "settings" or "picture" or "pause")) throw new FormatException($"no page {o.Page}");
                        break;
                    case "--lang": o.English = Next() switch { "en" => true, "zh" => false, var x => throw new FormatException($"no language {x}") }; break;
                    case "--voice": o.Voice = Next() switch { "yue" => Core.VoiceLanguage.Cantonese, "cmn" => Core.VoiceLanguage.Mandarin, "en" => Core.VoiceLanguage.English, "off" => Core.VoiceLanguage.Off, var x => throw new FormatException($"no voice {x}") }; break;
                    case "--walk": o.Walk = Next(); o.Direct = true; break;
                    case "--platform": o.Platform = o.Direct = true; break;
                    case "--board": o.Board = o.Platform = o.Direct = true; break;
                    case "--hub": o.Hub = o.Platform = o.Direct = true; break;
                    case "--bay": o.Bay = Next().ToUpperInvariant() is [>= 'A' and <= 'E'] b ? b[0] : throw new FormatException("--bay A to E"); o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--taxi": o.Taxi = int.Parse(Next()) is >= 1 and <= 3 and var cab ? cab : throw new FormatException("--taxi 1 to 3"); o.Platform = o.Direct = true; break;
                    case "--lanes": o.Tour = o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--block": o.Block = o.Tour = o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--shop": o.Shop = Enum.TryParse<Core.ShopKind>(Next(), true, out var shop) && Enum.IsDefined(shop) ? shop : throw new FormatException($"no shop {a[i]}"); o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--stairs": o.Stairs = o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--flat": o.Flat = o.Stairs = o.Hub = o.Board = o.Platform = o.Direct = true; break;
                    case "--room": o.Room = o.Hub = o.Platform = o.Direct = true; break;
                    case "--do": o.Do = [.. Next().Split(',').Select(x => x.Split('@')).Select(x => (float.Parse(x[1], CultureInfo.InvariantCulture), x[0]))]; break;
                    case "--flat2": o.WhichFlat = 1; goto case "--flat";
                    case "--transfer": o.Transfer = o.Direct = true; break;
                    case "--bag": o.Bag = Next() is var how && (how is "open" or "held" or "tour" || Core.Thing.Find(how.Split(':')[0]) is { } thing && thing.PageOf(how.Contains(':') ? how.Split(':', 2)[1] : "") >= 0) ? how : throw new FormatException("--bag open, held, tour, or a thing: " + string.Join(", ", Core.Thing.All.SelectMany(t => t.Pages.Select(p => p.Key == "" ? t.Id : $"{t.Id}:{p.Key}")))); break;
                    case "--n28": o.Fixed = true; break;
                    case "--remote": o.Remote = o.Direct = true; break;
                    case "--dot": o.Dot = true; break;
                    case "--glide": o.Glide = true; break;
                    case "--level": o.Level = Math.Clamp(int.Parse(Next()), 0, 3); break;
                    case "--hints": o.Hints = Enum.TryParse<HintPlace>(Next(), true, out var hp) && Enum.IsDefined(hp) ? hp : throw new FormatException($"no place {a[i]}"); break;
                    case "--brightness": o.Brightness = true; break;
                    case "--gamma": o.Gamma = Math.Clamp(F(), Settings.Min, Settings.Max); break;
                    case "--panel": o.Panel = true; break;
                    case "--no-hud": o.Hud = false; break;
                    case "--fullscreen": o.Fullscreen = true; break;
                    case "--exit": o.Exit = true; break;
                    case "-h" or "--help": Console.WriteLine(Help); return null;
                    default: throw new FormatException($"unknown option {a[i]}");
                }
            }
            // Another route every evening, unless one is asked for or the picture has to be repeatable.
            if (!seeded && !o.Unattended && !o.Fixed) o.Seed = (ulong)Random.Shared.Next(1, 100000);
            return o;
        }
        catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException)
        {
            Console.Error.WriteLine(e.Message + "\n" + Help);
            return null;
        }
    }
}
