// Wet ground. Each light draws a stretched reflection directly on the sloping surface, so nothing
// shifts on hills the way a mirrored scene would. uv = (metres right of centre, metres along).
#define LIGHTS 32
texture Tex; sampler2D TexS = sampler_state { Texture = <Tex>; };
texture NormalTex; sampler2D NormalS = sampler_state { Texture = <NormalTex>; };
float4 LightPos[LIGHTS];   // xyz, w = half size
float4 LightCol[LIGHTS];   // rgb radiance after neon/sodium scaling
float Wetness;
float StreakLength;
float RainAmount;
float Puddles;
float3 SkyGlow;

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float4 tint : COLOR0; float4 light : TEXCOORD1; float4 fx : TEXCOORD2; };
struct VOut { float4 pos : POSITION0; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 tint : COLOR0; float4 light : TEXCOORD3; float4 fx : TEXCOORD4; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o;
    o.pos = mul(float4(i.pos, 1), ViewProj);
    o.wp = i.pos; o.n = i.n; o.uv = i.uv; o.tint = i.tint; o.light = i.light; o.fx = i.fx;
    return o;
}

float2 ripple(float2 p)
{
    float2 g = floor(p), f = frac(p) - 0.5;
    float h = hash2(g);
    float t = frac(Time * 1.3 + h);
    float2 c = f - (float2(hash2(g + 11.3), hash2(g + 5.7)) - 0.5) * 0.5;
    float d = length(c) + 0.0001;
    float ring = sin((d - t * 0.45) * 60) * smoothstep(0.09, 0, abs(d - t * 0.45)) * (1 - t);
    return c / d * ring * smoothstep(0, 0.12, RainAmount - hash2(g + 23.9) * 0.9);
}

// fx: x wetness multiplier, w = 1 on the carriageway (painted lines)
// gutter: 1 against the kerb, where water collects first.
POut Shade(VOut i, float3 alb, float wet, float3 n, float gloss, float gutter)
{
    float3 v = normalize(Eye - i.wp);
    float dist = length(Eye - i.wp);
    float puddle = smoothstep(0.70 - Puddles * 0.34, 0.80 - Puddles * 0.30, fbm(i.uv * float2(0.55, 0.32) + 3.1) + gutter * 0.30 * Puddles) * wet;
    float3 nt = (tex2D(NormalS, i.uv * 0.33).xyz * 2 - 1) * (1 - 0.6 * gloss);
    float fine = saturate(1.4 - dist * 0.05);
    float2 bump = nt.xy * 0.10 * (1 - puddle * 0.93) * fine
                + (ripple(i.uv * 3.1) + ripple(i.uv * 4.7 + 9) + ripple(i.uv * 7.9 + 4)) * (0.035 + 0.045 * RainAmount) * wet * fine;
    // Beyond the reach of single rings, hard rain just roughens the water.
    bump += (float2(noise2(i.uv * 11 + Time * 3.1), noise2(i.uv * 11 + 40 - Time * 2.7)) - 0.5) * 0.045 * RainAmount * RainAmount * wet;
    bump += (float2(noise2(i.uv * 0.9), noise2(i.uv * 0.9 + 17)) - 0.5) * 0.05;
    float3 rn = normalize(n + float3(bump.x, 0, bump.y));

    float3 diffuse = Ambient + i.light.rgb * NeonIntensity + i.light.w * SodiumColor + headlight(i.wp, n);
    float3 c = alb * diffuse * lerp(1, 0.45, wet);

    float nv = saturate(dot(rn, v));
    float fres = (0.11 + 0.85 * pow(1 - nv, 2.6)) * wet;
    float3 r = reflect(-v, rn);
    float3 a = normalize(cross(n, v));                 // sideways
    float3 ahead = normalize(cross(a, n));             // along the ground, away from or towards the eye
    if (dot(ahead, v) > 0) ahead = -ahead;
    float ra = dot(r, a), rn1 = dot(r, n);
    float rough = lerp(0.040, 0.012, puddle) + 0.012 * RainAmount * RainAmount;
    float tall = lerp(0.50, 0.20, puddle) * StreakLength;
    float3 spec = 0;
    for (int k = 0; k < LIGHTS; k++)
    {
        float3 l = LightPos[k].xyz - i.wp;
        float d = length(l) + 0.01;
        l /= d;
        float s = LightPos[k].w / d;
        float sx = s * 0.8 + rough, sy = s * 0.8 + tall;
        float dx = (dot(l, a) - ra) / sx, dy = (dot(l, n) - rn1) / sy;
        float g = exp(-dx * dx - dy * dy) * smoothstep(-0.1, 0.2, dot(l, ahead));
        spec += LightCol[k].rgb * g * (s * s / (sx * sy)) ;
    }
    float broken = lerp(0.55 + 0.75 * noise2(i.uv * float2(9, 5)) * noise2(i.uv * 2.3), 1.15, puddle);
    c += (spec * 9 * broken + SkyGlow * (0.4 + puddle)) * fres;

    POut o;
    o.color = float4(max(c, 0), 1);
    o.depth = float4(dist, 0, 0, 1);
    return o;
}

POut RoadPS(VOut i)
{
    float3 n = normalize(i.n);
    float3 alb = toLinear(tex2D(TexS, i.uv * 0.33).rgb) * i.tint.rgb;
    float wet = saturate(Wetness * i.fx.x);

    // Double yellow lines at the kerb, worn away in patches.
    float edge = i.fx.y - abs(i.uv.x);
    float yellow = (smoothstep(0.02, 0.0, abs(edge - 0.22) - 0.04) + smoothstep(0.02, 0.0, abs(edge - 0.40) - 0.04)) * i.fx.w;
    alb = lerp(alb, float3(0.42, 0.28, 0.04), saturate(yellow) * (0.35 + 0.6 * noise2(i.uv * 5)));

    return Shade(i, alb, wet, n, 0, smoothstep(0.75, 0.05, edge));
}

// Road paint: a stencil cut from the markings atlas, slightly glossier than the asphalt and scuffed by tyres.
POut PaintPS(VOut i)
{
    float mask = tex2D(TexS, i.uv).r;
    float worn = fbm(i.wp.xz * 3.1) * 0.6 + noise2(i.wp.xz * 23) * 0.4;
    clip(mask * (1.25 - worn * 0.9) - 0.42);
    i.uv = i.wp.xz;
    return Shade(i, i.tint.rgb * (0.75 + 0.35 * worn), saturate(Wetness * i.fx.x), normalize(i.n), 1, 0);
}

technique Road { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 RoadPS(); } }
technique Paint { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PaintPS(); } }
