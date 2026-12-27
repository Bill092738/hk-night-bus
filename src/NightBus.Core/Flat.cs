using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The flats that can be entered, each behind the blue door at the top of some stairs at the terminus. The measures are those of the
/// stairs, see Stairway, and follow flat() and flat_leaf() of build_shops.py: aside along the front, depth in from it, below 0 outside
/// the wall of the street. All have the same rooms; what differs is the front.
/// </summary>
/// <param name="Module">The rooms.</param>
/// <param name="Front">The floor of the facade that is there in any case, and Clear, the same with glass one sees through.</param>
/// <param name="Parapet">How far towards the window one can walk.</param>
/// <param name="Pane">Where the glass is, metres outside the wall.</param>
/// <param name="Keyed">Locked until somebody uses the keys. Until then its rooms are not even read, and the front keeps its painted window.</param>
public sealed record Flat(string Module, string Front, string Clear, float Parapet, float Pane, bool Keyed = false)
{
    /// <summary>Beside the convenience store: an enclosed balcony above the regulator's office.</summary>
    public static readonly Flat Balcony = new("flat_home", "tl_floor_b", "tl_floor_b_clear", -.45f, .67f);
    /// <summary>At the end of the back lane: a deep ledge in a box of sheet iron, looking down the lane round the block.</summary>
    public static readonly Flat Lane = new("flat_lane", "wl_floor_b", "wl_floor_b_clear", .10f, 1.0f, true);

    public const string Leaf = "flat_door_blue";
    /// <summary>The walls: that of the stairs with the door in it, the one across, and the one at the back.</summary>
    public const float Near = Stairway.Left - .08f, Far = -4.42f, Back = 5.50f;
    /// <summary>The middle of the bay, where the model stands.</summary>
    public const float Middle = -3.0f;
    public const float Door = 1.90f, DoorHalf = .31f, High = 2.86f;
    /// <summary>How far the door swings, until it lies against the wall: radians, seen from above against the clock.</summary>
    public const float Swing = -176 * MathF.PI / 180;

    /// <summary>The floor there; null outside.</summary>
    public float? Level(float aside, float depth)
        => aside > Far && aside <= Near && depth > Parapet && depth < Back || aside > Near && aside <= Stairway.Left && MathF.Abs(depth - Door) < DoorHalf ? Stairway.Top : null;

    /// <summary>The bathroom of the flat over the lane, behind a door of its own that opens into it: the middle of its opening, its hinge, how deep
    /// in the partition it shuts, and how far it swings.</summary>
    public const string BathLeaf = "flat_door_bath";
    public const float Bath = Middle + 1.00f, BathHinge = Bath + DoorHalf, BathDepth = 3.46f, BathSwing = -100 * MathF.PI / 180;
    /// <summary>The furnished one, as in blender/build_room.py. There x is aside - Middle, and z is -depth.</summary>
    private static readonly (float A0, float A1, float D0, float D1)[] ThingsOfLane =
    [
        (Far, Near, .10f, .62f),                                                                           // the bed, drawn out into the room
        (Far, Middle - .72f, 1.98f, 3.40f), (Far, Middle + .21f, 1.50f, 1.98f),                            // the kitchen and its arm
        (Middle + 1.40f, Near, .69f, 1.51f),                                                               // the cupboard for shoes
        (Far, Middle - .515f, 3.38f, 3.51f), (Middle + .315f, Bath - DoorHalf, 3.38f, 3.49f), (BathHinge, Near, 3.40f, 3.49f), (Middle + .42f, Middle + .51f, 3.40f, Back),
        (Far, Middle - .76f, 3.49f, Back), (Middle - .32f, Middle + .08f, 4.99f, 5.38f),                   // the wardrobe, a pouf
        (Middle + .86f, Middle + 1.28f, 4.64f, Back), (Middle + 1.38f, Near, 5.05f, Back), (Middle + .51f, Middle + .80f, 3.74f, 4.18f), (Middle + .51f, Middle + .62f, 4.42f, Back),        // the pan, the bin, the basin, a ledge
        (Middle + 1.47f, Near, 4.48f, 4.76f),                                                              // the shower
    ];
    public (float A0, float A1, float D0, float D1)[] Things => Keyed ? ThingsOfLane : ThingsOfBalcony;

    /// <summary>What stands in it: aside from, to, depth from, to.</summary>
    private static readonly (float A0, float A1, float D0, float D1)[] ThingsOfBalcony =
    [
        (-1.58f, Near, -.45f, .10f),                                                                       // what is left of the street wall
        (Far, Middle - .46f, 3.40f, 3.49f), (Middle + .26f, Near, 3.40f, 3.49f), (Middle + .42f, Near, 3.40f, Back),    // the partition, the bathroom
        (Far, Middle - .90f, 2.12f, 3.40f),                                                                // the kitchen bench
    ];
    /// <summary>The floor lamp of the bare one; the two stools of the other.</summary>
    public (float A, float D, float R)[] Round => Keyed ? [(Middle - .80f, 1.27f, .17f), (Middle - .18f, 1.27f, .17f)] : [(Middle - .86f, .62f, .16f)];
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
