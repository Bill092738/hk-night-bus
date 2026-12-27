using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using XV3 = Microsoft.Xna.Framework.Vector3;

namespace NightBus.Game;

public sealed partial class Renderer
{
    private Effect? _roomFx;
    private Texture2D? _plain, _flat;
    /// <summary>Among the street, before its panes of glass: one looks in from the lane as well as out.</summary>
    private void DrawRoom(Room room, Preset p, Microsoft.Xna.Framework.Matrix viewProj, Vector3 eye)
    {
        if (_roomFx == null)
        {
            _roomFx = _a.Effect("Room"); _plain = new(_gd, 1, 1); _plain.SetData([Color.White]); _flat = new(_gd, 1, 1); _flat.SetData([new Color(128, 128, 255)]);
        }
        var e = _roomFx; Set(e, "World", room.World); Set(e, "ViewProj", viewProj); Set(e, "Eye", eye); e.Parameters["EyeIn"]?.SetValue(XV3.Transform(X(eye), room.Into)); Set(e, "Lamp", new Vector3(.28f, 2.22f, -1.02f)); Set(e, "Bright", p.RoomBright); Set(e, "Reflections", p.RoomReflections);
        Set(e, "LightTex", room.Pictures["light"]); Set(e, "SeenTex", room.Pictures["seen"]);
        _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default; _gd.RasterizerState = RasterizerState.CullNone;
        foreach (var q in room.Pieces)
        {
            Set(e, "ColorTex", q.Picture == null ? _plain! : room.Pictures[q.Picture]); Set(e, "ReliefTex", q.Picture == null ? _flat! : room.Pictures[q.Picture + "_n"]);
            Set(e, "Tint", q.Tint); Set(e, "Rough", q.Rough); Set(e, "Metal", q.Metal); Set(e, "Relief", q.Relief); Set(e, "Glow", q.Glow);
            e.CurrentTechnique.Passes[0].Apply(); _gd.SetVertexBuffer(q.Corners); _gd.Indices = q.Order; _gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, q.Order.IndexCount / 3);
        }
        for (int i = 0; i < 4; i++) _gd.SamplerStates[i] = Grazing;
    }
}
