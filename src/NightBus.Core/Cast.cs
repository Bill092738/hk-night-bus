namespace NightBus.Core;

/// <summary>The people of the street: assets/people/who_ID.glb. A pedestrian's Placement.Palette is an index into Street.</summary>
public static class Cast
{
    public static readonly string[] Street = ["bm02", "fa05", "ma10", "bf03", "ma03", "fa12", "bm01", "ma07", "fa03", "ma09", "bm06", "ma02"];
    public const string Driver = "bm06";
    public static char Sex(string who) => who.Contains('f') ? 'f' : 'm';
}
