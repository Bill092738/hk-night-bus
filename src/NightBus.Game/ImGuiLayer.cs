using System.Runtime.InteropServices;
using ImGuiNET;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace NightBus.Game;

/// <summary>Minimal Dear ImGui backend: the mouse, and enough of the keyboard to type a number, which is all the tuning panel needs.</summary>
public sealed class ImGuiLayer
{
    private readonly GraphicsDevice _gd;
    private readonly BasicEffect _fx;
    private readonly Texture2D _font;
    private Vertex[] _v = new Vertex[4096];
    private short[] _i = new short[8192];
    private int _wheel;
    private static readonly RasterizerState Scissor = new() { CullMode = CullMode.None, ScissorTestEnable = true };

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Vertex : IVertexType
    {
        public Vector2 Pos, Uv; public Color Col;
        private static readonly VertexDeclaration D = new(new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
            new VertexElement(8, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0), new VertexElement(16, VertexElementFormat.Color, VertexElementUsage.Color, 0));
        readonly VertexDeclaration IVertexType.VertexDeclaration => D;
    }

    public unsafe ImGuiLayer(GraphicsDevice gd, float scale)
    {
        _gd = gd;
        ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.NativePtr->IniFilename = null;
        io.FontGlobalScale = scale;
        io.Fonts.GetTexDataAsRGBA32(out byte* px, out int w, out int h, out _);
        var data = new Color[w * h];
        new Span<Color>(px, data.Length).CopyTo(data);
        _font = new Texture2D(gd, w, h);
        _font.SetData(data);
        io.Fonts.SetTexID(1);
        _fx = new BasicEffect(gd) { TextureEnabled = true, VertexColorEnabled = true, Texture = _font };
    }

    /// <summary>A box of the panel has the keyboard.</summary>
    public bool Typing => ImGui.GetIO().WantTextInput;

    /// <summary>Numbers are all there is to type; a letter among them would make the box ignore the lot.</summary>
    public void Type(char c) { if (char.IsAsciiDigit(c) || c is '.' or '-') ImGui.GetIO().AddInputCharacter(c); }

    public void Key(Keys key, bool down)
    {
        ImGuiKey k = key switch
        {
            Keys.Back => ImGuiKey.Backspace, Keys.Delete => ImGuiKey.Delete, Keys.Left => ImGuiKey.LeftArrow, Keys.Right => ImGuiKey.RightArrow,
            Keys.Home => ImGuiKey.Home, Keys.End => ImGuiKey.End, Keys.Enter => ImGuiKey.Enter, Keys.Escape => ImGuiKey.Escape, _ => ImGuiKey.None,
        };
        if (k != ImGuiKey.None) ImGui.GetIO().AddKeyEvent(k, down);
    }

    /// <summary>Forget what is held down: the panel hears nothing while it is closed.</summary>
    public void Release() { ImGui.GetIO().ClearInputKeys(); ImGui.GetIO().ClearEventsQueue(); }

    public void Begin(float dt, int w, int h, MouseState m)
    {
        var io = ImGui.GetIO();
        io.DisplaySize = new(w, h);
        io.DeltaTime = Math.Max(dt, 1e-4f);
        io.AddMousePosEvent(m.X, m.Y);
        io.AddMouseButtonEvent(0, m.LeftButton == ButtonState.Pressed);
        io.AddMouseButtonEvent(1, m.RightButton == ButtonState.Pressed);
        io.AddMouseWheelEvent(0, (m.ScrollWheelValue - _wheel) / 120f);
        _wheel = m.ScrollWheelValue;
        ImGui.NewFrame();
    }

    public unsafe void End()
    {
        ImGui.Render();
        var dd = ImGui.GetDrawData();
        if (dd.CmdListsCount == 0) return;
        _gd.BlendState = BlendState.NonPremultiplied; _gd.DepthStencilState = DepthStencilState.None; _gd.RasterizerState = Scissor;
        _gd.SamplerStates[0] = SamplerState.LinearClamp;
        _fx.Projection = Matrix.CreateOrthographicOffCenter(0, dd.DisplaySize.X, dd.DisplaySize.Y, 0, -1, 1);
        for (int n = 0; n < dd.CmdListsCount; n++)
        {
            var list = dd.CmdLists[n];
            int nv = list.VtxBuffer.Size, ni = list.IdxBuffer.Size;
            if (_v.Length < nv) _v = new Vertex[nv * 2];
            if (_i.Length < ni) _i = new short[ni * 2];
            new Span<Vertex>((void*)list.VtxBuffer.Data, nv).CopyTo(_v);
            new Span<short>((void*)list.IdxBuffer.Data, ni).CopyTo(_i);
            for (int c = 0; c < list.CmdBuffer.Size; c++)
            {
                var cmd = list.CmdBuffer[c];
                if (cmd.ElemCount == 0) continue;
                var r = cmd.ClipRect;
                _gd.ScissorRectangle = Rectangle.Intersect(new((int)r.X, (int)r.Y, (int)(r.Z - r.X), (int)(r.W - r.Y)), _gd.Viewport.Bounds);
                _fx.CurrentTechnique.Passes[0].Apply();
                _gd.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _v, (int)cmd.VtxOffset, nv - (int)cmd.VtxOffset, _i, (int)cmd.IdxOffset, (int)cmd.ElemCount / 3);
            }
        }
    }
}
