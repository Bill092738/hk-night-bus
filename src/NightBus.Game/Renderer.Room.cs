using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XV2 = Microsoft.Xna.Framework.Vector2;
using XV3 = Microsoft.Xna.Framework.Vector3;
using XV4 = Microsoft.Xna.Framework.Vector4;

namespace NightBus.Game;

/// <summary>What the furnished room needs from outside for one picture.</summary>
/// <param name="Lit">Each lamp, 0 to 1, in the order of RoomLamp.</param>
/// <param name="Poses">Where pieces are that have moved; one that is there several times is drawn as often.</param>
/// <param name="Things">What lies about: model, page, place and the light there.</param>
/// <param name="Flow">How much of a stream runs, by its piece; a stream that does not is not drawn.</param>
public sealed record RoomState(IReadOnlyList<float> Lit, ILookup<string, Matrix4x4> Poses, (string Model, int Page, Matrix4x4 Pose, Vector3 Light)[] Things, IReadOnlyDictionary<string, float> Flow);

/// <summary>The furnished room: see Room.cs and Room.fx.</summary>
public sealed partial class Renderer
{
    private Effect? _roomFx;
    private Texture2D? _plain, _flat;
    private RenderTarget2D? _seen;
    private (Room? Room, Room? Door, float[] Lit) _seenFor = (null, null, []);
    private readonly Dictionary<string, List<Room.Piece>> _lying = [];
    /// <summary>The colours of the lamps, from the model.</summary>
    public XV3[] LampColours { get; set; } = [.. Enumerable.Repeat(XV3.One, 9)];
    public RoomState? RoomNow { get; set; }

    private static readonly BlendState Adding = new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One };

    /// <summary>Before the picture: what shiny things mirror with these lamps lit. Only when a lamp has changed.</summary>
    private void MixSeen(Street street)
    {
        if (RoomNow is not { } now || street.FrontDoor is not { } door || !door.Pictures.ContainsKey("landing")) return;
        _roomFx ??= _a.Effect("Room");
        if (_plain == null) { _plain = new(_gd, 1, 1); _plain.SetData([Color.White]); _flat = new(_gd, 1, 1); _flat.SetData([new Color(128, 128, 255)]); }
        var room = street.Unlocked ? street.Furnished : null;
        if (_seen != null && _seenFor.Room == room && _seenFor.Door == door && _seenFor.Lit.Zip(now.Lit).All(x => MathF.Abs(x.First - x.Second) < .004f)) return;
        _seenFor = (room, door, [.. now.Lit]); _seen ??= new(_gd, 1024, 3200, false, SurfaceFormat.HalfVector4, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        _gd.SetRenderTarget(_seen); _gd.Clear(Color.Black); _gd.BlendState = Adding; _gd.DepthStencilState = DepthStencilState.None; _gd.RasterizerState = RasterizerState.CullNone; _roomFx.CurrentTechnique = _roomFx.Techniques["Mix"];
        // The room's four views fill the upper four fifths, the one from the stairs the rest.
        void Lay(Texture2D t, float weight, float top, float bottom)
        {
            float a = 1 - 2 * top, b = 1 - 2 * bottom; Set(_roomFx, "SeenTex", t); Set(_roomFx, "Weight", weight); _roomFx.CurrentTechnique.Passes[0].Apply();
            _gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, (VertexPositionTexture[])[new(new(-1, a, 0), new(0, 0)), new(new(1, a, 0), new(1, 0)), new(new(-1, b, 0), new(0, 1)), new(new(1, b, 0), new(1, 1))], 0, 2);
        }
        Lay(door.Pictures["landing"], 1, .8f, 1);
        if (room != null) for (int i = 0; i < 8; i++) if (now.Lit[i] > 0) Lay(room.Pictures[$"seen{i}"], now.Lit[i], 0, .8f);
        _gd.SetRenderTarget(null);
    }

    private void SetRoom(Room room, Preset p, XMatrix viewProj, Vector3 eye, RoomState now)
    {
        var e = _roomFx!; var l = now.Lit; Set(e, "World", room.World); Set(e, "ViewProj", viewProj); Set(e, "Eye", eye); e.Parameters["EyeIn"]?.SetValue(XV3.Transform(X(eye), room.Into)); Set(e, "Lamp", new Vector3(.28f, 2.22f, -1.02f)); Set(e, "Bright", p.RoomBright); Set(e, "Reflections", p.RoomReflections);
        e.Parameters["LitA"]?.SetValue(new XV4(l[0], l[1], l[2], l[3])); e.Parameters["LitB"]?.SetValue(new XV4(l[4], l[5], l[6], l[7])); e.Parameters["Colour"]?.SetValue(LampColours); Set(e, "SeenTex", _seen!); Set(e, "Pose", XMatrix.Identity); Set(e, "Extra", Vector3.Zero); e.Parameters["Shift"]?.SetValue(XV2.Zero);
        for (int i = 0; i < 4; i++) Set(e, $"Light{i}", room.Pictures.GetValueOrDefault($"light{i}") ?? _plain!);
    }

    private static XMatrix X(Matrix4x4 m) => new(m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);

    private void DrawPiece(Room.Piece q, Texture2D? picture, Texture2D? relief)
    {
        var e = _roomFx!; Set(e, "ColorTex", picture ?? _plain!); Set(e, "ReliefTex", relief ?? _flat!);
        Set(e, "Tint", q.Tint); Set(e, "Rough", q.Rough); Set(e, "Metal", q.Metal); Set(e, "Relief", q.Clear > 0 ? q.Clear : q.Relief); Set(e, "Glow", q.Glow * (q.Lamp < 0 ? 1 : RoomNow!.Lit[q.Lamp]));
        _gd.SetVertexBuffer(q.Corners); _gd.Indices = q.Order; e.CurrentTechnique.Passes[0].Apply(); _gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, q.Order.IndexCount / 3);
    }

    /// <summary>Among the street, before its panes of glass: one looks in from the lane as well as out.</summary>
    private void DrawRoom(Room room, Preset p, XMatrix viewProj, Vector3 eye, bool things)
    {
        if (RoomNow is not { } now || _seen == null) return;
        SetRoom(room, p, viewProj, eye, now); var e = _roomFx!; e.CurrentTechnique = e.Techniques["Room"];
        _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default; _gd.RasterizerState = RasterizerState.CullNone;
        foreach (var part in room.Pieces.Where(q => q.Clear == 0).GroupBy(q => q.Part))
            foreach (var pose in now.Poses.Contains(part.Key) ? now.Poses[part.Key] : [Matrix4x4.Identity])
            {
                Set(e, "Pose", X(pose));
                foreach (var q in part) DrawPiece(q, q.Picture == null ? null : room.Pictures[q.Picture], q.Picture == null ? null : room.Pictures[q.Picture + "_n"]);
            }
        if (things)
            foreach (var (model, page, pose, light) in now.Things)
            {
                if (!_lying.TryGetValue(model, out var pieces)) _lying[model] = pieces = Room.Thing(_gd, _a.Modules[model], m => (Finish[m].Rough, Finish[m].Metal, Finish[m].Sheet > 0));
                Set(e, "Pose", X(pose)); Set(e, "Extra", light);
                foreach (var q in pieces) { e.Parameters["Shift"]?.SetValue(q.Part == "item_page" ? new XV2(page % 4 / 4f, page / 4 / 2f) : XV2.Zero); DrawPiece(q, q.Picture == null ? null : _a.Textures[model], null); }
            }
        for (int i = 0; i < 8; i++) _gd.SamplerStates[i] = Grazing;
    }

    /// <summary>Its glass and its water, over everything that stands behind them.</summary>
    private void DrawClear(Room room, Preset p, XMatrix viewProj, Vector3 eye, float rain, float time)
    {
        if (RoomNow is not { } now || _seen == null) return;
        SetRoom(room, p, viewProj, eye, now); var e = _roomFx!; Set(e, "RainAmount", rain); Set(e, "Time", time); e.CurrentTechnique = e.Techniques["Clear"];
        _gd.BlendState = Premultiplied; _gd.DepthStencilState = DepthStencilState.DepthRead; _gd.RasterizerState = RasterizerState.CullNone;
        foreach (var q in room.Pieces.Where(q => q.Clear > 0))
        {
            if (q.Part.StartsWith("stream_") && now.Flow.GetValueOrDefault(q.Part) <= 0) continue;
            foreach (var pose in now.Poses.Contains(q.Part) ? now.Poses[q.Part] : [Matrix4x4.Identity]) { Set(e, "Pose", X(pose)); DrawPiece(q, null, null); }
        }
        for (int i = 0; i < 8; i++) _gd.SamplerStates[i] = Grazing;
    }
}
