using System.Text.Json.Serialization;

namespace NightBus.Core;

/// <summary>Which way the bus turns at a junction.</summary>
public enum Turn { None, Left, Right }

/// <summary>A gap in the street wall. Half is the opening, RoadHalf the side carriageway; the rest is pavement.</summary>
public readonly record struct Junction([property: JsonPropertyName("at")] float S, bool Left, bool Right, bool Signals, string Name, string English)
{
    public const float Half = 6, RoadHalf = 3.5f;
    /// <summary>Crossings sit just outside the opening; the stop line is a metre short of the first row of studs.</summary>
    public const float CrossingWidth = 2.8f;
    /// <summary>A turn is a quarter circle of 24 m along the middle of the road. The street the bus comes from goes on, and one leads off the other way.</summary>
    public const int ArcHalf = 12;
    public const float ArcRadius = 2 * ArcHalf / (MathF.PI / 2);
    /// <summary>On the outside of a turn the walls run straight on for this far, up to the corners of the other streets.</summary>
    public const int WallPast = 9;
    /// <summary>Half the width of the streets that leave a turn, from wall to wall.</summary>
    public const float TurnArmHalf = ArcRadius - WallPast;
    public Turn Turn { get; init; }
    /// <summary>Another road passes over this crossroads on a flyover, along the side streets.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Flyover { get; init; }
    /// <summary>-1 left, 1 right, 0 straight on.</summary>
    [JsonIgnore] public int Way => Turn switch { Turn.Left => -1, Turn.Right => 1, _ => 0 };
    /// <summary>Metres before and after S that belong to the junction.</summary>
    [JsonIgnore] public float Extent => Turn == Turn.None ? Half : ArcHalf;
    [JsonIgnore] public float NearCrossing => S - Extent - 0.4f - CrossingWidth;
    [JsonIgnore] public float FarCrossing => S + Extent + 0.4f;
    [JsonIgnore] public float StopLine => NearCrossing - 1.1f;
    /// <summary>The wall on the inside of a turn goes round the corner without a gap.</summary>
    public bool Opens(int side) => Turn == Turn.None ? side < 0 ? Left : Right : side == -Way;
    /// <summary>Half the gap in the wall, measured along the way of the bus.</summary>
    [JsonIgnore] public float Gap => Turn == Turn.None ? Half : ArcHalf - WallPast;
}

/// <summary>S is where the middle of the bus halts; the queue starts at its front door.</summary>
public readonly record struct BusStop(string Name, string English, [property: JsonPropertyName("at")] float S, bool Shelter)
{
    public const float FrontDoor = 4.95f;
    /// <summary>A market, a school, an estate: the bus takes its time here, while at a small stop it only opens and shuts its doors.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Major { get; init; }
    [JsonIgnore] public float Pole => S + FrontDoor + 1.3f;
    /// <summary>Kept for getting off the bus later: metres each way along the street.</summary>
    public const float WalkRange = 80;
}

/// <summary>Crossing: people run over the street in front of the bus. Taxi: one has stalled in the way. Works: a narrow place by the kerb. Dark: the power is out for a stretch.</summary>
public enum HappeningKind { Crossing, Taxi, Works, Dark }

/// <summary>Something that happens on the way, at S metres along it.</summary>
public readonly record struct Happening(HappeningKind Kind, [property: JsonPropertyName("at")] float S)
{
    /// <summary>Metres before and after S that it takes up.</summary>
    public const float WorksHalf = 8, DarkHalf = 32;
    [JsonIgnore] public float Half => Kind switch { HappeningKind.Works => WorksHalf, HappeningKind.Dark => DarkHalf, _ => 5 };
}

/// <summary>
/// Where the bus goes: how long each district is, and where the stops and side streets are. The seed fills in the rest.
/// Every route starts at the harbour terminus. Problems() says what the generator cannot build.
/// </summary>
public sealed record Route
{
    public const int SeafrontTo = 108;
    public const float TerminusStop = 46;
    public const int MaxLength = 3600, MaxStops = 12;

    public string Number { get; init; } = "N28";
    public string Destination { get; init; } = "渡輪碼頭";
    /// <summary>Metres of street. It must run on past the last stop, or the city would end in view.</summary>
    public int Length { get; init; } = 800;
    /// <summary>Old shopping street before this, walled block after it.</summary>
    public int WalledFrom { get; init; } = 420;
    public IReadOnlyList<Junction> Junctions { get; init; } =
        [new(216, true, true, true, "平瀾街", "PING LAN STREET"), new(378, false, true, false, "燈塔里", "TANG TAP LANE")];
    public IReadOnlyList<BusStop> Stops { get; init; } =
    [
        new("海旁總站", "Hoi Pong Terminus", TerminusStop, true), new("平瀾街口", "Ping Lan Street", 262, true),
        new("石井里", "Shek Tseng Lane", 520, false), new("舊墟尾", "Kau Hui Mei", 700, false),
    ];

    /// <summary>In order. Most routes written by hand have none.</summary>
    public IReadOnlyList<Happening> Happenings { get; init; } = [];

    /// <summary>Between the old town and the walled block, or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Highway? Highway { get; init; }

    /// <summary>Where a footbridge crosses the street: between two houses in the old town, on stairs of its own over a trunk road.</summary>
    public IReadOnlyList<float> Footbridges { get; init; } = [];

    public static readonly Route Default = new();

    public District DistrictAt(float s) => s < SeafrontTo ? District.Seafront : Highway?.Has(s) == true ? District.Highway : s < WalledFrom ? District.OldTown : District.Walled;

    /// <summary>0 in the old town, 1 in the walled block, eased across the boundary (used for presets).</summary>
    public float WalledBlend(float s)
    {
        float t = Math.Clamp((s - (WalledFrom - 25)) / 40f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float SeafrontBlend(float s)
    {
        float t = Math.Clamp((s - (SeafrontTo - 28)) / 50f, 0, 1);
        return 1 - t * t * (3 - 2 * t);
    }

    /// <summary>0 in the streets, 1 up on the expressway; a trunk road lies in between.</summary>
    public float HighwayBlend(float s) => Highway is { Level: true } a ? .45f * Math.Clamp(Math.Min(s - a.From, a.To - s) / 40, 0, 1) : Highway is { } h ? Math.Clamp(h.Lift(s) / Highway.Height, 0, 1) : 0;

    /// <summary>True where the pavement on this side is interrupted (plus a margin), so street furniture keeps off.</summary>
    public bool Opening(float s, int side, float margin = 0)
        => s < SeafrontTo + margin || Highway is { } h && s > h.From - margin && s < h.To + margin || Junctions.Any(j => j.Opens(side) && Math.Abs(s - j.S) < j.Gap + margin);

    /// <summary>No lamps, no signs, no light in any window.</summary>
    public bool Dark(float s) => Happenings.Any(h => h.Kind == HappeningKind.Dark && Math.Abs(s - h.S) < Happening.DarkHalf);

    /// <summary>Under a footbridge, or within a margin of it.</summary>
    public bool Bridged(float s, float margin = 0) => Footbridges.Any(b => Math.Abs(b - s) < BridgeHalf + margin);
    /// <summary>Half the width of a footbridge, and the height of its floor above the road.</summary>
    public const float BridgeHalf = 1.5f, BridgeFloor = 6.55f;

    /// <summary>In the bend of a turn, or within a margin of it.</summary>
    public bool Bends(float s, float margin = 0) => Junctions.Any(j => j.Turn != Turn.None && Math.Abs(s - j.S) < Junction.ArcHalf + margin);

    /// <summary>Pavement taken by a stop, or by a crossing and its signals.</summary>
    public bool Reserved(float s, int side)
        => side < 0 && Stops.Any(b => s > b.S - 4 && s < b.Pole + 1.5f) || Junctions.Any(j => j.Signals && s > j.StopLine - 2 && s < j.FarCrossing + 5);

    public float RoadHalf(float s)
        => Highway?.Has(s) == true ? 2.25f : 2.25f - 0.25f * Math.Clamp((s - (WalledFrom - 15)) / 15f, 0, 1);

    /// <summary>In plain words, for whoever wrote the route. Empty means the generator can build it.</summary>
    public List<string> Problems()
    {
        var e = new List<string>();
        if (Stops.Count is < 2 or > MaxStops) { e.Add($"a route needs 2 to {MaxStops} stops, not {Stops.Count}"); return e; }
        if (Length > MaxLength) e.Add($"length {Length} is over {MaxLength} m");
        // The walls are made of 3 m shopfronts between the openings.
        void Bays(string what, float at)
        {
            if (at != MathF.Round(at / 3) * 3) e.Add($"{what} at {at} must be a multiple of 3, e.g. {MathF.Round(at / 3) * 3}");
        }
        Bays("walledFrom", WalledFrom);
        if (WalledFrom < SeafrontTo + 60) e.Add($"walledFrom {WalledFrom} leaves no old town; use {SeafrontTo + 60} or more");
        if (Length < WalledFrom + 60) e.Add($"length {Length} leaves no walled block; use {WalledFrom + 60} or more");
        if (Stops[0].S != TerminusStop || !Stops[0].Shelter) e.Add($"the first stop is the terminus: at {TerminusStop}, with shelter true");
        if (Length < Stops[^1].S + 100) e.Add($"length {Length} must run 100 m past the last stop, to {Stops[^1].S + 100:F0}");
        for (int i = 0; i < Stops.Count; i++)
        {
            var b = Stops[i];
            if (string.IsNullOrWhiteSpace(b.Name) || string.IsNullOrWhiteSpace(b.English)) e.Add($"stop {i} needs a name and an english name");
            if (i == 0) continue;
            if (b.S < Stops[i - 1].S + 60) e.Add($"{b.Name}: stops must be in order and 60 m apart");
            if (b.S < SeafrontTo + 30) e.Add($"{b.Name}: too close to the terminus; use {SeafrontTo + 30} or more");
            if (Math.Abs(b.S - WalledFrom) < 25) e.Add($"{b.Name}: within 25 m of walledFrom, where the road narrows");
            if (Highway is { } way && b.S == way.Interchange) { if (!b.Shelter) e.Add($"{b.Name}: an interchange has a shelter"); continue; }
            if (b.Shelter && b.S > WalledFrom) e.Add($"{b.Name}: the pavement of the walled block is too narrow for a shelter");
            if (Junctions.Any(j => b.S + 8 > j.StopLine && b.S - 8 < j.FarCrossing + 6)) e.Add($"{b.Name}: too close to a side street");
        }
        for (int i = 0; i < Junctions.Count; i++)
        {
            var j = Junctions[i];
            Bays(j.Name, j.S);
            if (string.IsNullOrWhiteSpace(j.Name) || string.IsNullOrWhiteSpace(j.English)) e.Add($"junction {i} needs a name and an english name");
            if (!j.Left && !j.Right) e.Add($"{j.Name}: a side street opens to the left, the right or both");
            if (j.Turn != Turn.None && !(j.Signals && j.Left && j.Right)) e.Add($"{j.Name}: a turn needs traffic lights, left true and right true");
            if (j.Signals && !(j.Left && j.Right)) e.Add($"{j.Name}: traffic lights need a street on both sides");
            if (j.S < SeafrontTo + 36 || j.S > WalledFrom - 36) e.Add($"{j.Name}: side streets lie in the old town, from {SeafrontTo + 36} to {WalledFrom - 36}");
            if (i > 0 && j.Turn != Turn.None && Junctions.Take(i).LastOrDefault(q => q.Turn != Turn.None) is { S: > 0 } last && (j.S < last.S + 120 || j.Turn == last.Turn))
                e.Add($"{j.Name}: turns must be 120 m apart, and left and right in turn, or the route would run into itself");
            if (i > 0 && j.S < Junctions[i - 1].S + 72) e.Add($"{j.Name}: side streets must be in order and 72 m apart");
        }
        if (Highway is { } h0) e.AddRange(h0.Problems(this));
        foreach (var j in Junctions.Where(j => j.Flyover)) if (!j.Signals || j.Turn != Turn.None) e.Add($"{j.Name}: a flyover needs traffic lights and a street straight on");
        for (int i = 0; i < Footbridges.Count; i++)
        {
            float b = Footbridges[i];
            if (i > 0 && b < Footbridges[i - 1] + 30) e.Add($"footbridge at {b}: they must be in order and 30 m apart");
            if (Highway is { Level: true } avenue && avenue.Has(b))
            {
                if (b < avenue.From + avenue.Flat(true) + 18 || b > avenue.To - avenue.Flat(false) - 18 || avenue.OnLand(b - 16) > 0 || avenue.OnLand(b + 16) > 0) e.Add($"footbridge at {b}: its stairs need 18 m of houses on each side");
            }
            else if (b < SeafrontTo + 9 || b > (Highway?.From ?? WalledFrom) - 6) e.Add($"footbridge at {b}: they cross the old town or a trunk road");
            else if (Junctions.Any(j => Math.Abs(b - j.S) < j.Extent + (j.Flyover ? 12 : 5))) e.Add($"footbridge at {b}: too close to a side street");
        }
        for (int i = 0; i < Happenings.Count; i++)
        {
            var h = Happenings[i];
            string what = $"{h.Kind} at {h.S}";
            if (h.S - h.Half < SeafrontTo + 10 || h.S + h.Half > Stops[^1].S) e.Add($"{what}: must lie between {SeafrontTo + 10} and the last stop");
            if (i > 0 && h.S - h.Half < Happenings[i - 1].S + Happenings[i - 1].Half + 20) e.Add($"{what}: happenings must be in order, with 20 m between them");
            // The bus should not be held up in two ways at once.
            float room = h.Kind == HappeningKind.Dark ? 4 : 22;
            if (Stops.Any(b => Math.Abs(b.S - h.S) < h.Half + room)) e.Add($"{what}: too close to a stop");
            if (Junctions.Any(j => h.S + h.Half + room > j.StopLine && h.S - h.Half - room < j.FarCrossing + 4)) e.Add($"{what}: too close to a side street");
        }
        return e;
    }
}
