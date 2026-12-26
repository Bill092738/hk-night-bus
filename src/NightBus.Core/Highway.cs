using System.Text.Json.Serialization;

namespace NightBus.Core;

/// <summary>
/// A stretch of expressway in a route. The bus comes out of a street, crosses a road at its foot, climbs a ramp between
/// the houses and drives in the lane by the hard shoulder; at the other end everything happens the other way round.
/// All measures here are across the way of the bus: x = 0 is the middle of its lane, right is towards the other carriageway.
/// Everything that is drawn, stands or drives on it asks these functions, so a change of width happens in one place.
/// With Level it is a trunk road of the city instead: as many lanes, but down in the street, with pavements and houses beside
/// it, footbridges over it and trees; and through the hill if there is one.
/// </summary>
public sealed record Highway([property: JsonPropertyName("from")] int From, [property: JsonPropertyName("to")] int To)
{
    /// <summary>A trunk road on the ground instead of an expressway on a viaduct.</summary>
    public bool Level { get; init; }
    /// <summary>Lanes each way.</summary>
    public int Lanes { get; init; } = 2;
    /// <summary>Where the middle of the bus halts at the platforms beside the carriageway, or 0 without any.</summary>
    public float Interchange { get; init; }
    /// <summary>Both portals of a tunnel, or 0 and 0.</summary>
    public int TunnelFrom { get; init; }
    public int TunnelTo { get; init; }
    /// <summary>A roundabout instead of a crossing road at its beginning or its end, see <see cref="Roundabout"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RoundFrom { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RoundTo { get; init; }
    /// <summary>Its name, without the word for expressway, and the number on the yellow shield.</summary>
    public string Name { get; init; } = "海旁";
    public string English { get; init; } = "Hoi Pong";
    public int Number { get; init; } = 6;

    /// <summary>Level ground at the foot of each ramp, with the road that crosses there; the first Cross metres are its opening between the houses.</summary>
    public const float Apron = 18, Cross = 12;
    /// <summary>The opening between the houses at one end, and the level ground from there to where the lanes begin.</summary>
    public float Mouth(bool start) => (start ? RoundFrom : RoundTo) ? Roundabout.Span : Cross;
    public float Flat(bool start) => Mouth(start) + Apron - Cross;
    /// <summary>How high the deck lies above the streets, and the steepness of the ramps (TPDM allows 8 % at most).</summary>
    public const float Height = 8, Slope = .06f, Ease = 20, Ramp = Height / Slope + Ease;
    public const float LaneWidth = 3.65f, Reserve = 2.6f, Shoulder = 2.0f, RightStrip = .6f;
    /// <summary>From the edge of the deck to the houses.</summary>
    public const float StreetBeside = 6.6f;
    public const float Limit = 17f, LevelLimit = 14f;
    /// <summary>Beside the houses of a trunk road there is only a gutter, and then the pavement.</summary>
    public const float Gutter = .45f, Pavement = 4.6f;
    private float Verge => Level ? Gutter : Shoulder;
    private float Beside => Level ? Pavement : StreetBeside;
    /// <summary>How long each ramp is.</summary>
    [JsonIgnore] public float Climb => Level ? 0 : Ramp;

    public bool Has(float s) => s > From && s < To;
    [JsonIgnore] public float MainFrom => From + Flat(true) + Climb;
    [JsonIgnore] public float MainTo => To - Flat(false) - Climb;
    [JsonIgnore] public bool HasTunnel => TunnelTo > TunnelFrom;
    [JsonIgnore] public bool HasInterchange => Interchange > 0;

    /// <summary>Height of the way of the bus above the streets at both ends.</summary>
    public float Lift(float s)
    {
        if (Level) return 0;
        float d = Math.Min(s - From - Flat(true), To - Flat(false) - s);
        return d <= 0 ? 0 : d < Ease ? Slope * d * d / (2 * Ease) : d < Ramp - Ease ? Slope * (d - Ease / 2) : d < Ramp ? Height - Slope * (Ramp - d) * (Ramp - d) / (2 * Ease) : Height;
    }

    /// <summary>Metres of taper before and after the platforms, how long they are, and how far over the carriageway lies there.</summary>
    public const float Taper = 84, PlatformBefore = 34, PlatformAfter = 26, Aside = 9.2f;
    /// <summary>So much of the platform at its two ends is dug up or hoarded off, which is why nobody can walk on there.</summary>
    public const float WorksBefore = 6, WorksAfter = 6.6f;

    private static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    /// <summary>1 beside the platforms, 0 in the lane, and in between on the way in and out.</summary>
    public float ByPlatform(float s) => !HasInterchange ? 0 : Math.Min(Smooth((s - (Interchange - PlatformBefore - Taper)) / Taper), Smooth((Interchange + PlatformAfter + Taper - s) / Taper));
    /// <summary>The bus leaves the carriageway for the platforms: the carriageway then lies this much further right.</summary>
    public float Shift(float s) => Aside * ByPlatform(s);
    public float Veer(float s) => Shift(s + .5f) - Shift(s - .5f);

    /// <summary>The toll plaza of a tunnel lies beside the platforms: the lanes spread out, with a booth between every two.</summary>
    [JsonIgnore] public bool HasToll => HasInterchange && HasTunnel;
    public const float Island = 2.3f, TollHalf = 9, TollTaper = 62;
    [JsonIgnore] public float TollAt => Interchange - 6;
    public float ByToll(float s) => !HasToll ? 0 : 1 - Smooth((Math.Abs(s - TollAt) - TollHalf) / TollTaper);
    /// <summary>From the middle of one lane to that of the next.</summary>
    public float Pitch(float s) => LaneWidth + Island * ByToll(s);

    /// <summary>Middle of a lane. 0 is by the hard shoulder.</summary>
    public float Lane(int lane, float s) => NearLeft(s) + (lane + .5f) * Pitch(s);
    public float NearLeft(float s) => Shift(s) - LaneWidth / 2;
    public float NearRight(float s) => NearLeft(s) + Lanes * Pitch(s);
    public float Middle(float s) => NearRight(s) + Reserve / 2;
    public float FarLeft(float s) => NearRight(s) + Reserve;
    public float FarRight(float s) => FarLeft(s) + Lanes * Pitch(s);
    /// <summary>Lane 0 of the other carriageway is by its own hard shoulder, furthest right.</summary>
    public float FarLane(int lane, float s) => FarRight(s) - (lane + .5f) * Pitch(s);
    /// <summary>Inner faces of the parapets.</summary>
    public float DeckLeft(float s) => -LaneWidth / 2 - Verge - (PlatformWidth + Shoulder - Verge) * Smooth(ByPlatform(s) * 2 - 1);
    public float DeckRight(float s) => FarRight(s) + Verge;
    /// <summary>The island between the lane at the platform and the carriageway: beside it one bus can pass another.</summary>
    public const float IslandFrom = 5.75f;
    public const float PlatformWidth = 3.4f, Parapet = .32f;
    /// <summary>The houses along the streets below.</summary>
    public float Wall(int side, float s) => side < 0 ? DeckLeft(s) - Parapet - Beside : DeckRight(s) + Parapet + Beside;
    /// <summary>Where the slope of a hill begins: at the line of the houses while the ground climbs, right behind the edge of the road on the hill.</summary>
    public float SlopeFoot(int side, float s) => (side < 0 ? DeckLeft(s) : DeckRight(s)) + side * (Parapet + (1 - OnLand(s)) * (Beside + .4f));

    /// <summary>Hills: here the ground comes up to the road.</summary>
    [JsonIgnore] public (float From, float To) Land
    {
        get
        {
            float a = float.MaxValue, b = float.MinValue;
            if (HasInterchange) (a, b) = (Interchange - PlatformBefore - Taper, Interchange + PlatformAfter + Taper);
            if (HasTunnel) (a, b) = (Math.Min(a, TunnelFrom - 30), Math.Max(b, TunnelTo + 30));
            return a < b ? (a, b) : (0, 0);
        }
    }
    public const float Foot = 60;
    /// <summary>1 where the road lies on the ground of a hill, 0 on the viaduct.</summary>
    public float OnLand(float s) => Land is not { To: > 0 } l ? 0 : Math.Min(Smooth((s - l.From + Foot) / Foot), Smooth((l.To + Foot - s) / Foot));
    /// <summary>How far below the road the ground is.</summary>
    public float Under(float s) => Lift(s) * (1 - OnLand(s));
    /// <summary>How high the slopes beside the road are: hills about as tall as a house, and higher where the tunnel goes in.</summary>
    public float Rise(float s) => OnLand(s) * (7 + 2.2f * MathF.Sin(s * .047f) + 1.3f * MathF.Sin(s * .131f + 1) + (HasTunnel ? 8 * Smooth(1 - Math.Max(TunnelFrom - s, s - TunnelTo) / 45) : 0));
    /// <summary>1 under the roof of the tunnel, where no rain falls.</summary>
    public float Covered(float s) => !HasTunnel ? 0 : Smooth((Math.Min(s - TunnelFrom, TunnelTo - s) + 3) / 8);
    public bool InTunnel(float s, float margin = 0) => HasTunnel && s > TunnelFrom - margin && s < TunnelTo + margin;

    /// <summary>What the driver keeps to at s.</summary>
    public float Speed(float s, float street)
    {
        const float Up = .75f, Down = .85f;
        float a = From + Flat(true), b = To - Flat(false), v = Level ? LevelLimit : Limit;
        if (HasInterchange && s > Interchange - PlatformBefore - Taper && s < Interchange + PlatformAfter + Taper * .5f) v = 11.5f;
        return Math.Min(v, s < a || s > b ? street : Math.Min(MathF.Sqrt(street * street + 2 * Up * (s - a)), MathF.Sqrt(street * street + 2 * Down * (b - s))));
    }

    public IEnumerable<string> Problems(Route r)
    {
        if (Lanes is < 2 or > 3) yield return $"an expressway has 2 or 3 lanes each way, not {Lanes}";
        if (From % 3 != 0) yield return $"expressway from {From} must be a multiple of 3";
        if (To != r.WalledFrom) yield return $"the expressway must end where the walled block begins, at {r.WalledFrom}, not {To}";
        if (From < Route.SeafrontTo + 60) yield return $"expressway from {From}: use {Route.SeafrontTo + 60} or more";
        if (MainTo - MainFrom < 90) yield return $"expressway from {From} to {To} is too short for its ramps; it needs {Flat(true) + Flat(false) + 2 * Climb + 90:F0} m";
        if (Land is { To: > 0 } l && (l.From - Foot < MainFrom || l.To + Foot > MainTo)) yield return "the interchange and the tunnel must lie between the ramps";
        if (HasTunnel && TunnelTo - TunnelFrom < 60) yield return "a tunnel is at least 60 m long";
        if (HasTunnel && HasInterchange && !(Interchange + PlatformAfter + Taper + 20 <= TunnelFrom || Interchange - PlatformBefore - Taper - 20 >= TunnelTo)) yield return "the interchange must not lie in the tunnel";
        if (HasInterchange && r.Stops.All(b => b.S != Interchange)) yield return $"the interchange at {Interchange} needs a stop there";
        foreach (var b in r.Stops) if (b.S != Interchange && b.S > From - 30 && b.S < To + 25) yield return $"{b.Name}: no stops on the expressway or within 30 m of it, except at its interchange";
        foreach (var j in r.Junctions) if (j.S > From - 45) yield return $"{j.Name}: side streets must lie 45 m before the expressway";
        foreach (var h in r.Happenings) if (h.S + h.Half > From - 20 && h.S - h.Half < To + 10) yield return $"{h.Kind} at {h.S}: not on the expressway";
    }
}
