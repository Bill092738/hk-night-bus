using System.Numerics;
using System.Text.Json;
using NightBus.Core;
using SharpGLTF.Schema2;

namespace NightBus.Game;

/// <summary>
/// Poses the cast. Everybody is one mesh in its rest pose; a pose holds each bone's absolute rotation, so it fits all of
/// them. Still figures become ordinary modules at load; people on a crossing are posed every frame.
/// blender/people.py does the same sums for the shops.
/// </summary>
public sealed class People
{
    private sealed record Skinned(string Material, Vector3[] Pos, Vector3[] Normal, Vector2[] Uv, (int A, int B, int C, int D)[] Joint, Vector4[] Weight, int[] Index);
    private sealed record Rig(string[] Bones, int[] Parent, Vector3[] Rest, Quaternion[] Inverse);
    private sealed record Motion(float Stride, Quaternion?[][] Frames);
    private readonly Dictionary<string, (List<Skinned> Parts, Rig Rig)> _who = [];
    private readonly Dictionary<string, Dictionary<string, Motion>> _poses = [];
    private readonly List<Part> _umbrella;

    // Mostly black, as on any rainy night, with a few that catch the neon.
    private static readonly Vector3[] Cloth = [new(.05f, .05f, .07f), new(.30f, .05f, .07f), new(.06f, .08f, .16f), new(.05f, .16f, .13f), new(.07f, .07f, .08f), new(.40f, .36f, .28f)];

    public People(string folder, List<Part> umbrella)
    {
        _umbrella = umbrella;
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "people.json")));
        static Quaternion Q(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle(), e[3].GetSingle());
        foreach (var r in doc.RootElement.GetProperty("rigs").EnumerateObject())
        {
            var bones = r.Value.EnumerateObject().ToArray();
            string[] names = [.. bones.Select(b => b.Name)];
            var rig = new Rig(names, [.. bones.Select(b => Array.IndexOf(names, b.Value[0].GetString()))],
                [.. bones.Select(b => new Vector3(b.Value[1][0].GetSingle(), b.Value[1][1].GetSingle(), b.Value[1][2].GetSingle()))], [.. bones.Select(b => Quaternion.Inverse(Q(b.Value[2])))]);
            var parts = new List<Skinned>();
            foreach (var prim in ModelRoot.Load(Path.Combine(folder, $"who_{r.Name}.glb")).LogicalMeshes[0].Primitives)
                parts.Add(new(prim.Material.Name, [.. prim.GetVertexAccessor("POSITION").AsVector3Array()], [.. prim.GetVertexAccessor("NORMAL").AsVector3Array()],
                    [.. prim.GetVertexAccessor("TEXCOORD_0").AsVector2Array()], [.. prim.GetVertexAccessor("JOINTS_0").AsVector4Array().Select(j => ((int)j.X, (int)j.Y, (int)j.Z, (int)j.W))],
                    [.. prim.GetVertexAccessor("WEIGHTS_0").AsVector4Array()], [.. prim.GetTriangleIndices().SelectMany(t => new[] { t.A, t.B, t.C })]));
            _who[r.Name] = (parts, rig);
            _poses[r.Name] = [];
        }
        foreach (var pose in doc.RootElement.GetProperty("poses").EnumerateObject())
        {
            var frames = pose.Value.GetProperty("frames").EnumerateArray().Select(f => f.GetProperty("bones").EnumerateObject().ToDictionary(b => b.Name, b => Q(b.Value))).ToArray();
            foreach (var (who, (_, rig)) in _who)
                _poses[who][pose.Name] = new(pose.Value.GetProperty("stride").GetSingle(), [.. frames.Select(f => rig.Bones.Select(b => f.TryGetValue(b, out var q) ? q : (Quaternion?)null).ToArray())]);
        }
    }

    public float Stride(string who, string pose) => _poses[who][$"{pose}_{Cast.Sex(who)}"].Stride;

    /// <summary>Still figures for the street, under the names Street.cs looks up: ped_3, ped_umbrella_3.</summary>
    public void AddTo(Dictionary<string, List<Part>> modules)
    {
        for (int i = 0; i < Cast.Street.Length; i++)
        {
            modules[$"ped_{i}"] = Figure(Cast.Street[i], i % 3 == 1 ? "wait" : "stand");
            modules[$"ped_umbrella_{i}"] = Figure(Cast.Street[i], "umbrella", i);
        }
    }

    /// <summary>One person as plain triangles, facing +Z, standing at (or sitting on) height 0. umbrella: which one to hold, or -1.</summary>
    public List<Part> Figure(string who, string pose, int umbrella = -1) =>
        [.. Shape(who, pose, 0, umbrella).Select(x => x.Part with { Pos = [.. x.Index.Select(i => x.Part.Pos[i])], Normal = [.. x.Index.Select(i => x.Part.Normal[i])], Uv = [.. x.Index.Select(i => x.Part.Uv[i])] })];

    /// <summary>The same with shared vertices. For a walk, stride (0 to 1) picks the moment; <see cref="Stride"/> is its length.</summary>
    public List<(Part Part, int[] Index)> Shape(string who, string pose, float stride, int umbrella = -1)
    {
        var (parts, rig) = _who[who];
        var motion = _poses[who][$"{pose}_{Cast.Sex(who)}"];
        float at = (stride - MathF.Floor(stride)) * motion.Frames.Length;
        int f0 = (int)at % motion.Frames.Length, f1 = (f0 + 1) % motion.Frames.Length;
        int n = rig.Bones.Length;
        var turn = new Quaternion[n];
        var pos = new Vector3[n];
        var m = new Matrix4x4[n];
        for (int i = 0; i < n; i++)
        {
            int p = rig.Parent[i];
            turn[i] = motion.Frames[f0][i] is { } a ? Quaternion.Slerp(a, motion.Frames[f1][i]!.Value, at - (int)at) * rig.Inverse[i] : turn[p];
            pos[i] = p < 0 ? default : pos[p] + Vector3.Transform(rig.Rest[i] - rig.Rest[p], turn[p]);
            m[i] = Matrix4x4.CreateTranslation(-rig.Rest[i]) * Matrix4x4.CreateFromQuaternion(turn[i]) * Matrix4x4.CreateTranslation(pos[i]);
        }
        bool seated = pose is "sit" or "table";
        int[] under = [Array.IndexOf(rig.Bones, "Pelvis"), Array.IndexOf(rig.Bones, "L Thigh"), Array.IndexOf(rig.Bones, "R Thigh")];
        var low = new List<float>();
        var made = new List<(Skinned S, Vector3[] P, Vector3[] N)>();
        foreach (var s in parts)
        {
            Vector3[] v = new Vector3[s.Pos.Length], w = new Vector3[s.Pos.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var (a, b, c, d) = s.Joint[i];
                var k = s.Weight[i];
                var blend = m[a] * k.X;
                if (k.Y > 0) blend += m[b] * k.Y;
                if (k.Z > 0) blend += m[c] * k.Z;
                if (k.W > 0) blend += m[d] * k.W;
                v[i] = Vector3.Transform(s.Pos[i], blend);
                w[i] = Vector3.Normalize(Vector3.TransformNormal(s.Normal[i], blend));
                if (!seated || under.Contains(a)) low.Add(v[i].Y);
            }
            made.Add((s, v, w));
        }
        // Standing people rest on their lowest point, seated ones on the underside of hips and thighs.
        if (seated) low.Sort();
        var drop = new Vector3(0, seated ? low[low.Count / 50] : low.Min(), 0);
        var result = made.Select(x => (new Part(x.S.Material, Vector3.One, [.. x.P.Select(q => q - drop)], x.N, x.S.Uv), x.S.Index)).ToList();
        if (umbrella >= 0)
        {
            var hand = pos[Array.IndexOf(rig.Bones, "L Finger1")] - drop;
            var head = pos[Array.IndexOf(rig.Bones, "Head")] - drop;
            // Lean the shaft so the canopy covers the head.
            var up = Vector3.Normalize(new Vector3((head.X - hand.X) * .7f, .95f, (head.Z - hand.Z) * .7f));
            var side = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ));
            var ahead = Vector3.Cross(side, up);
            Vector3 Turn(Vector3 q) => side * q.X + up * q.Y + ahead * q.Z;
            result.AddRange(_umbrella.Select(u => (u with { Color = u.Material == "umbrella" ? Cloth[umbrella % Cloth.Length] : u.Color, Pos = [.. u.Pos.Select(q => hand + Turn(q))], Normal = [.. u.Normal.Select(Turn)] }, Enumerable.Range(0, u.Pos.Length).ToArray())));
        }
        return result;
    }
}
