using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using XMatrix = Microsoft.Xna.Framework.Matrix;

namespace NightBus.Game;

/// <summary>A furnished room with materials, path traced light and reflections of its own: see Room.fx and blender/room_bake.py. Read only when somebody
/// goes in, on other threads and in small pieces, so that nothing stops meanwhile.</summary>
public sealed class Room : IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Corner : IVertexType
    {
        public Vector3 Pos, Normal; public Vector2 Uv, Map; public HalfVector4 Light0, Light1, Light2;
        private static readonly VertexDeclaration Declaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0), new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0), new VertexElement(32, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1), new VertexElement(40, VertexElementFormat.HalfVector4, VertexElementUsage.TextureCoordinate, 2), new VertexElement(48, VertexElementFormat.HalfVector4, VertexElementUsage.TextureCoordinate, 3), new VertexElement(56, VertexElementFormat.HalfVector4, VertexElementUsage.TextureCoordinate, 4));
        readonly VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    /// <summary>One material and everything made of it in one part. Part "" stands still. Lamp: the switch it shines by, or -1. Clear: 1 glass, 2 water.</summary>
    public sealed record Piece(string Part, VertexBuffer Corners, IndexBuffer Order, string? Picture, Vector3 Tint, float Rough, float Metal, float Relief, float Glow, int Lamp, int Clear);

    public List<Piece> Pieces { get; } = [];
    public Dictionary<string, Texture2D> Pictures { get; } = [];
    public XMatrix World { get; }
    /// <summary>From the street into the room.</summary>
    public XMatrix Into { get; }
    public Vector3 Middle { get; }
    public int Triangles { get; private set; }
    public const string Prefix = "room_";

    public Room(GraphicsDevice gd, Assets assets, Placement at, string module, string[] sheets, Loader loader)
    {
        Vector3 x = Vector3.Cross(Vector3.UnitY, at.Facing), z = at.Facing, p = at.Pos;
        World = new(x.X, x.Y, x.Z, 0, 0, 1, 0, 0, z.X, z.Y, z.Z, 0, p.X, p.Y, p.Z, 1); Into = XMatrix.Invert(World); Middle = p + z * -2.3f + Vector3.UnitY * 1.4f;
        byte[] file = File.ReadAllBytes(assets.Path($"modules/{module}.glb"));
        int head = BitConverter.ToInt32(file, 12), body = 20 + head + 8;
        using var doc = JsonDocument.Parse(file.AsMemory(20, head)); var root = doc.RootElement; var access = root.GetProperty("accessors"); var views = root.GetProperty("bufferViews"); var wanted = new HashSet<string>(sheets);
        ReadOnlySpan<T> Read<T>(int i) where T : struct { var a = access[i]; var v = views[a.GetProperty("bufferView").GetInt32()]; return MemoryMarshal.Cast<byte, T>(file.AsSpan(body + v.GetProperty("byteOffset").GetInt32(), v.GetProperty("byteLength").GetInt32())); }
        static HalfVector4 Four(ReadOnlySpan<ushort> c, int i) => c.IsEmpty ? default : new(c[i * 4] / 65535f, c[i * 4 + 1] / 65535f, c[i * 4 + 2] / 65535f, c[i * 4 + 3] / 65535f);
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        foreach (var prim in root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray())
        {
            var at_ = prim.GetProperty("attributes"); int A(string n) => at_.TryGetProperty(n, out var e) ? e.GetInt32() : -1;
            var pos = Read<Vector3>(A("POSITION")); var normal = Read<Vector3>(A("NORMAL")); var uv = Read<Vector2>(A("TEXCOORD_0")); var map = Read<Vector2>(A("TEXCOORD_1")); var c0 = A("COLOR_0") is >= 0 and var a0 ? Read<ushort>(a0) : default; var c1 = c0.IsEmpty ? default : Read<ushort>(A("COLOR_1")); var c2 = c0.IsEmpty ? default : Read<ushort>(A("COLOR_2")); int[] order = Read<int>(prim.GetProperty("indices").GetInt32()).ToArray();
            string part = node.GetProperty("name").GetString() is { } called and not "room" ? called : "";
            var v = new Corner[pos.Length];
            for (int i = 0; i < v.Length; i++) v[i] = new() { Pos = pos[i], Normal = normal[i], Uv = uv[i], Map = map[i], Light0 = Four(c0, i), Light1 = Four(c1, i), Light2 = Four(c2, i) };
            var m = root.GetProperty("materials")[prim.GetProperty("material").GetInt32()].GetProperty("extras"); string? picture = m.GetProperty("picture").GetString(); var tint = m.GetProperty("tint"); float F(string n) => m.GetProperty(n).GetSingle();
            if (picture != null) { wanted.Add(picture); wanted.Add(picture + "_n"); }
            var made = (Tint: new Vector3(tint[0].GetSingle(), tint[1].GetSingle(), tint[2].GetSingle()), Rough: F("rough"), Metal: F("metal"), Relief: F("relief"), Glow: F("glow"), Lamp: m.GetProperty("lamp").GetInt32(), Clear: m.GetProperty("clear").GetInt32()); Triangles += order.Length / 3;
            loader.Gpu(() =>
            {
                var vb = new VertexBuffer(gd, typeof(Corner), v.Length, BufferUsage.WriteOnly); vb.SetData(v); var ib = new IndexBuffer(gd, IndexElementSize.ThirtyTwoBits, order.Length, BufferUsage.WriteOnly); ib.SetData(order);
                Pieces.Add(new(part, vb, ib, picture, made.Tint, made.Rough, made.Metal, made.Relief, made.Glow, made.Lamp, made.Clear));
            });
        }
        Parallel.ForEach(wanted, new ParallelOptions { MaxDegreeOfParallelism = 6 }, n =>
        {
            string f = assets.Path($"textures/{Prefix}{n}.png"); if (!File.Exists(f)) f = Path.ChangeExtension(f, ".jpg");
            var mips = Assets.Decode(f, !(n.StartsWith("light") || n.StartsWith("seen") || n == "landing")); Texture2D? t = null;
            loader.Gpu(() => t = new(gd, mips[0].W, mips[0].H, mips.Count > 1, SurfaceFormat.Color));
            for (int k = 0; k < mips.Count; k++)
            {
                // A large picture goes over in strips, or one frame would have to wait for all of it.
                var (w, h, px) = mips[k]; int level = k, strip = Math.Max(1, (1 << 20) / w);
                for (int y = 0; y < h; y += strip) { int y0 = y, rows = Math.Min(strip, h - y); loader.Gpu(() => t!.SetData(level, new(0, y0, w, rows), px, y0 * w, rows * w)); }
            }
            loader.Gpu(() => { lock (Pictures) Pictures[n] = t!; });
        });
    }

    /// <summary>A thing from the bag, as something that can lie about: its corners know no light, that comes from its place.</summary>
    public static List<Piece> Thing(GraphicsDevice gd, IEnumerable<Part> parts, Func<string, (float Rough, float Metal, bool Sheet)> finish) => [.. parts.Select(p =>
    {
        var v = p.Pos.Select((q, i) => new Corner { Pos = q, Normal = p.Normal[i], Uv = p.Uv[i], Map = new(-1) }).ToArray(); var vb = new VertexBuffer(gd, typeof(Corner), v.Length, BufferUsage.WriteOnly); vb.SetData(v);
        var ib = new IndexBuffer(gd, IndexElementSize.ThirtyTwoBits, v.Length, BufferUsage.WriteOnly); ib.SetData(Enumerable.Range(0, v.Length).ToArray()); var (rough, metal, sheet) = finish(p.Material);
        return new Piece(p.Material, vb, ib, sheet ? "" : null, sheet ? Vector3.One : p.Color, rough, metal, 0, 0, -1, 0);
    })];

    public void Dispose() { foreach (var p in Pieces) { p.Corners.Dispose(); p.Order.Dispose(); } foreach (var t in Pictures.Values) t.Dispose(); }
}
