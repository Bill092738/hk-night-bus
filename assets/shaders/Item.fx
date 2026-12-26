// A thing out of the bag, a hand's breadth from the eyes. It is lit by lamps of its own, and what it mirrors is the
// blurred picture behind it. World turns and places it, ViewProj is the lens; the eye is at the origin.
texture SceneTex; sampler2D SceneS = sampler_state { Texture = <SceneTex>; };     // the picture behind, blurred
texture SheetTex; sampler2D SheetS = sampler_state { Texture = <SheetTex>; };
float3 Color; float Rough; float Metal; float Coat;
float Textured;           // 1: colour from the sheet, 2: a lit screen
float2 SheetShift;        // another cell of the sheet: a language, a page
float Alpha; float Gamma;

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; };
struct VOut { float4 pos : POSITION0; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
VOut VS(VIn i)
{
    VOut o; float4 w = mul(float4(i.pos, 1), World);
    o.pos = mul(w, ViewProj); o.p = w.xyz; o.n = mul(i.n, (float3x3)World); o.uv = i.uv;
    return o;
}

// Round the viewer: the street they look at, and a pale ceiling and a warm lamp that keep a polished back from going black.
float3 around(float3 r, float rough)
{
    float2 uv = 0.5 + r.xy * float2(0.46, -0.46);
    float w = rough * 0.16;          // brushed metal blurs what it mirrors
    float3 c = (tex2D(SceneS, uv + float2(w, w * 0.4)).rgb + tex2D(SceneS, uv + float2(-w * 0.4, w)).rgb
        + tex2D(SceneS, uv - float2(w, w * 0.4)).rgb + tex2D(SceneS, uv + float2(w * 0.4, -w)).rgb) * 0.25;
    c = toLinear(c) * 2.2 + float3(0.016, 0.017, 0.021);
    c += rough * rough * float3(1.5, 1.38, 1.2) * (0.75 + 0.25 * r.y);       // and gathers light from all over the cabin
    float soft = 0.03 + rough * 0.5;
    float lamp = smoothstep(-soft, soft, 0.16 - abs(r.y - 0.50 - r.x * 0.25)) * smoothstep(-soft, soft, 0.60 - abs(r.x + 0.40)) * smoothstep(-0.2, 0.3, r.z);
    c += float3(1.0, 0.76, 0.48) * lamp * (3.6 - 3.0 * rough);
    c += float3(0.10, 0.13, 0.20) * smoothstep(0.55, 0.95, r.x);
    return c;
}

float3 lamp(float3 n, float3 v, float3 l, float3 c, float3 f0, float a2, inout float3 shine)
{
    float nl = saturate(dot(n, l));
    float3 h = normalize(l + v);
    float nh = saturate(dot(n, h)), d = nh * nh * (a2 - 1) + 1;
    shine += c * nl * f0 * min(a2 / (d * d), 40) * 0.25;
    return c * nl;
}

float4 PS(VOut i) : COLOR0
{
    float3 n = normalize(i.n), v = normalize(-i.p);
    // Cords are thin: a face seen from behind belongs to the far side of something open.
    n *= dot(n, v) < 0 ? -1 : 1;
    float4 sheet = tex2D(SheetS, i.uv + SheetShift);
    float3 base = Textured > 0.5 ? toLinear(sheet.rgb) : Color;
    float lit = Textured > 1.5 ? 1 : 0;
    float3 albedo = base * (1 - Metal) * (1 - lit), f0 = lerp(float3(0.04, 0.04, 0.04), base * (1 - lit), Metal);
    float a = max(Rough * Rough, 0.004), a2 = a * a;
    float3 shine = float3(0, 0, 0), light = float3(0.040, 0.040, 0.044) * (0.65 + 0.35 * n.y);
    light += lamp(n, v, normalize(float3(-0.55, 0.62, 0.62)), float3(1.0, 0.74, 0.47) * 0.80, f0, a2, shine);     // the tube over the seat
    light += lamp(n, v, normalize(float3(0.95, 0.10, -0.12)), float3(0.30, 0.50, 0.95) * 0.42, f0, a2, shine);     // the street outside
    light += lamp(n, v, normalize(float3(0.25, -0.75, 0.45)), float3(1.0, 0.45, 0.30) * 0.07, f0, a2, shine);
    // What lies behind colours the shadows a little.
    light += toLinear(tex2D(SceneS, 0.5 + n.xy * float2(0.3, -0.3)).rgb) * 0.5;
    // What is mirrored is close by, so it differs from one end of a flat side to the other.
    float3 r = normalize(reflect(-v, n) + float3(i.p.x * 0.9, i.p.y * 1.1, 0));
    float facing = pow(1 - saturate(dot(n, v)), 5);
    float3 c = albedo * light + shine;
    c += around(r, Rough) * (f0 + (max(1 - Rough, f0) - f0) * facing) * lerp(1, 0.35, Rough * (1 - Metal));
    // A clear coat, as on glass or polished plastic.
    c += around(r, 0.05) * Coat * (0.04 + 0.6 * facing);
    c += base * lit * 0.62;
    c = saturate(c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14));
    c = pow(pow(c, 1 / 2.2), 1 / Gamma);
    return float4(c * Alpha, Alpha);
}

technique Item { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PS(); } }
