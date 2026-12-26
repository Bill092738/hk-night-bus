using System.Numerics;

namespace NightBus.Core;

/// <summary>
/// The taxis at the stand of the terminus, one of which can be got into: where they stand, their left rear door, and what
/// there is to point at inside. Taxi space: x right, y up from the road, z towards the front, angles clockwise from the front.
/// Measures as in blender/build_taxi_in.py.
/// </summary>
public static class Cab
{
    /// <summary>Metres right of the way of the street and along it, as everything at the terminus.</summary>
    public static readonly Vector2[] Stand = [.. StreetLayout.Waiting.Where(w => w.Module == "taxi").Select(w => new Vector2(w.X, w.S))];
    /// <summary>They face the houses, square to the way of the bus, with the forecourt on their left.</summary>
    public const float Heading = -MathF.PI / 2;
    /// <summary>The door is hung at its front edge.</summary>
    public static readonly Vector3 Hinge = new(-.82f, 0, -.06f);
    /// <summary>How far it swings, and how long that takes.</summary>
    public const float Swing = 1.12f, DoorSeconds = .75f;
    /// <summary>The eyes of a passenger on the left of the back seat, and how far that head can turn.</summary>
    public static readonly Vector3 Eye = new(-.37f, 1.19f, -.93f);
    public const float YawLimit = 2.5f;
    /// <summary>Where one stands beside the open door.</summary>
    public static readonly Vector3 Beside = new(-1.52f, StreetLayout.KerbHeight + Walk.LowerEyes, -.74f);

    public static readonly (Vector3 Lo, Vector3 Hi) Door = (new(-.90f, .28f, -1.02f), new(-.62f, 1.46f, -.04f)), Body = (new(-.85f, .20f, -2.25f), new(.85f, 1.50f, 2.25f)),
        Driver = (new(.12f, .50f, -.20f), new(.62f, 1.42f, .45f));

    /// <summary>From places at the terminus (X, height, S) into the space of a taxi, and back.</summary>
    public static Vector3 Into(int taxi, Vector3 p) => new(p.Z - Stand[taxi].Y, p.Y, Stand[taxi].X - p.X);
    public static Vector3 OutOf(int taxi, Vector3 p) => new(Stand[taxi].X - p.Z, p.Y, Stand[taxi].Y + p.X);
}
