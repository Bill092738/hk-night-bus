using System.Numerics;
using NightBus.Core;

namespace NightBus.Tests;

public class HomeShopTests
{
    private static Yard Terminus => new(new StreetLayout(8), [0, 1, 2, 3, 4]);

    /// <summary>In through the door, past everything there is to see, and out again.</summary>
    [Theory]
    [InlineData(ShopKind.Ramen, new[] { -.62f, 1.4f, -.62f, .3f, -.72f, -.4f, -.90f, -1.2f, -1.10f, -3.4f, -1.10f, -5.1f, -.10f, -5.3f, -1.10f, -5.1f, -1.08f, -1.7f, -.72f, -.4f, -.62f, 1.4f })]
    [InlineData(ShopKind.Izakaya, new[] { 1.05f, 1.4f, 1.05f, -.3f, .5f, -1.1f, .5f, -4.9f, 1.1f, -5.4f, .5f, -4.9f, .5f, -1.1f, 1.05f, -.3f, 1.05f, 1.4f })]
    [InlineData(ShopKind.Bakery, new[] { -.87f, 1.4f, -.87f, -.8f, -.63f, -1.5f, -.63f, -3.5f, 0, -3.5f, -.63f, -3.5f, -.63f, -1.4f, 0, -1.2f, .63f, -1.5f, .63f, -3.0f, .63f, -1.4f, 0, -1.2f, -.87f, -.8f, -.87f, 1.4f })]
    [InlineData(ShopKind.Convenience, new[] { 1.05f, 1.3f, 1.0f, -.8f, .82f, -1.4f, .8f, -3.4f, .3f, -4.28f, -.42f, -4.47f, -1.4f, -4.28f, -1.84f, -3.9f, -1.84f, -1.1f, -.42f, -1.0f, -.42f, -3.5f, -.42f, -1.0f, .82f, -.95f, 1.05f, 1.3f })]
    public void OneCanWalkAllRoundAShop(ShopKind kind, float[] way)
    {
        var yard = Terminus; var s = HomeShop.Of(kind); var at = s.Place(way[0], way[1]);
        Assert.True(yard.Free(at));
        for (int i = 2; i < way.Length; i += 2)
        {
            var to = s.Place(way[i], way[i + 1]);
            for (int k = 0; Vector2.Distance(at, to) > .1f; k++)
            {
                Assert.True(k < 900, $"{kind}: stuck at {at.Y - s.At:F2}, {at.X - StreetLayout.TerminusLeft:F2} on the way to {way[i]}, {way[i + 1]}");
                yard.Update(.02f, at); at = yard.Step(at, Vector2.Normalize(to - at) * .03f);
            }
            Assert.True(yard.Free(at));
            Assert.Equal(way[i + 1] < 0, Yard.Inside(at) == s);
        }
    }

    [Theory]
    [InlineData(ShopKind.Ramen, new[] { .6f, -3, -.52f, -2.52f, 0, -1, -1.25f, -.8f, .8f, 0, -1.0f, -5.6f })]
    [InlineData(ShopKind.Izakaya, new[] { -1, -.05f, -.6f, -2, -1.2f, -3, 1.2f, -2.2f, 1.2f, -4, -.1f, -1.05f, -1, -5.5f })]
    [InlineData(ShopKind.Bakery, new[] { .5f, -.3f, -1.2f, -2.5f, 1.2f, -2.5f, 0, -2.4f, .3f, -4.4f, -1, -4.4f, .3f, -5, 1.2f, -.9f })]
    [InlineData(ShopKind.Convenience, new[] { -1.5f, -.05f, -1.5f, -.4f, -2.6f, -2.7f, -1.1f, -2.7f, .3f, -2.7f, 2, -2.7f, 2.5f, -3, 0, -5, 2.4f, -.7f, 2.5f, -.05f })]
    public void WhatStandsThereIsInTheWay(ShopKind kind, float[] things)
    {
        var yard = Terminus; var s = HomeShop.Of(kind);
        for (int i = 0; i < things.Length; i += 2) Assert.False(yard.Free(s.Place(things[i], things[i + 1])), $"{kind}: nothing at {things[i]}, {things[i + 1]}");
    }

    /// <summary>Whoever leans on everything in turn never comes out behind a counter or through a wall.</summary>
    [Fact]
    public void NobodyGetsThroughAWall() => Parallel.ForEach(HomeShop.All, s =>
    {
        // Where only the staff may be.
        (float X0, float X1, float Z0, float Z1) staff = s.Kind switch { ShopKind.Ramen => (-.1f, 1.4f, -5.0f, -.75f), ShopKind.Izakaya => (-1.4f, -.5f, -4.9f, -.7f), ShopKind.Bakery => (-1.4f, 1.4f, -5.9f, -4.2f), _ => (1.75f, 2.9f, -4.6f, -1.45f) };
        for (int k = 0; k < 40; k++)
        {
            var yard = Terminus; var r = new Rand((ulong)k); float a = 0;
            var at = s.Kind switch { ShopKind.Ramen => s.Place(-1.0f, -1.6f), ShopKind.Izakaya => s.Place(.5f, -1.2f), ShopKind.Bakery => s.Place(-.63f, -1.6f), _ => s.Place(.8f, -1.5f) };
            for (int i = 0; i < 3000; i++)
            {
                if (i % 60 == 0) a = r.Range(0, 6.28f);
                yard.Update(.02f, at); at = yard.Step(at, new Vector2(MathF.Cos(a), MathF.Sin(a)) * .03f);
                float x = at.Y - s.At, z = at.X - StreetLayout.TerminusLeft;
                if (Math.Abs(x) < s.Half && z < -.1f) Assert.True(z > -s.Deep && !(x > staff.X0 && x < staff.X1 && z > staff.Z0 && z < staff.Z1), $"{s.Kind}: at {x}, {z}");
            }
        }
    });

    [Fact]
    public void TheDoorOpensForWhoeverComesAndShutsAfterThem()
    {
        var yard = Terminus; var s = HomeShop.Of(ShopKind.Convenience); var door = yard.Door!;
        var there = s.Place(AutoDoor.Middle, AutoDoor.Plane);
        Assert.False(yard.Free(there));
        void Stand(Vector2 at, float seconds) { for (float t = 0; t < seconds; t += .02f) yard.Update(.02f, at); }
        Stand(s.Place(-2, 1), 2); Assert.Equal(0, door.Open);           // walking past the window
        Stand(s.Place(1, 1.3f), .4f); Assert.InRange(door.Open, .1f, .9f);
        Stand(s.Place(1, 1.3f), 1); Assert.Equal(1, door.Open); Assert.True(yard.Free(there));
        Stand(there, 20); Assert.Equal(1, door.Open);                   // it does not shut on anybody
        Stand(s.Place(.8f, -3), 1); Assert.Equal(1, door.Open);
        Stand(s.Place(.8f, -3), 3); Assert.Equal(0, door.Open); Assert.False(yard.Free(there));
        Stand(s.Place(.8f, -1.4f), 1); Assert.Equal(1, door.Open);      // and lets one out
    }

    [Fact]
    public void ItsLeavesFillTheOpeningAndEveryOtherStoreHasThemShut()
    {
        for (ulong seed = 1; seed < 30; seed++)
        {
            var l = new StreetLayout(seed);
            Assert.Equal(2, l.Doors.Count);
            Assert.Equal(2 * l.Shops.Count(s => s.Kind == ShopKind.Convenience), l.Modules.Count(m => m.Module == "shop_conv_door"));
            Assert.Equal(2 * AutoDoor.Slide, Vector3.Distance(l.Doors[0].Slide, l.Doors[1].Slide), 3);
            Assert.True(Vector3.Dot(l.Doors[1].Leaf.Pos - l.Doors[0].Leaf.Pos, l.Doors[1].Slide) > 0);
        }
    }

    [Fact]
    public void ThereAreBakersButTheCooksDoNotDieOut()
    {
        var all = Enumerable.Range(1, 60).Select(i => new StreetLayout((ulong)i).Shops).ToList();
        Assert.InRange(all.Count(s => s.Any(x => x.Kind == ShopKind.Bakery)), 30, 60);
        Assert.All(all, s => { foreach (var k in (ShopKind[])[ShopKind.Convenience, ShopKind.Ramen, ShopKind.Izakaya]) Assert.Contains(s, x => x.Kind == k); });
    }

    [Fact]
    public void FourStairsLeadUpHalfAStoreyTurnAndGoOnToTheFirstFloor()
    {
        var yard = Terminus;
        Assert.Equal(4, yard.Stairs.Count);
        foreach (var s in yard.Stairs)
        {
            var p = s.Place(0, -.9f); float before = yard.Ground(p);
            Assert.True(yard.Free(p), $"the door at {s.At} is blocked");
            void To(float aside, float depth, float level)
            {
                var to = s.Place(aside, depth);
                for (int k = 0; Vector2.Distance(p, to) > .06f; k++)
                {
                    Assert.True(k < 600, $"{s.At}: stuck at {Vector2.Dot(p - s.At, s.Side)}, {Vector2.Dot(p - s.At, s.Into)}");
                    p = yard.Step(p, Vector2.Normalize(to - p) * .03f); float now = yard.Ground(p);
                    Assert.True(Math.Abs(now - before) < .05f, $"{s.At}: a jump from {before} to {now}");
                    before = now;
                }
                Assert.InRange(before, level - .06f, level + .06f);       // within a few centimetres of the place, which may be on the slope
            }
            To(0, 1.5f, Stairway.Floor); To(0, 5.15f, Stairway.Middle); To(-.91f, 5.15f, Stairway.Middle); To(-.91f, 1.8f, Stairway.Top);
            // The doors up there are shut, and there is no short cut over the parapet.
            foreach (var way in (Vector2[])[-s.Into, s.Side, -s.Side]) { var q = p; for (int k = 0; k < 90; k++) q = yard.Step(q, way * .03f); Assert.Equal(Stairway.Top, yard.Ground(q), 1); }
            To(-.91f, 3.5f, Stairway.Middle + Stairway.Rise * (4.6f - 3.5f) / Stairway.Going);
            { var q = p; for (int k = 0; k < 90; k++) q = yard.Step(q, s.Side * .03f); Assert.True(Vector2.Dot(q - s.At, s.Side) < Stairway.Spine); }
            To(-.91f, 5.15f, Stairway.Middle); To(0, 5.15f, Stairway.Middle); To(0, 1.5f, Stairway.Floor); To(0, -.9f, StreetLayout.KerbHeight);
            Assert.Null(yard.Climb(p));
        }
        Assert.Equal(StreetLayout.GroundHeight, Stairway.Top, .2f);
    }

    [Fact]
    public void SomeStairwaysOfTheStreetAreOpenAndNoneRunsThroughAShop()
    {
        int open = 0, shut = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var l = new StreetLayout(seed); var o = l.Path.At(0);
            foreach (var m in l.Modules.Where(m => m.Module is "tl_ground_stair" or Stairway.Module))
            {
                if (Vector3.Dot(m.Pos - o.Pos, o.Forward) < Route.SeafrontTo) continue;
                if (m.Module == "tl_ground_stair") { shut++; continue; }
                open++;
                Assert.Equal(Vector3.One, m.Scale);
            }
        }
        Assert.InRange(open / (float)(open + shut), .12f, .50f);       // most stay a picture
        // At home their rooms and those of the shops are apart, and apart from each other.
        var yard = Terminus; var rooms = yard.Stairs.Select(s => (P: s.Place(Stairway.Left, 0), Q: s.Place(Stairway.Half, Stairway.Deep))).Select(r => (A: Vector2.Min(r.P, r.Q), B: Vector2.Max(r.P, r.Q)))
            .Concat(HomeShop.All.Select(s => (A: s.Place(-s.Half, -s.Deep), B: s.Place(s.Half, 0)))).ToArray();
        for (int i = 0; i < rooms.Length; i++) for (int j = 0; j < i; j++) Assert.False(rooms[i].A.X < rooms[j].B.X - .01f && rooms[i].B.X > rooms[j].A.X + .01f && rooms[i].A.Y < rooms[j].B.Y - .01f && rooms[i].B.Y > rooms[j].A.Y + .01f, $"{rooms[i]} and {rooms[j]}");
    }
}
