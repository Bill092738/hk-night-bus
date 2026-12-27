// The furnished room: materials from pictures, light from a map that was path traced (blender/room_bake.py), reflections from
// four views all round, put right for the walls they hit. Everything is worked out in the room's own metres.
texture ColorTex; sampler2D ColorS = sampler_state { Texture = <ColorTex>; MinFilter = Anisotropic; MagFilter = Linear; MipFilter = Linear; MaxAnisotropy = 12; AddressU = Wrap; AddressV = Wrap; };
texture ReliefTex; sampler2D ReliefS = sampler_state { Texture = <ReliefTex>; MinFilter = Anisotropic; MagFilter = Linear; MipFilter = Linear; MaxAnisotropy = 8; AddressU = Wrap; AddressV = Wrap; };
texture LightTex; sampler2D LightS = sampler_state { Texture = <LightTex>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
texture SeenTex; sampler2D SeenS = sampler_state { Texture = <SeenTex>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
float3 Tint; float Rough; float Metal; float Relief; float Glow;
float3 EyeIn;            // the eye, in the room
float3 Lamp;             // the lantern, which most of the light comes from
float Bright;
float Reflections;

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float2 map : TEXCOORD1; float4 corner : TEXCOORD2; };
struct VOut { float4 pos : POSITION0; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float2 map : TEXCOORD3; float3 corner : TEXCOORD4; float3 wp : TEXCOORD5; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o; float4 w = mul(float4(i.pos, 1), World);
    o.pos = project(w.xyz); o.wp = w.xyz; o.p = i.pos; o.n = i.n; o.uv = i.uv; o.map = i.map; o.corner = i.corner.rgb;
    return o;
}

float lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

// One of the four views, 0 to 3, in a direction; level 0 is sharp, 1 to 4 rougher and rougher. Each view is 1024 by 640.
float3 view(float which, float3 d, float level)
{
    float2 q = float2(0.5 + atan2(d.x, -d.z) / 6.2831853, acos(clamp(d.y, -0.9999, 0.9999)) / 3.14159265);
    float2 px = level < 0.5 ? clamp(q * float2(1024, 512), 0.5, float2(1023.5, 511.5)) : float2(clamp(q.x * 256, 0.5, 255.5) + (level - 1) * 256, 512 + clamp(q.y * 128, 0.5, 127.5));
    float4 t = tex2D(SeenS, (px + float2(0, which * 640)) / float2(1024, 2560));
    t.rgb *= t.a;
    return t.rgb * t.rgb * 24;
}

float3 seen(float which, float3 d, float rough)
{
    float l = rough < 0.4 ? rough * 5 : rough < 0.65 ? 2 + (rough - 0.4) * 4 : 3 + (rough - 0.65) / 0.35;
    float a = floor(min(l, 3.999));
    return lerp(view(which, d, a), view(which, d, a + 1), l - a);
}

// From p in direction r to the wall of the room, and from there back to where the picture was taken.
float3 toWall(float3 p, float3 r, float3 lo, float3 hi, float3 from)
{
    r += 1e-5;
    float3 t = max((hi - p) / r, (lo - p) / r);
    return p + r * min(t.x, min(t.y, t.z)) - from;
}

POut RoomPS(VOut i)
{
    float4 t = tex2D(ColorS, i.uv);
    clip(t.a - 0.5);
    float3 v = normalize(EyeIn - i.p), n = normalize(i.n);
    n *= dot(n, v) < 0 ? -1 : 1;                          // leaves and cloth have one skin

    // The relief, along the picture's own directions.
    float3 bump = tex2D(ReliefS, i.uv).rgb;
    float3 dx = ddx(i.p), dy = ddy(i.p); float2 ux = ddx(i.uv), uy = ddy(i.uv);
    float3 a = cross(dy, n), b = cross(n, dx);
    float3 T = a * ux.x + b * uy.x, B = a * ux.y + b * uy.y;
    float side = dot(dx, a) < 0 ? -1 : 1, scale = side / sqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
    float2 s = (bump.rg * 2 - 1) * Relief;
    float3 m = normalize(n * sqrt(saturate(1 - dot(s, s)) + 0.02) + (T * s.x - B * s.y) * scale);
    float rough = clamp(bump.b * Rough, 0.02, 1);

    float3 light = i.map.x < 0 ? i.corner * i.corner * 16 : exp2(tex2D(LightS, i.map).rgb * 12 - 8);
    // The map knows flat surfaces only: what leans towards the lamp gets more, what leans away less.
    float3 to = normalize(Lamp - i.p);
    float3 bent = light * (max(dot(m, to), 0) + 0.45) / (max(dot(n, to), 0) + 0.45);

    float3 colour = toLinear(t.rgb) * Tint, f0 = lerp(0.04, colour, Metal), r = reflect(-v, m);
    float3 mirrored;
    if (i.p.z > -3.445)
    {
        float3 lo = float3(-1.33, 0, -3.40), hi = float3(1.60, 2.86, 0.93), c0 = float3(0.30, 1.40, -0.95), c1 = float3(-0.20, 1.45, -2.65);
        float k = smoothstep(-1.3, -2.2, i.p.z);
        mirrored = lerp(seen(0, normalize(toWall(i.p, r, lo, hi, c0)), rough), seen(1, normalize(toWall(i.p, r, lo, hi, c1)), rough), k);
    }
    else
    {
        float bath = i.p.x > 0.465 ? 1 : 0;
        float3 c = lerp(float3(-0.15, 1.40, -4.45), float3(1.06, 1.40, -4.30), bath);
        mirrored = seen(2 + bath, normalize(toWall(i.p, r, float3(lerp(-1.33, 0.51, bath), 0, -5.50), float3(lerp(0.42, 1.60, bath), 2.86, -3.49), c)), rough);
    }
    // A dull thing in a dark corner does not mirror the lit middle of the room.
    mirrored *= lerp(1, clamp(lum(light) * 3.2, 0.06, 1.5), saturate(rough * 2.6));
    float nv = saturate(dot(m, v));
    float4 e = rough * float4(-1, -0.0275, -0.572, 0.022) + float4(1, 0.0425, 1.04, -0.04);
    float e4 = min(e.x * e.x, exp2(-9.28 * nv)) * e.x + e.y;
    float2 ab = float2(-1.04, 1.04) * e4 + e.zw;
    float3 c = colour * (1 - Metal) * bent + mirrored * (f0 * ab.x + ab.y) * Reflections + toLinear(t.rgb) * Tint * Glow;
    POut o; o.color = float4(max(c * Bright, 0), 1); o.depth = float4(length(i.wp - Eye), 0, 0, 1);
    return o;
}

technique Room { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 RoomPS(); } }
