// Bus body, cabin and rain-covered glass.
texture Tex; sampler2D TexS = sampler_state { Texture = <Tex>; };          // destination blind
texture SceneTex; sampler2D SceneS = sampler_state { Texture = <SceneTex>; };
texture BlurTex; sampler2D BlurS = sampler_state { Texture = <BlurTex>; };
float CabinLight;
float3 StreetLeft;       // light arriving through each side, sampled along the street by the game
float3 StreetRight;
float3 BusRight;
float GlassAmount;       // water on the glass, 0 to 1
float GlassWater;
float GlassFlow;         // accumulated run-off, see Weather.GlassFlow
float DropSize;
float Speed;
float LedRow, LedRows;   // which line of the next-stop display is showing, of how many
texture LedTex; sampler2D LedS = sampler_state { Texture = <LedTex>; };
// Clothes and faces, or what covers seats, floor and rails; the game sets it to repeat.
texture WhoTex; sampler2D WhoS = sampler_state { Texture = <WhoTex>; };

// The cabin's light, path traced beforehand (blender/cabin.py): what the tubes give, and what each group of windows gives.
texture TubeMap; sampler2D TubeS = sampler_state { Texture = <TubeMap>; };
texture Win0; sampler2D Win0S = sampler_state { Texture = <Win0>; };
texture Win1; sampler2D Win1S = sampler_state { Texture = <Win1>; };
texture Win2; sampler2D Win2S = sampler_state { Texture = <Win2>; };
texture Win3; sampler2D Win3S = sampler_state { Texture = <Win3>; };
float3 TubeLight;        // colour and strength of the tubes; the map's own scale is TubeScale
float TubeScale; float WindowScale;
float4 Zone[28];         // light falling on each group of windows: left 0-5 from the rear, right 6-11, front, rear; lower deck, then upper
float3 BusPos; float3 BusUp; float3 BusFwd;
// The strongest street lights, each through one face of the bus, with a depth map as seen from the light.
#define SUNS 8
texture ShadowTex; sampler2D ShadowS = sampler_state { Texture = <ShadowTex>; };
float4 SunPos[SUNS];     // bus space, w radius
float4 SunCol[SUNS];     // w face: 0 left, 1 right, 2 front, 3 rear
float4 CastPos; float CastFace; float CastTile;
float3 ClipN; float ClipD;       // mirrored views keep only what is on the near side of the glass
texture MirrorL; sampler2D MirrorLS = sampler_state { Texture = <MirrorL>; };
texture MirrorR; sampler2D MirrorRS = sampler_state { Texture = <MirrorR>; };
texture MirrorF; sampler2D MirrorFS = sampler_state { Texture = <MirrorF>; };
float WindowReflection;
float3 Coat1; float3 Coat2; float CoatStyle;       // colours of the bodywork, see Renderer.Coats

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float4 tint : COLOR0; float4 light : TEXCOORD1; float4 fx : TEXCOORD2; };
struct VOut { float4 pos : POSITION0; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 tint : COLOR0; float4 fx : TEXCOORD3; float3 lp : TEXCOORD4; float4 clip : TEXCOORD5; float4 map : TEXCOORD6; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o;
    float4 w = mul(float4(i.pos, 1), World);
    o.n = mul(float4(i.n, 0), World).xyz;
    // Blinds and displays are modelled 2 mm in front of their boxes, too little to tell apart from across the terminus.
    o.pos = project(w.xyz + (i.fx.z > 0.5 && i.fx.z < 2.5 ? o.n * 0.008 : 0));
    o.clip = o.pos;
    o.wp = w.xyz;
    o.uv = i.uv; o.tint = i.tint; o.fx = i.fx; o.lp = i.pos; o.map = i.light;
    return o;
}

// Bus space: x right, y up from the road, z towards the front.
float3 toBus(float3 v) { return float3(dot(v, BusRight), dot(v, BusUp), dot(v, BusFwd)); }

// Where the ray from a light at l to p goes through a face of the bus. xy = 0..1 across that face, z = depth behind the
// light, w = depth of the face itself.
float4 through(float3 l, float3 p, float face)
{
    float s = face == 0 || face == 3 ? -1 : 1;
    bool side = face < 1.5;
    float t = side ? (l.x - p.x) * s : (l.z - p.z) * s;
    float d = (side ? l.x * s - 1.25 : l.z * s - 6.02);
    float2 a = side ? l.zy : l.xy, b = side ? p.zy : p.xy;
    float2 q = a + (b - a) * d / max(t, 0.001);
    return float4(q.x / (side ? 12.04 : 2.5) + 0.5, (4.4 - q.y) / 4.2, t, d);
}

// Height of the running sheet of water: ropes that wander sideways and slide down.
float sheet(float2 uv)
{
    float2 p = float2(uv.x * 13 + (noise2(float2(uv.x * 5, uv.y * 3 + GlassFlow * 0.5)) - 0.5) * 2.2, uv.y * 1.5 + GlassFlow * 0.42);
    return noise2(p) * 0.65 + noise2(p * float2(2.1, 2.7) + 5.3) * 0.35;
}

// Light number k at p, with a soft edge that widens with the size of the lamp and the distance from what blocks it.
float3 sun(int k, float3 p, float3 n, float3 v, float gloss, float turn, out float3 shine)
{
    shine = 0;
    float4 l = SunPos[k], c = SunCol[k];
    float3 d = l.xyz - p;
    float d2 = dot(d, d);
    float3 w = d / sqrt(d2);
    float facing = saturate(dot(n, w));
    float4 q = through(l.xyz, p, c.w);
    float2 in01 = step(0, q.xy) * step(q.xy, 1);
    float open = in01.x * in01.y * step(q.w, q.z);
    float lit01 = 0;
    if (open * (facing + gloss) * (c.r + c.g + c.b) > 0)
    {
        float2 size = c.w < 1.5 ? float2(12.04, 4.2) : float2(2.5, 4.2);
        float2 corner = float2(fmod((float)k, 2), floor(k / 2.0));
        float bias = 0.012 + 0.03 * (1 - facing);
        // How far away is whatever blocks the light?
        float reach = l.w * (q.z - q.w) / q.z;
        float near = 0, found = 0;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 2.399963 + turn, r = sqrt((i + 0.5) / 12) * reach;
            float2 u = saturate(q.xy + float2(cos(a), sin(a)) * r / size);
            float z = tex2Dlod(ShadowS, float4((corner + u * 0.998 + 0.001) * float2(0.5, 0.25), 0, 0)).r;
            float hit = step(z + bias, q.z);
            near += z * hit; found += hit;
        }
        lit01 = 1;
        if (found > 0.5)
        {
            near /= found;
            float wide = max(l.w * (q.z - near) / near * q.w / q.z, 0.006);
            float sum = 0;
            for (int j = 0; j < 32; j++)
            {
                float a = j * 2.399963 + turn, r = sqrt((j + 0.5) / 32) * wide;
                float2 u = saturate(q.xy + float2(cos(a), sin(a)) * r / size);
                sum += step(q.z, tex2Dlod(ShadowS, float4((corner + u * 0.998 + 0.001) * float2(0.5, 0.25), 0, 0)).r + bias);
            }
            lit01 = sum / 32;
        }
        // Water running down the pane gathers and spreads the light behind it.
        float water = sheet(q.xy * size * float2(1.3, -1) + 11);
        lit01 *= 1 + GlassAmount * 1.5 * (water - 0.5) * saturate(1.3 - reach);
    }
    float3 e = c.rgb * lit01 / (d2 + 1.5);
    float3 h = normalize(w + v);
    float power = lerp(12, 160, gloss);
    shine = e * pow(saturate(dot(n, h)), power) * (power + 8) * 0.04 * gloss * facing;
    return e * facing;
}

// What a polished surface sees along r: the tubes on the ceiling, or a window.
float3 glimpse(float3 p, float3 r, float rough)
{
    float upper = step(2.40, p.y);
    float3 c = 0;
    float t = ((upper > 0.5 ? 4.24 : 2.28) - p.y) / max(r.y, 0.001);
    if (r.y > 0.02)
    {
        float2 q = p.xz + r.xz * t;
        float blur = 0.03 + rough * t;
        float tube = smoothstep(0.05 + blur, 0.05 - blur, abs(abs(q.x) - 0.785)) * step(abs(q.y), 5.5) * saturate(0.10 / (0.10 + blur));
        c += TubeLight * 9 * tube;
    }
    float side = r.x > 0 ? 1 : -1;
    float tx = (1.22 * side - p.x) / (side * max(abs(r.x), 0.001));
    float3 h = p + r * tx;
    float2 band = upper > 0.5 ? float2(3.0, 4.02) : float2(1.12, 2.02);
    float soft = 0.04 + rough * tx;
    float win = smoothstep(band.x - soft, band.x + soft, h.y) * smoothstep(band.y + soft, band.y - soft, h.y) * step(abs(h.z), 6);
    float zone = clamp((h.z + 6) / 2 - 0.5, 0, 4.999);
    int k = (int)floor(zone) + (side > 0 ? 6 : 0) + (upper > 0.5 ? 14 : 0);
    c += lerp(Zone[k].rgb, Zone[k + 1].rgb, frac(zone)) * win * 1.6;
    return c;
}

// fx: x emissive (below 0: with the cabin light), y = 1 exterior skin, 2 other traffic, 3 inside a taxi, z = 1 destination blind, 2 next-stop display, 3 a person, 4 a textured part of the cabin, w polish
POut BodyPS(VOut i)
{
    clip(dot(i.wp, ClipN) + ClipD);
    float4 who = tex2D(WhoS, i.uv);
    float person = step(2.5, i.fx.z) * step(i.fx.z, 3.5);
    if (i.fx.z > 2.5) { clip(who.a - 0.4); i.tint.rgb = toLinear(who.rgb); }
    if (CoatStyle > 0.5 && abs(i.fx.y - 1) < 0.5 && abs(i.fx.w - 0.555) < 0.009)
    {
        // The front is -z here. A trim strip takes the second colour.
        float edge = CoatStyle < 1.5 ? 1.02 - i.lp.y : CoatStyle < 2.5 ? i.lp.z * 0.75 + i.lp.y - 4.6 : 0.42 - abs(i.lp.y - 2.45);
        i.tint.rgb = lerp(Coat1, Coat2, max(smoothstep(-0.012, 0.012, edge), step(0.555, i.fx.w)));
    }
    float3 n = normalize(i.n);
    float3 v = normalize(Eye - i.wp);
    float3 p = toBus(i.wp - BusPos), m = toBus(n), w = toBus(v);
    float3 c;
    if (i.fx.y > 2.5)
    {
        // Inside a taxi: map holds what its lamp gives, and what comes in on the left and on the right.
        float3 light = i.map.x * float3(1, 0.80, 0.55) * CabinLight * 2.4 + (i.map.y * StreetLeft + i.map.z * StreetRight) * 1.8 + Ambient * (0.10 + 0.9 * (i.map.y + i.map.z));
        c = i.tint.rgb * light + light * i.fx.w * 0.05 * pow(saturate(1 - abs(dot(n, v))), 3);
        c += i.tint.rgb * (i.fx.x > 0 ? i.fx.x : -i.fx.x * CabinLight);
    }
    else if (i.fx.y > 0.5)
    {
        float3 street = lerp(StreetLeft, StreetRight, saturate(0.5 + 0.5 * m.x));
        float ny = saturate(0.75 + 0.25 * n.y);
        c = i.tint.rgb * (Ambient * 0.6 + street * ny + headlight(i.wp, n) * step(1.5, i.fx.y));
        c += street * pow(saturate(1 - abs(dot(n, v))), 4) * 0.30;
        if (i.fx.y < 1.5)
        {
            // Paint: every lamp near by shapes the body and draws a wet highlight on it. Some panels are modelled inside out.
            if (dot(m, w) < 0) m = -m;
            c = i.tint.rgb * (Ambient * 0.6 + street * ny * 0.45);
            float nv = saturate(dot(m, w)), sheen = 0.04 + 0.96 * pow(1 - nv, 5), power = lerp(24, 260, i.fx.w);
            for (int q = 0; q < SUNS; q++)
            {
                float3 d = SunPos[q].xyz - p;
                float d2 = dot(d, d);
                d /= sqrt(d2);
                float3 e = SunCol[q].rgb / (d2 + 1.5);
                float facing = saturate(dot(m, d) * 0.9 + 0.1);
                c += i.tint.rgb * e * facing + e * pow(saturate(dot(m, normalize(d + w))), power) * (power + 8) * 0.05 * i.fx.w * facing;
            }
            // Low down it mirrors the road, higher up the glow of the street.
            float3 r = reflect(-w, m);
            c += (street * (0.25 + 0.5 * saturate(r.y + 0.2)) + Ambient) * (sheen * (0.4 + i.fx.w) + i.fx.w * i.fx.w * 0.10);
            c *= 1 - 0.45 * saturate(0.55 - p.y) - 0.10 * noise2(i.lp.yz * float2(9, 1.7));     // road dirt
        }
        c += i.tint.rgb * i.fx.x;
    }
    else
    {
        if (dot(m, w) < 0) m = -m;
        int deck = p.y > 2.40 ? 14 : 0;
        float3 light = 0, shine = 0;
        float open = 0.5;
        if (i.map.z > 0.5)
        {
            float3 tube = tex2D(TubeS, i.map.xy).rgb;
            tube *= tube * TubeScale;
            open = saturate(tube.g * 12);
            light = tube * TubeLight * 12;
            float4 a = tex2D(Win0S, i.map.xy), b = tex2D(Win1S, i.map.xy), e = tex2D(Win2S, i.map.xy), f = tex2D(Win3S, i.map.xy);
            a *= a * WindowScale; b *= b * WindowScale; e *= e * WindowScale; f *= f * WindowScale;
            light += a.x * Zone[deck].rgb + a.y * Zone[deck + 1].rgb + a.z * Zone[deck + 2].rgb + a.w * Zone[deck + 3].rgb
                   + b.x * Zone[deck + 4].rgb + b.y * Zone[deck + 5].rgb + b.z * Zone[deck + 6].rgb + b.w * Zone[deck + 7].rgb
                   + e.x * Zone[deck + 8].rgb + e.y * Zone[deck + 9].rgb + e.z * Zone[deck + 10].rgb + e.w * Zone[deck + 11].rgb
                   + f.x * Zone[deck + 12].rgb + f.y * Zone[deck + 13].rgb;
        }
        else light = (Zone[deck + 1].rgb + Zone[deck + 4].rgb) * 0.10 + TubeLight * 0.35;      // door leaves
        float2 px = i.clip.xy / i.clip.w * float2(1440, 810);
        float turn = frac(52.9829189 * frac(dot(floor(px), float2(0.06711056, 0.00583715)))) * 6.2832;
        for (int k = 0; k < SUNS; k++)
        {
            float3 s;
            light += sun(k, p, m, w, i.fx.w, turn, s);
            shine += s;
        }
        c = i.tint.rgb * (light + Ambient * 0.15);
        float fres = 0.04 + 0.96 * pow(saturate(1 - dot(m, w)), 5);
        c += shine + glimpse(p, reflect(-w, m), 0.32 * (1 - i.fx.w)) * fres * i.fx.w * open;
        // Cloth and skin catch a soft rim.
        if (person > 0.5) c += light * pow(saturate(1 - dot(m, w)), 4) * 0.10;
        c += TubeLight * i.fx.x * (i.fx.z > 3.5 ? i.tint.rgb : 1);
    }
    if (i.fx.z > 1.5 && i.fx.z < 2.5) c = toLinear(tex2D(LedS, float2(i.uv.x, (LedRow + i.uv.y) / LedRows)).rgb) * 1.6;
    else if (i.fx.z > 0.5 && i.fx.z < 1.5) c = toLinear(tex2D(TexS, i.uv).rgb) * 3;
    POut o;
    o.color = float4(max(c, 0), 1);
    o.depth = float4(length(i.wp - Eye), 0, 0, 1);
    return o;
}

// The cabin from a street light, looking at one face of the bus.
struct COut { float4 pos : POSITION0; float2 uv : TEXCOORD0; float2 t : TEXCOORD1; };
COut CastVS(VIn i)
{
    COut o;
    float3 p = toBus(mul(float4(i.pos, 1), World).xyz - BusPos);
    float4 q = through(CastPos.xyz, p, CastFace);
    float far = q.w + (CastFace < 1.5 ? 2.6 : 12.2);
    o.pos = float4((q.x * 2 - 1) * q.z, (1 - q.y * 2) * q.z, (q.z - q.w + 0.001) * far / (far - q.w), q.z);
    o.uv = i.uv; o.t = float2(q.z, i.fx.z);
    return o;
}
float4 CastPS(COut i) : COLOR0
{
    if (i.t.y > 2.5) clip(tex2D(WhoS, i.uv).a - 0.4);
    return float4(i.t.x, 0, 0, 1);
}

// How many of the drops chosen by a random number are out at this much rain. Fades, so none pops.
float present(float pick, float amount) { return smoothstep(0, 0.12, amount - pick * 0.96); }

// Returns xy = lens offset, z = coverage, for one grid of beads that swell, hold and vanish.
float3 beads(float2 uv, float cells, float seed, float amount)
{
    float2 p = uv * cells, g = floor(p), f = frac(p) - 0.5;
    float h = hash2(g + seed), h2 = hash2(g + seed + 31.7);
    float life = frac(Time * 0.045 + h2);
    float2 c = f - (float2(hash2(g + seed + 3.1), h2) - 0.5) * 0.55;
    // Heavier drops sag and are never quite round.
    c.x *= 1 + 0.35 * (hash2(g + seed + 8.8) - 0.3);
    c.y *= 0.85; c.y += c.x * c.x * 0.9;
    float r = (0.10 + 0.24 * h * h) * smoothstep(0, 0.12, life) * smoothstep(1, 0.85, life) * present(hash2(g + seed + 57.1), amount);
    float d = length(c);
    float m = smoothstep(r, r * 0.6, d) * step(0.001, r);
    return float3(c / max(r, 0.01) * m, m);
}

// Drops that run down (and backwards at speed), leaving a wiped trail. xy offset, z coverage, w trail.
float4 runners(float2 uv, float seed, float2 size, float lean, float amount)
{
    uv.x += uv.y * lean;
    float col = floor(uv.x / size.x);
    float h = hash1(col * 0.37 + seed);
    float fall = GlassFlow * (0.05 + 0.10 * h);
    float y = uv.y / size.y + fall / size.y + h * 7;
    float row = floor(y);
    float k = hash2(float2(col, row) + seed);
    float fy = frac(y);
    float fx = frac(uv.x / size.x) - 0.5;
    float wiggle = (sin(uv.y * 31 + k * 40) * 0.10 + sin(uv.y * 77 + k * 9) * 0.05) + (k - 0.5) * 0.45;
    float x = fx - wiggle;
    float2 c = float2(x * size.x, (fy - 0.18) * size.y);
    c.y *= 0.7;
    float r = size.x * 0.127 * (0.7 + 0.6 * k);
    float on = present(k, amount);
    float m = smoothstep(r, r * 0.55, length(c)) * on;
    float trail = smoothstep(0.10, 0.03, abs(x)) * smoothstep(0.18, 0.24, fy) * smoothstep(1.0, 0.5, fy) * on;
    return float4(c / r * m + float2(x * 3.5 * trail, 0), m, trail);
}

float4 GlassPS(VOut i) : COLOR0
{
    float2 suv = i.clip.xy / i.clip.w * float2(0.5, -0.5) + 0.5;
    float3 v = normalize(Eye - i.wp);
    float2 uv = i.uv;
    float inv = 1 / DropSize;
    // Side windows lean the runs backwards with speed; the windscreens keep them upright.
    float sideways = abs(dot(normalize(i.n), BusRight));
    float lean = Speed * 0.035 * smoothstep(0.4, 0.8, sideways);
    float heavy = smoothstep(0.45, 1.0, GlassAmount);
    float3 a = beads(uv, 34 * inv, 1.0, GlassAmount), b = beads(uv + 3.7, 70 * inv, 9.0, GlassAmount * 1.1), big = beads(uv + 1.9, 17 * inv, 5.0, heavy * 0.55);
    float4 r = runners(uv, 2.0, float2(0.075, 0.55) * DropSize, lean, GlassAmount * 0.8);
    float4 r2 = runners(uv + 0.31, 6.0, float2(0.13, 0.95) * DropSize, lean, heavy * 0.9);
    float keep = (1 - r.w) * (1 - r2.w);
    float2 off = (a.xy + b.xy * 0.6 + big.xy) * keep + r.xy * 1.3 + r2.xy * 1.5;
    float cover = saturate(max(max(a.z, b.z * 0.8), big.z) * keep + r.z + r2.z);

    // The sheet bends everything a little. Windscreens keep half of it so the street stays readable.
    float film = heavy * GlassWater * lerp(0.5, 1, smoothstep(0.4, 0.8, sideways));
    float2 suvw = uv + float2(uv.y * lean, 0);
    float h0 = sheet(suvw);
    float2 slope = float2(sheet(suvw + float2(0.006, 0)) - h0, sheet(suvw + float2(0, 0.02)) - h0) * float2(7, 3.5);
    slope = clamp(slope, -1, 1) * film;

    float mist = GlassAmount * (0.08 + 0.16 * fbm(uv * 3.0)) * keep;
    float2 lens = suv + off * float2(-0.028, 0.040) + slope * float2(-0.017, 0.012);
    lens = clamp(lens, 0.002, 0.998);
    float3 sharp = tex2Dlod(SceneS, float4(lens, 0, 0)).rgb;
    float3 soft = tex2Dlod(BlurS, float4(lens, 0, 0)).rgb;
    float3 c = lerp(sharp, soft, saturate(mist + cover * 0.45 + film * 0.16));
    float rim = cover * saturate(length(off) - 0.45);
    c = c * (1 - 0.45 * rim) + soft * cover * 0.22 * saturate(-off.y) + soft * saturate(slope.x) * 0.30;
    float fres = pow(saturate(1 - abs(dot(normalize(i.n), v))), 4);
    // The lit cabin, mirrored in the pane.
    float3 p = toBus(i.wp - BusPos);
    float3 mirror = p.z > 5.5 && sideways < 0.5 ? tex2Dlod(MirrorFS, float4(suv, 0, 0)).rgb : p.x < 0 ? tex2Dlod(MirrorLS, float4(suv, 0, 0)).rgb : tex2Dlod(MirrorRS, float4(suv, 0, 0)).rgb;
    float bounce = 0.045 + 0.955 * pow(saturate(1 - abs(dot(normalize(i.n), v))), 5);
    bounce = 2 * bounce / (1 + bounce);
    if (sideways < 0.5 && p.z < -5) mirror = 0;
    c = c * (1 - bounce) * 0.95 + mirror * bounce * WindowReflection;
    return float4(c, 1);
}

// Seen from the street the glass is just a faint tint over the lit cabin.
POut GlassOutPS(VOut i)
{
    float3 v = normalize(Eye - i.wp);
    float fres = 0.06 + 0.6 * pow(saturate(1 - abs(dot(normalize(i.n), v))), 3);
    float3 street = dot(normalize(i.n), BusRight) > 0 ? StreetRight : StreetLeft;
    POut o;
    o.color = float4(street * fres * 0.4, 0.22 + fres * 0.4);
    o.depth = 0;          // premultiplied blend with zero alpha keeps the depth target
    return o;
}

technique Cast { pass P0 { VertexShader = compile vs_3_0 CastVS(); PixelShader = compile ps_3_0 CastPS(); } }
technique Body { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 BodyPS(); } }
technique Glass { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 GlassPS(); } }
technique GlassOut { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 GlassOutPS(); } }
