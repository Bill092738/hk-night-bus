using System.Numerics;
using Microsoft.Xna.Framework.Graphics;
using NightBus.Core;
using Color = Microsoft.Xna.Framework.Color;
using XMatrix = Microsoft.Xna.Framework.Matrix;
using XV2 = Microsoft.Xna.Framework.Vector2;
using XV3 = Microsoft.Xna.Framework.Vector3;

namespace NightBus.Game;

/// <summary>The open bag, laid over the finished picture: that blurs and darkens, and the things float in front of it.</summary>
public sealed partial class Renderer
{
    /// <summary>How each material of blender/build_items.py shines. Sheet: 1 takes its colour from the picture, 2 is a lit screen.</summary>
    private static readonly Dictionary<string, (float Rough, float Metal, float Coat, int Sheet)> Finish = new()
    {
        ["item_white"] = (.26f, 0, 1, 0), ["item_steel"] = (.17f, 1, 0, 0), ["item_grey"] = (.5f, 0, 0, 0), ["item_dark"] = (.3f, 0, .8f, 0), ["item_cord"] = (.42f, 0, .15f, 0),
        ["item_foam"] = (.95f, 0, 0, 0), ["item_gold"] = (.25f, 1, 0, 0), ["item_orange"] = (.35f, 0, .6f, 0), ["item_metal"] = (.40f, 1, 0, 1), ["item_sheet"] = (.55f, 0, .1f, 1), ["item_lcd"] = (.3f, 0, 1, 2),
        ["item_page"] = (.8f, 0, 0, 1), ["item_paper"] = (.85f, 0, 0, 0), ["item_blue"] = (.3f, 0, .6f, 0), ["item_foil"] = (.22f, 1, 0, 0),
    };

    private const float Lens = 3;       // metres to where a thing one unit high fills the picture
    private readonly Dictionary<string, (float High, List<(string Material, Vector3 Color, VertexBuffer Vb, int Tris)> Parts)> _items = [];
    private RenderTarget2D? _things;
    private Effect? _item;

    private (float High, List<(string Material, Vector3 Color, VertexBuffer Vb, int Tris)> Parts) Item(string model)
    {
        if (_items.TryGetValue(model, out var item)) return item;
        var parts = _a.Modules[model];
        float high = parts.Max(p => p.Pos.Max(v => v.Y)) - parts.Min(p => p.Pos.Min(v => v.Y));
        return _items[model] = (high, [.. parts.Select(p =>
        {
            var vb = new VertexBuffer(_gd, VertexPositionNormalTexture.VertexDeclaration, p.Pos.Length, BufferUsage.WriteOnly);
            vb.SetData(p.Pos.Select((v, i) => new VertexPositionNormalTexture(X(v), X(p.Normal[i]), new(p.Uv[i].X, p.Uv[i].Y))).ToArray());
            return (p.Material, p.Color, vb, p.Pos.Length / 3);
        })]);
    }

    /// <summary>After Draw, before the words.</summary>
    /// <param name="english">Which language the thing's own screen speaks.</param>
    public void DrawBag(Bag bag, float time, bool english)
    {
        if (bag.Shown <= 0) return;
        // The street as it looks to somebody who is looking at something else.
        for (int i = 0; i < 3; i++) Pass("Down", i == 0 ? Output : _down[i - 1], _down[i]);
        for (int i = 1; i >= 0; i--) Pass("Up", i == 1 ? _down[2] : _up[i + 1], _up[i]);
        _gd.SetRenderTarget(Output);
        Set(_post, "Blurred", bag.Shown); Set(_post, "Darker", float.Lerp(1, float.Lerp(.44f, .19f, bag.Near), bag.Shown)); Set(_post, "Warm", bag.Shown);
        Fullscreen("Dim", _up[0], Beneath);

        var spots = Enumerable.Range(0, Bag.Slots).Where(i => bag[i] != null).Select(i => (Thing: bag[i]!, Page: bag.PageNumber(i), Spot: bag.Place(i, Output.Width / (float)Output.Height), Chosen: i == bag.Chosen)).Where(x => x.Spot.Alpha > .004f).ToArray();
        if (spots.Length == 0) return;
        _item ??= _a.Effect("Item");
        _things ??= new(_gd, Output.Width, Output.Height, false, SurfaceFormat.Color, DepthFormat.Depth24, 4, RenderTargetUsage.DiscardContents);
        _gd.SetRenderTarget(_things);
        _gd.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Transparent, 1, 0);
        _gd.BlendState = BlendState.Opaque; _gd.DepthStencilState = DepthStencilState.Default; _gd.RasterizerState = RasterizerState.CullNone;
        Samplers();
        Set(_item, "ViewProj", XMatrix.CreatePerspective(Output.Width / (float)Output.Height * .5f / Lens, .5f / Lens, .5f, 10));
        Set(_item, "SceneTex", _up[1]); Set(_item, "Gamma", Gamma);
        foreach (var (thing, page, spot, chosen) in spots)
        {
            var (high, parts) = Item(thing.Model);
            // It hangs in the air, so it is never quite still.
            float yaw = (chosen ? bag.Yaw : Bag.RestYaw) + spot.Aside * .55f + .05f * MathF.Sin(time * .8f), pitch = (chosen ? bag.Pitch : Bag.RestPitch) + .025f * MathF.Sin(time * .63f + 1);
            Set(_item, "World", XMatrix.CreateScale(spot.Size / high) * XMatrix.CreateRotationY(-yaw) * XMatrix.CreateRotationX(pitch) * XMatrix.CreateTranslation(spot.At.X, spot.At.Y + .004f * MathF.Sin(time * 1.1f), -Lens));
            Set(_item, "Alpha", spot.Alpha); Set(_item, "SheetTex", _a.Textures[thing.Model]);
            foreach (var (material, colour, vb, tris) in parts)
            {
                var (rough, metal, coat, sheet) = Finish[material];
                Set(_item, "Color", colour); Set(_item, "Rough", rough); Set(_item, "Metal", metal); Set(_item, "Coat", coat); Set(_item, "Textured", (float)sheet);
                // The same screen in another language, or another page in the same place.
                _item.Parameters["SheetShift"]?.SetValue(material == "item_lcd" ? new XV2(0, english ? .375f : 0) : material == "item_page" ? new XV2(page % 4 / 4f, page / 4 / 2f) : default);
                DrawBuffer(_item, "Item", vb, tris);
            }
        }
        _gd.SetRenderTarget(Output);
        Fullscreen("Copy", _things, Premultiplied);
    }

    /// <summary>The new picture in full, the old one by the share its alpha leaves.</summary>
    private static readonly BlendState Beneath = new()
    { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.SourceAlpha, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };
}
