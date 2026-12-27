using System.Numerics;
using System.Text.Json;
using Microsoft.Xna.Framework.Graphics;
using SharpGLTF.Schema2;
using Color = Microsoft.Xna.Framework.Color;
using Texture2D = Microsoft.Xna.Framework.Graphics.Texture2D;

namespace NightBus.Game;

/// <summary>One material's triangles from a GLB, as a flat triangle list. Light: baked per vertex. Map: place in the cabin's lightmaps.</summary>
public sealed record Part(string Material, Vector3 Color, Vector3[] Pos, Vector3[] Normal, Vector2[] Uv, Vector3[]? Light = null, Vector2[]? Map = null);

/// <summary>Light a module throws into the street, in its own space. A zero normal shines all round.</summary>
public readonly record struct ModuleLight(Vector3 Pos, Vector3 Normal, Vector3 Color, float Size);

public sealed record SignInfo(string Text, bool Neon, float[] Light);

public sealed class Assets
{
    public string Root { get; } = FindRoot();
    /// <summary>Stories live beside the assets, one folder each.</summary>
    public static string Stories => System.IO.Path.Combine(FindRoot(), "..", "stories");
    public Dictionary<string, List<Part>> Modules { get; } = [];
    public Dictionary<string, ModuleLight[]> Lights { get; } = [];
    public Dictionary<string, Texture2D> Textures { get; } = [];
    public People People { get; }
    public Dictionary<string, SignInfo[]> Signs { get; }

    private readonly GraphicsDevice _gd;

    /// <summary>Runs on any thread; the textures are there once the loader's jobs are done.</summary>
    public Assets(GraphicsDevice gd, Loader loader)
    {
        _gd = gd;
        foreach (string f in Directory.GetFiles(Path("modules"), "*.glb"))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(f);
            if (name is NightBus.Core.Flat.BathLeaf || name == NightBus.Core.Flat.Lane.Module) continue;         // read when its door is unlocked
            Modules[name] = LoadGlb(f);
            using var meta = JsonDocument.Parse(File.ReadAllText(System.IO.Path.ChangeExtension(f, ".json")));
            if (meta.RootElement.TryGetProperty("lights", out var lights))
                Lights[name] = [.. lights.EnumerateArray().Select(l => l.EnumerateArray().Select(v => v.GetSingle()).ToArray())
                    .Select(v => new ModuleLight(new(v[0], v[1], v[2]), new(v[3], v[4], v[5]), new(v[6], v[7], v[8]), v[9]))];
        }
        People = new(Path("people"), Modules["umbrella"]);
        People.AddTo(Modules);
        var files = Directory.GetFiles(Path("textures")).Where(f => (f.EndsWith(".jpg") || f.EndsWith(".png")) && !System.IO.Path.GetFileName(f).StartsWith(Room.Prefix)).ToArray();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 6 }, f =>
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(f);
            var mips = Decode(f, !name.StartsWith("cabin_"));
            loader.Gpu(() => Textures[name] = Upload(mips));
        });
        Signs = JsonSerializer.Deserialize<Dictionary<string, SignInfo[]>>(File.ReadAllText(Path("textures/signs.json")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    /// <summary>A model that is not read with the others. Any thread.</summary>
    public List<Part> Read(string module) => LoadGlb(Path($"modules/{module}.glb"));

    public string Path(string relative) => System.IO.Path.Combine(Root, relative);

    public Effect Effect(string name) => new(_gd, File.ReadAllBytes(Path($"shaders/bin/{name}.mgfx")));

    public static string FindRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            foreach (string assets in (string[])[System.IO.Path.Combine(d.FullName, "assets"), System.IO.Path.Combine(d.FullName, "Resources", "assets")])      // the second in a Mac app
                if (Directory.Exists(System.IO.Path.Combine(assets, "modules"))) return assets;
        throw new DirectoryNotFoundException("assets folder not found next to the game or above it");
    }

    private static List<Part> LoadGlb(string file)
    {
        var parts = new List<Part>();
        foreach (var node in ModelRoot.Load(file).LogicalNodes.Where(n => n.Mesh != null))
            foreach (var prim in node.Mesh.Primitives)
            {
                var p = prim.GetVertexAccessor("POSITION").AsVector3Array();
                var n = prim.GetVertexAccessor("NORMAL").AsVector3Array();
                var t = prim.GetVertexAccessor("TEXCOORD_0").AsVector2Array();
                // Interiors carry baked light as two extra UV layers: red and green, then blue.
                var rg = prim.GetVertexAccessor("TEXCOORD_1")?.AsVector2Array();
                var bb = prim.GetVertexAccessor("TEXCOORD_2")?.AsVector2Array();
                var idx = prim.GetTriangleIndices().SelectMany(x => new[] { x.A, x.B, x.C }).ToArray();
                var m = node.WorldMatrix;
                var c = prim.Material.FindChannel("BaseColor")!.Value.Color;
                parts.Add(new(prim.Material.Name, new(c.X, c.Y, c.Z), [.. idx.Select(i => Vector3.Transform(p[i], m))],
                    [.. idx.Select(i => Vector3.TransformNormal(n[i], m))], [.. idx.Select(i => t[i])],
                    rg == null || bb == null ? null : [.. idx.Select(i => new Vector3(rg[i].X, rg[i].Y, bb[i].X))],
                    rg == null || bb != null ? null : [.. idx.Select(i => rg[i])]));
            }
        return parts;
    }

    public static List<(int W, int H, Color[] Px)> Decode(string file, bool shrink)
    {
        using var s = File.OpenRead(file);
        var img = StbImageSharp.ImageResult.FromStream(s, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        var px = new Color[img.Width * img.Height];
        System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Color>(img.Data).CopyTo(px);
        var mips = new List<(int, int, Color[])> { (img.Width, img.Height, px) };
        for (int w = img.Width, h = img.Height; shrink && (w > 1 || h > 1);)      // charts of a lightmap must not run together
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            var src = mips[^1].Item3;
            var dst = new Color[nw * nh];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    int x1 = Math.Min(x * 2 + 1, w - 1), y1 = Math.Min(y * 2 + 1, h - 1);
                    Color a = src[y * 2 * w + x * 2], b = src[y * 2 * w + x1], c = src[y1 * w + x * 2], d = src[y1 * w + x1];
                    dst[y * nw + x] = new Color((a.R + b.R + c.R + d.R) / 4, (a.G + b.G + c.G + d.G) / 4, (a.B + b.B + c.B + d.B) / 4, (a.A + b.A + c.A + d.A) / 4);
                }
            mips.Add((nw, nh, dst));
            (w, h) = (nw, nh);
        }
        return mips;
    }

    private Texture2D Upload(List<(int W, int H, Color[] Px)> mips)
    {
        var t = new Texture2D(_gd, mips[0].W, mips[0].H, mips.Count > 1, SurfaceFormat.Color);
        for (int i = 0; i < mips.Count; i++) t.SetData(i, null, mips[i].Px, 0, mips[i].Px.Length);
        return t;
    }
}
