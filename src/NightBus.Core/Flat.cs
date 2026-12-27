using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The one flat that can be entered: behind the blue door at the top of the stairs beside the convenience store, over the shutter
/// next to them, in the balcony of green glass above the regulator's office. The measures are those of its stairs, see Stairway,
/// and follow flat() and flat_leaf() of build_shops.py: aside along the front, depth in from it, below 0 out on the balcony.
/// </summary>
public static class Flat
{
    public const string Module = "flat_home", Leaf = "flat_door_blue", Glass = "tl_floor_b_clear";
    /// <summary>The walls: that of the stairs with the door in it, the one across, the one at the back, and the parapet of the balcony.</summary>
    public const float Near = Stairway.Left - .08f, Far = -4.42f, Back = 5.50f, Parapet = -.45f;
    /// <summary>The middle of the bay, where the model stands.</summary>
    public const float Middle = -3.0f;
    public const float Door = 1.90f, DoorHalf = .31f, High = 2.86f;
    /// <summary>How far the door swings, until it lies against the wall: radians, seen from above against the clock.</summary>
    public const float Swing = -176 * MathF.PI / 180;

    /// <summary>The floor there; null outside.</summary>
    public static float? Level(float aside, float depth)
        => aside > Far && aside <= Near && depth > Parapet && depth < Back || aside > Near && aside <= Stairway.Left && MathF.Abs(depth - Door) < DoorHalf ? Stairway.Top : null;

    /// <summary>What stands in it: aside from, to, depth from, to.</summary>
    public static readonly (float A0, float A1, float D0, float D1)[] Things =
    [
        (-1.58f, Near, Parapet, .10f),                                                                     // what is left of the street wall
        (Far, Middle - .46f, 3.40f, 3.49f), (Middle + .26f, Near, 3.40f, 3.49f), (Middle + .42f, Near, 3.40f, Back),    // the partition, the bathroom
        (Far, Middle - .90f, 2.12f, 3.40f),                                                                // the kitchen bench
    ];
    public static readonly (float A, float D, float R) Lamp = (Middle - .86f, .62f, .16f);
}

/// <summary>A door on a hinge that opens and shuts when somebody asks it to.</summary>
public sealed class HingedDoor
{
    private const float Seconds = 1.15f;
    private float _t;
    public bool Opening { get; private set; }
    /// <summary>0 shut, 1 open; it starts and stops gently.</summary>
    public float Open => _t * _t * (3 - 2 * _t);
    public void Turn() => Opening = !Opening;
    public void Update(float dt) => _t = Math.Clamp(_t + (Opening ? dt : -dt) / Seconds, 0, 1);
}
