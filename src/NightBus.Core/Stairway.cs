namespace NightBus.Core;

/// <summary>
/// The stairs of a tenement, as in stairway() of build_shops.py: a passage no wider than its door, half a storey up to a
/// landing with two doors, about turn, and the other half back towards the street to two more. Depth is metres in from the
/// front of the house, aside metres from the middle of the door along the front; the way back is on the lower side.
/// </summary>
public static class Stairway
{
    /// <summary>The model; and the one with an opening where a door at the top is not just a picture, see Flat.</summary>
    public const string Module = "tl_ground_stair_in", Home = "tl_ground_stair_home";
    public static bool Is(string module) => module is Module or Home;
    /// <summary>Half the width of the passage and of the first flight; the second runs from Left to Spine.</summary>
    public const float Half = .42f, Spine = -.50f, Left = -1.32f;
    /// <summary>Where the first flight begins, where one turns, the wall behind, and the wall at the end of the way back.</summary>
    public const float From = 2.35f, Turn = 4.60f, Deep = 5.70f, End = 1.36f;
    public const int Steps = 10;
    public const float Going = .225f, Rise = .1805f, Floor = .16f, Middle = Floor + Steps * Rise, Top = Middle + Steps * Rise;

    /// <summary>The ground there; null in a wall or outside.</summary>
    public static float? Level(float aside, float depth)
    {
        if (depth is <= 0 or >= Deep || aside is <= Left or >= Half) return null;
        if (depth >= Turn) return Middle;
        if (aside > -Half) return Floor + Math.Clamp((depth - From + Going) / Going, 0, Steps) * Rise;
        if (aside < Spine && depth > End) return Middle + Math.Clamp((Turn - depth) / Going, 0, Steps) * Rise;
        return null;
    }
}
