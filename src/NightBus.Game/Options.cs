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
    public string? Preset, Screenshot, Record, Story;
    public float Seconds = 30, Yaw, Pitch, Scale = 1.5f;
    public int Width = 1920, Height = 1080, Fps = 60, Bench;
    public bool Outside, Exit, Panel, Hud = true, Fullscreen, Brightness, Menu;
    /// <summary>For the player's screen; null takes the saved value, or 1 without a window.</summary>
    public float? Gamma;

    public bool Unattended => Record != null || Bench > 0 || (Screenshot != null && Exit);

    private const string Help = """
        usage: NightBus [options]
          --seed N            street seed (default 1234)
          --km X              start X km along the street, already moving
          --seat ID           seat from assets/seats.json, e.g. U01A, L05D (default U01A)
          --outside           follow camera instead of a seat
          --eye S,X,Y         stand in the street instead: metres along, right of centre, up
          --signal T          start the traffic lights T seconds into their 48 s cycle (0 green, 25 crossing)
          --weather NAME      auto (default), clear, light, moderate, heavy, storm
          --rain X            hold the rain at X, 0 to 1
          --yaw D --pitch D   turn the head, degrees
          --preset NAME       hold one preset (seafront, oldtown, walled) instead of blending by district
          --screenshot F.png  save one frame; with --exit it runs without a window
          --record F.mp4      record a clip without a window (needs ffmpeg); --seconds N, --fps N
          --bench N           render N frames without a window and report frame time
          --size WxH          output size (default 1920x1080)
          --scale X           internal render scale (default 1.5; use 0.75 on weak GPUs)
          --story ID          play a story from the stories folder; --menu opens the list
          --brightness        start on the brightness page; --gamma X sets it for this run (default 1, or as saved)
          --panel --no-hud --fullscreen --exit
        """;

    public static Options? Parse(string[] a)
    {
        var o = new Options();
        try
        {
            for (int i = 0; i < a.Length; i++)
            {
                string Next() => ++i < a.Length ? a[i] : throw new FormatException($"{a[i - 1]} needs a value");
                float F() => float.Parse(Next(), CultureInfo.InvariantCulture);
                switch (a[i])
                {
                    case "--seed": o.Seed = ulong.Parse(Next()); break;
                    case "--km": o.S = F() * 1000; break;
                    case "--seat": o.Seat = Next(); break;
                    case "--outside": o.Outside = true; break;
                    case "--weather":
                        o.Weather = Enum.TryParse<Core.WeatherMode>(Next(), true, out var w) && Enum.IsDefined(w) ? w : throw new FormatException($"no weather {a[i]}");
                        break;
                    case "--rain": o.Rain = Math.Clamp(F(), 0, 1); break;
                    case "--signal": o.Signal = F(); break;
                    case "--eye":
                        o.Eye = [.. Next().Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture))];
                        if (o.Eye.Length != 3) throw new FormatException("--eye needs S,X,Y");
                        break;
                    case "--yaw": o.Yaw = F(); break;
                    case "--pitch": o.Pitch = F(); break;
                    case "--preset": o.Preset = Next(); break;
                    case "--screenshot": o.Screenshot = Next(); break;
                    case "--record": o.Record = Next(); break;
                    case "--seconds": o.Seconds = F(); break;
                    case "--fps": o.Fps = int.Parse(Next()); break;
                    case "--bench": o.Bench = int.Parse(Next()); break;
                    case "--scale": o.Scale = Math.Clamp(F(), .25f, 2); break;
                    case "--size": var p = Next().Split('x'); (o.Width, o.Height) = (int.Parse(p[0]), int.Parse(p[1])); break;
                    case "--story": o.Story = Next(); break;
                    case "--menu": o.Menu = true; break;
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
            return o;
        }
        catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException)
        {
            Console.Error.WriteLine(e.Message + "\n" + Help);
            return null;
        }
    }
}
