using System.Numerics;

namespace NightBus.Core;

/// <summary>A shop at the terminus that can be walked into. At is its middle along the pavement; the room is Half wide either way and Deep.</summary>
public sealed record HomeShop(ShopKind Kind, float At, float Half, float Deep)
{
    public static readonly HomeShop[] All = [new(ShopKind.Izakaya, 58.5f, 1.5f, 6), new(ShopKind.Convenience, 69, 3, 5.4f), new(ShopKind.Bakery, 73.5f, 1.5f, 6), new(ShopKind.Ramen, 91.5f, 1.5f, 6)];
    public static HomeShop Of(ShopKind kind) => Array.Find(All, s => s.Kind == kind)!;

    /// <summary>From the shop's own measures, as in build_shops.py: x along its front, z into it and below 0.</summary>
    public Vector2 Place(float x, float z) => new(StreetLayout.TerminusLeft + z, At + x);
    public bool Holds(Vector2 p) => p.X < StreetLayout.TerminusLeft + .1f && p.X > StreetLayout.TerminusLeft - Deep && Math.Abs(p.Y - At) < Half;

    /// <summary>What stands in it: boxes as x0, x1, z0, z1, and round things as x, z, radius. Both follow build_shops.py.</summary>
    public ((float X0, float X1, float Z0, float Z1)[] Boxes, (float X, float Z, float R)[] Round) Things => Kind switch
    {
        ShopKind.Ramen =>
        ([
            (-1.6f, -1.38f, -.12f, .05f), (.12f, 1.6f, -.12f, .05f),        // the frame of the door, and the window beside it
            (-1.44f, -1.08f, -1.05f, -.50f),                                // tickets
            (-.24f, 1.46f, -5.04f, -.72f),                                  // the counter, and the kitchen behind it
            (.55f, 1.42f, -5.94f, -5.35f), (-1.36f, -.42f, -5.80f, -5.44f), // fridge, crates
        ], [.. Enumerable.Range(0, 6).Select(i => (-.52f, -1.12f - i * .70f, i is 2 or 3 or 5 ? .22f : .16f))]),        // stools, three of them taken
        ShopKind.Izakaya =>
        ([
            (-1.6f, -.02f, -.12f, .05f), (1.38f, 1.6f, -.12f, .05f), (.28f, .77f, .28f, .33f),       // window, frame, the board outside
            (-1.6f, -.36f, -4.96f, -.66f), (-1.6f, -.62f, -6, -4.9f),       // counter and kitchen, fridge
            (.92f, 1.6f, -2.91f, -1.49f), (.92f, 1.6f, -4.61f, -3.19f),     // two tables with crates to sit on
        ], [(-1.08f, .22f, .24f), (-.53f, .22f, .24f), .. Enumerable.Range(0, 5).Select(i => (-.10f, -1.05f - i * .72f, i is 0 or 1 or 3 ? .22f : .16f))]),
        ShopKind.Bakery =>
        ([
            (-1.6f, -1.36f, -1.02f, .05f), (-.40f, 1.6f, -.62f, .05f),      // the open door, the window with its cakes
            (-1.6f, -1.0f, -3.95f, -1.20f), (1.0f, 1.6f, -3.75f, -1.25f), (1.06f, 1.6f, -1.12f, -.74f),        // shelves, trays
            (-.27f, .27f, -3.05f, -1.75f), (-1.6f, 1.6f, -6, -4.13f),       // the table, and everything from the counter on
        ], [(.52f, -3.62f, .22f)]),
        _ =>
        ([
            (-3.1f, .35f, -.12f, .05f), (1.75f, 3.1f, -.12f, .05f), (-2.78f, -.33f, -.50f, -.10f),   // the front, magazines
            (-3.1f, 3.1f, -5.5f, -4.64f), (-3.1f, -2.25f, -4.32f, -1.18f),  // drinks at the back, meals on the left
            (-1.42f, -.82f, -3.92f, -1.28f), (-.02f, .58f, -3.92f, -1.28f), // two islands
            (1.64f, 3.1f, -4.64f, -1.38f), (1.98f, 3.1f, -1.02f, -.33f),    // the counter, ice cream
            (1.05f, 1.35f, -1.70f, -1.40f), (.93f, 1.34f, -4.37f, -4.0f), (-2.87f, -2.03f, -1.0f, -.60f),      // wet floor, a delivery, bins
        ], [(.12f, -.45f, .15f), (-.42f, -4.05f, .22f)]),                   // umbrellas, a customer
    };
}

/// <summary>The sliding door of the convenience store. It opens for whoever comes near, from either side, and shuts a while after they have gone.</summary>
public sealed class AutoDoor
{
    /// <summary>In the shop's own measures: the middle of the opening, half its width, and where the leaves run.</summary>
    public const float Middle = 1.05f, Half = .70f, Plane = -.15f, Slide = .68f;
    private const float Near = 1.75f, Aside = 1.35f, OpenSeconds = .95f, ShutSeconds = 1.5f, Wait = 1.6f;
    private float _t, _left;

    /// <summary>0 shut, 1 open; eased, as a motor does it.</summary>
    public float Open => _t * _t * (3 - 2 * _t);
    public bool Opening { get; private set; }

    /// <param name="who">In the shop's measures, x along its front and z out of it.</param>
    public void Update(float dt, Vector2 who)
    {
        bool near = Math.Abs(who.X - Middle) < Aside && Math.Abs(who.Y - Plane) < Near;
        if (near) (Opening, _left) = (true, Wait);
        else if ((_left -= dt) <= 0) Opening = false;
        _t = Math.Clamp(_t + (Opening ? dt / OpenSeconds : -dt / ShutSeconds), 0, 1);
    }
}
