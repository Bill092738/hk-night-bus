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

float TexScale;          // tiles of the ground textures per unit of uv
float Relief;            // how deep the stones look
float Gloss;             // shine of wet stones between the puddles

// Slope of the surface in the texture's own directions turned into the world's, from how both change across the screen.
float3 slope(float3 wp, float3 n, float2 uv, float2 s)
{
    float3 px = ddx(wp), py = ddy(wp);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(py, n), b = cross(n, px);
    float3 t = a * ux.x + b * uy.x, v = a * ux.y + b * uy.y;
    float big = max(max(dot(t, t), dot(v, v)), 1e-12);
    return (t * s.x + v * s.y) / sqrt(big);
}

// fx: x wetness multiplier, w = 1 on the carriageway (painted lines)
// low: extra room for water, 1 against the kerb and in the ruts of the wheels. h: height of the surface here, 0 to 1. s: its slope.
POut Shade(VOut i, float3 alb, float wet, float3 n, float2 uv, float h, float2 s, float smooth, float low)
{
    float3 v = normalize(Eye - i.wp);
    float dist = length(Eye - i.wp);
    // Water finds the hollows: first of the street, then between the stones, so that the edge of a puddle is ragged.
    float hollow = fbm(i.uv * float2(0.50, 0.28) + 3.1) + low * 0.16 + (0.5 - h) * 0.16;
    float level = 0.77 - 0.23 * Puddles;
    float puddle = smoothstep(level, level + 0.05, hollow) * saturate(Puddles * 6) * wet;
    float damp = smoothstep(level - 0.16, level, hollow) * wet;          // dark and shining edge
    // Detail finer than a pixel no longer turns the surface but blurs what it mirrors.
    float fine = saturate(1.25 - length(fwidth(uv)) * 180);
    s *= Relief * (1 - 0.7 * smooth);
    float3 nd = normalize(n + slope(i.wp, n, uv, s) * 0.9 * fine * (1 - puddle));

    float2 bump = (ripple(i.uv * 3.1) + ripple(i.uv * 4.7 + 9) + ripple(i.uv * 7.9 + 4)) * (0.05 + 0.05 * RainAmount) * puddle * saturate(1.4 - dist * 0.05);
    // Beyond the reach of single rings, hard rain just roughens the water.
    bump += (float2(noise2(i.uv * 11 + Time * 3.1), noise2(i.uv * 11 + 40 - Time * 2.7)) - 0.5) * 0.045 * RainAmount * RainAmount * puddle;
    bump += (float2(noise2(i.uv * 0.9), noise2(i.uv * 0.9 + 17)) - 0.5) * 0.04;
    float3 rn = normalize(lerp(nd, n, puddle) + float3(bump.x, 0, bump.y));

    float nv = saturate(dot(lerp(n, rn, 0.5), v));
    float fres = lerp((0.05 + 0.40 * pow(1 - nv, 3.5)) * Gloss * (0.35 + 0.65 * damp) * (0.55 + 0.9 * h), 0.07 + 0.88 * pow(1 - nv, 3), puddle) * wet;
    float3 r = reflect(-v, rn);
    float3 a = normalize(cross(n, v));                 // sideways
    float3 ahead = normalize(cross(a, n));             // along the ground, away from or towards the eye
    if (dot(ahead, v) > 0) ahead = -ahead;
    float ra = dot(r, a), rn1 = dot(r, n);
    float stones = lerp(0.10, 0.055, damp) + 0.10 * (1 - fine) * Relief * (1 - smooth);
    float rough = lerp(stones, 0.012, puddle) + 0.012 * RainAmount * RainAmount;
    float tall = lerp(0.62, 0.20, puddle) * StreakLength;
    float3 spec = 0, from = 0;
    for (int k = 0; k < LIGHTS; k++)
    {
        float3 l = LightPos[k].xyz - i.wp;
        float d = length(l) + 0.01;
        l /= d;
        float z = LightPos[k].w / d;
        float sx = z * 0.8 + rough, sy = z * 0.8 + tall;
        float dx = (dot(l, a) - ra) / sx, dy = (dot(l, n) - rn1) / sy;
        float g = exp(-dx * dx - dy * dy) * smoothstep(-0.1, 0.2, dot(l, ahead));
        spec += LightCol[k].rgb * g * (z * z / (sx * sy));
        from += l * dot(LightCol[k].rgb, 1) / (d * d);
    }
    // Baked light has no direction; the strongest lamps lend it one, and every stone gets a bright and a dark side.
    from /= length(from) + 1e-5;
    float side = 1 + 1.5 * (dot(nd, from) - dot(n, from));
    float3 diffuse = Ambient + i.light.rgb * NeonIntensity + i.light.w * SodiumColor + headlight(i.wp, n);
    float3 c = alb * diffuse * clamp(side, 0.35, 2.2) * lerp(1, 0.62, wet) * (1 - 0.30 * damp) * (1 - 0.45 * puddle);
    c += (spec * 9 + SkyGlow * (0.25 + 1.15 * puddle)) * fres;

    POut o;
    o.color = float4(max(c, 0), 1);
    o.depth = float4(dist, 0, 0, 1);
    return o;
}

POut RoadPS(VOut i)
{
    float3 n = normalize(i.n);
    float2 uv = i.uv * TexScale;
    // The same stones turned and shifted cover every other patch, or the eye finds the tiles.
    float swap = smoothstep(0.46, 0.54, noise2(i.uv * 0.31 + 7));
    float2 uv2 = float2(uv.y, -uv.x) + 0.37;
    bool road = i.fx.y < 50;
    if (!road) swap = 0;
    float3 alb = toLinear(lerp(tex2D(TexS, uv).rgb, tex2D(TexS, uv2).rgb, swap)) * i.tint.rgb;
    float3 m = tex2D(NormalS, uv).rgb, m2 = tex2D(NormalS, uv2).rgb;
    float2 s = lerp(m.rg * 2 - 1, float2(1 - 2 * m2.g, m2.r * 2 - 1), swap);
    float h = lerp(m.b, m2.b, swap);
    float wet = saturate(Wetness * i.fx.x), smooth = 0, edge = i.fx.y - abs(i.uv.x), low = 0;
    alb *= 0.72 + 0.56 * fbm(i.uv * 0.23 + 11);                            // stains and age

    if (road)
    {
        // Wheels have polished two tracks and worn them down a little.
        float track = exp(-pow((abs(i.uv.x) - 0.95) / 0.34, 2));
        smooth = 0.35 * track;
        low = max(smoothstep(0.55, 0.02, edge) * 1.3, 0.35 * track);
        alb *= 1 - 0.14 * track;

        // Trenches dug and filled again, with a line of tar round each.
        float cell = floor(i.uv.y / 13), pick = hash1(cell * 1.7 + 3);
        float2 mid = float2((hash1(cell + 9.1) - 0.5) * 2.2, (cell + 0.5) * 13 + (hash1(cell + 4.4) - 0.5) * 5), half2 = float2(0.45 + 0.5 * hash1(cell + 2.2), 1.2 + 2.6 * hash1(cell + 6.6));
        float2 q = half2 - abs(i.uv - mid);
        float inside = min(q.x, q.y);
        if (pick < 0.62)
        {
            float fill = smoothstep(0, 0.02, inside), tar = smoothstep(0.035, 0.015, abs(inside));
            alb *= lerp(1, 0.55 + 0.75 * hash1(cell + 8.8), fill);
            alb = lerp(alb, 0.012, tar * 0.85);
            s *= 1 - 0.6 * tar; h = lerp(h, 0.3, tar);
        }

        // Manhole covers in the lane, gratings in the gutter.
        float at = floor(i.uv.y / 19);
        float2 d = i.uv - float2((hash1(at + 31.3) - 0.5) * 1.3, (at + 0.25 + 0.5 * hash1(at + 17.7)) * 19);
        float r = length(d);
        if (r < 0.40)
        {
            float2 g = abs(frac(d * 11) - 0.5);
            float lug = smoothstep(0.30, 0.22, max(g.x, g.y)) * step(r, 0.295), ring = smoothstep(0.020, 0.008, abs(r - 0.325));
            alb = lerp(float3(0.045, 0.043, 0.042), 0.012, ring) * (0.7 + 0.8 * lug);
            s = (g.x > g.y ? float2(sign(frac(d.x * 11) - 0.5), 0) : float2(0, sign(frac(d.y * 11) - 0.5))) * smoothstep(0.30, 0.24, max(g.x, g.y)) * smoothstep(0.16, 0.22, max(g.x, g.y)) * 0.7 * step(r, 0.295);
            h = 0.35 + 0.5 * lug; smooth = 0; low = 0;
            if (r > 0.36) { alb *= 1.6; h = 0.6; }
        }
        float2 e = float2(edge - 0.03, abs(frac(i.uv.y / 17 + 0.31) - 0.5) * 17);
        if (e.x > 0 && e.x < 0.34 && e.y < 0.27)
        {
            float bar = smoothstep(0.32, 0.22, abs(frac(e.x * 14.7) - 0.5)), frame = step(min(min(e.x, 0.34 - e.x), 0.27 - e.y), 0.03);
            alb = lerp(0.002, float3(0.05, 0.048, 0.046), max(bar, frame));
            s = 0; h = max(bar, frame); low = 0; wet *= max(bar, frame);
        }

        // Double yellow lines at the kerb, worn off the tops of the stones.
        float yellow = (smoothstep(0.02, 0.0, abs(edge - 0.46) - 0.04) + smoothstep(0.02, 0.0, abs(edge - 0.64) - 0.04)) * i.fx.w;
        float left = saturate(1.35 - 0.9 * noise2(i.uv * 5) - 0.7 * smoothstep(0.55, 0.95, h));
        alb = lerp(alb, float3(0.42, 0.28, 0.04), saturate(yellow) * left);
        smooth = max(smooth, yellow * 0.5);
    }
    else low = 0.25 * (1 - h);
    return Shade(i, alb * (0.62 + 0.62 * h), wet, n, uv, h, s, smooth, low);
}

// Road paint: a stencil cut from the markings atlas, smoother than the asphalt and worn off its highest stones.
POut PaintPS(VOut i)
{
    float mask = tex2D(TexS, i.uv).r;
    float2 uv = i.wp.xz * TexScale;
    float3 m = tex2D(NormalS, uv).rgb;
    float worn = fbm(i.wp.xz * 3.1) * 0.6 + noise2(i.wp.xz * 23) * 0.4;
    clip(mask * (1.25 - worn * 0.75 - 0.30 * smoothstep(0.6, 1, m.b)) - 0.42);
    i.uv = i.wp.xz;
    return Shade(i, i.tint.rgb * (0.75 + 0.35 * worn), saturate(Wetness * i.fx.x), normalize(i.n), uv, m.b, m.rg * 2 - 1, 0.55, 0);
}

technique Road { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 RoadPS(); } }
technique Paint { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PaintPS(); } }
