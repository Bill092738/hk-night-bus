// The furnished room: materials from pictures, light from a map that was path traced (blender/room_bake.py), reflections from
// four views all round, put right for the walls they hit. Everything is worked out in the room's own metres.
texture ColorTex; sampler2D ColorS = sampler_state { Texture = <ColorTex>; MinFilter = Anisotropic; MagFilter = Linear; MipFilter = Linear; MaxAnisotropy = 12; AddressU = Wrap; AddressV = Wrap; };
texture ReliefTex; sampler2D ReliefS = sampler_state { Texture = <ReliefTex>; MinFilter = Anisotropic; MagFilter = Linear; MipFilter = Linear; MaxAnisotropy = 8; AddressU = Wrap; AddressV = Wrap; };
// Every lamp has its light to itself: the lantern in colour, the others three to a map, each with one colour of its own.
texture Light0; sampler2D Light0S = sampler_state { Texture = <Light0>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
texture Light1; sampler2D Light1S = sampler_state { Texture = <Light1>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
texture Light2; sampler2D Light2S = sampler_state { Texture = <Light2>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
texture Light3; sampler2D Light3S = sampler_state { Texture = <Light3>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
texture SeenTex; sampler2D SeenS = sampler_state { Texture = <SeenTex>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
float3 Tint; float Rough; float Metal; float Relief; float Glow;
float3 EyeIn;            // the eye, in the room
float3 Lamp;             // the lantern, which most of the light comes from
float Bright;
float Reflections;
float4x4 Pose;           // of a piece that moves, in the room
float4 LitA;             // lantern, kitchen, bedside, mood
float4 LitB;             // table, bathroom, wardrobe, night
float3 Colour[9];        // of each lamp's light; the last is that of the stairs
float3 Extra;            // light on a thing that lies about
float2 Shift;            // to another page of its picture
float RainAmount;
float Weight;            // of one lamp, while what they show is put together

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float2 map : TEXCOORD1; float4 c0 : TEXCOORD2; float4 c1 : TEXCOORD3; float4 c2 : TEXCOORD4; };
struct VOut { float4 pos : POSITION0; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float2 map : TEXCOORD3; float3 corner : TEXCOORD4; float3 wp : TEXCOORD5; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o; float4 q = mul(float4(i.pos, 1), Pose), w = mul(float4(q.xyz, 1), World);
    o.pos = project(w.xyz); o.wp = w.xyz; o.p = q.xyz; o.n = mul(float4(i.n, 0), Pose).xyz; o.uv = i.uv + Shift; o.map = i.map;
    float4 a = i.c0 * i.c0 * 16, b = i.c1 * i.c1 * 16, c = i.c2 * i.c2 * 16;
    o.corner = a.rgb * LitA.x + Colour[1] * (a.w * LitA.y) + Colour[2] * (b.x * LitA.z) + Colour[3] * (b.y * LitA.w) + Colour[4] * (b.z * LitB.x) + Colour[5] * (b.w * LitB.y) + Colour[6] * (c.x * LitB.z) + Colour[7] * (c.y * LitB.w) + Colour[8] * c.z + Extra;
    return o;
}

float lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

// One of the five views, put together from the lamps that are lit, in a direction; level 0 is sharp, 1 to 4 rougher and rougher.
// Each is 1024 by 640.
float3 view(float which, float3 d, float level)
{
    float2 q = float2(0.5 + atan2(d.x, -d.z) / 6.2831853, acos(clamp(d.y, -0.9999, 0.9999)) / 3.14159265);
    float2 px = level < 0.5 ? clamp(q * float2(1024, 512), 0.5, float2(1023.5, 511.5)) : float2(clamp(q.x * 256, 0.5, 255.5) + (level - 1) * 256, 512 + clamp(q.y * 128, 0.5, 127.5));
    return tex2D(SeenS, (px + float2(0, which * 640)) / float2(1024, 3200)).rgb;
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

// What is mirrored at p in direction r.
float3 mirror(float3 p, float3 r, float rough)
{
    if (p.x > 1.625) return seen(4, r, rough);                                   // out on the stairs
    if (p.z > -3.445)
    {
        float3 lo = float3(-1.33, 0, -3.40), hi = float3(1.60, 2.86, 0.93);
        return lerp(seen(0, normalize(toWall(p, r, lo, hi, float3(0.30, 1.40, -0.95))), rough), seen(1, normalize(toWall(p, r, lo, hi, float3(-0.20, 1.45, -2.65))), rough), smoothstep(-1.3, -2.2, p.z));
    }
    float bath = p.x > 0.465 ? 1 : 0;
    return seen(2 + bath, normalize(toWall(p, r, float3(lerp(-1.33, 0.51, bath), 0, -5.50), float3(lerp(0.42, 1.60, bath), 2.86, -3.49), lerp(float3(-0.15, 1.40, -4.45), float3(1.06, 1.40, -4.30), bath))), rough);
}

float3 fromMap(float3 t) { return max(exp2(t * 12 - 8) - 0.0042, 0); }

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

    // The map knows flat surfaces only: what leans towards the lantern gets more of it, what leans away less.
    float3 to = normalize(Lamp - i.p);
    float lean = (max(dot(m, to), 0) + 0.45) / (max(dot(n, to), 0) + 0.45);
    float3 light, bent;
    if (i.map.x < 0) { light = i.corner; bent = light * lerp(1, lean, LitA.x * 0.7); }
    else
    {
        float3 k = fromMap(tex2D(Light1S, i.map).rgb) * LitA.yzw, l = fromMap(tex2D(Light2S, i.map).rgb) * LitB.xyz;
        float3 big = fromMap(tex2D(Light0S, i.map).rgb) * LitA.x;
        light = Colour[1] * k.r + Colour[2] * k.g + Colour[3] * k.b + Colour[4] * l.r + Colour[5] * l.g + Colour[6] * l.b + Colour[7] * (fromMap(tex2D(Light3S, i.map).rgb).r * LitB.w);
        bent = light + big * lean; light += big;
    }

    float3 colour = toLinear(t.rgb) * Tint, f0 = lerp(0.04, colour, Metal), r = reflect(-v, m);
    float3 mirrored = mirror(i.p, r, rough);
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

// Glass and water: nothing but what they mirror, laid over what is behind. Relief 1 is a pane with rain on it, 2 water that runs.
POut ClearPS(VOut i)
{
    float3 v = normalize(EyeIn - i.p), n = normalize(i.n);
    n *= dot(n, v) < 0 ? -1 : 1;
    float wet = 0;
    if (Relief > 1.5) n = normalize(n + 0.35 * float3(noise2(i.p.xy * 90 + float2(0, Time * 9)) - 0.5, noise2(i.p.zy * 70 + float2(4, Time * 7)) - 0.5, noise2(i.p.zx * 80 + Time * 3) - 0.5));
    else wet = smoothstep(0.62, 0.8, noise2(float2(i.p.x * 42, i.p.y * 1.3 + Time * 0.12))) * RainAmount;
    float fres = 0.05 + 0.95 * pow(saturate(1 - abs(dot(n, v))), 5);
    float3 c = mirror(i.p, reflect(-v, n), 0.03) * fres * Bright + i.corner * wet * 0.05;
    POut o; float cover = Relief > 1.5 ? 0.10 + fres * 0.6 : saturate(fres * 0.6 + wet * 0.10);
    if (Relief > 1.5) c += mirror(i.p, refract(-v, n, 0.75), 0.2) * 0.16 * Bright;
    o.color = float4(c, cover); o.depth = 0;
    return o;
}

// What the lamps that are lit show in shiny things: one after the other, added up.
struct MOut { float4 pos : POSITION0; float2 uv : TEXCOORD0; };
MOut MixVS(float3 pos : POSITION0, float2 uv : TEXCOORD0) { MOut o; o.pos = float4(pos, 1); o.uv = uv; return o; }
float4 MixPS(MOut i) : COLOR0 { float4 t = tex2D(SeenS, i.uv); t.rgb *= t.a; return float4(t.rgb * t.rgb * 24 * Weight, 1); }

technique Clear { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 ClearPS(); } }
technique Mix { pass P0 { VertexShader = compile vs_3_0 MixVS(); PixelShader = compile ps_3_0 MixPS(); } }
technique Room { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 RoomPS(); } }
