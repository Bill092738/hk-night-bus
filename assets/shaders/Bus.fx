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
float LedRow;            // which line of the next-stop display is showing
texture LedTex; sampler2D LedS = sampler_state { Texture = <LedTex>; };
texture WhoTex; sampler2D WhoS = sampler_state { Texture = <WhoTex>; };      // clothes and faces

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float4 tint : COLOR0; float4 fx : TEXCOORD2; };
struct VOut { float4 pos : POSITION0; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 tint : COLOR0; float4 fx : TEXCOORD3; float3 lp : TEXCOORD4; float4 clip : TEXCOORD5; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o;
    float4 w = mul(float4(i.pos, 1), World);
    o.pos = mul(w, ViewProj);
    o.clip = o.pos;
    o.wp = w.xyz;
    o.n = mul(float4(i.n, 0), World).xyz;
    o.uv = i.uv; o.tint = i.tint; o.fx = i.fx; o.lp = i.pos;
    return o;
}

// fx: x emissive, y = 1 exterior skin, z = 1 destination blind, 2 next-stop display, 3 a person
POut BodyPS(VOut i)
{
    float4 who = tex2D(WhoS, i.uv);
    if (i.fx.z > 2.5) { clip(who.a - 0.4); i.tint.rgb = toLinear(who.rgb); }
    float3 n = normalize(i.n);
    float side = dot(n, BusRight);
    float3 street = lerp(StreetLeft, StreetRight, saturate(0.5 + 0.5 * side * (i.fx.y > 0.5 ? 1 : -1)));
    // Inside, street light falls off away from window height and towards the floor.
    float y = i.lp.y < 2.36 ? i.lp.y - 0.35 : i.lp.y - 2.42;
    float window = i.fx.y > 0.5 ? 1 : 0.30 * smoothstep(0.0, 1.2, y) * (0.4 + 0.6 * saturate(abs(i.lp.x)));
    float ceiling = i.fx.y > 0.5 ? 0 : (0.30 + 0.55 * saturate(n.y) + 0.18 * abs(n.x) + 0.12 * abs(n.z)) * lerp(0.35, 1, saturate(y * 0.7));
    float3 c = i.tint.rgb * (Ambient * 0.6 + street * window + float3(1, 0.93, 0.80) * ceiling * CabinLight);
    float3 v = normalize(Eye - i.wp);
    c += street * pow(saturate(1 - abs(dot(n, v))), 4) * 0.12 * (i.fx.y > 0.5 ? 2.5 : 1);
    c += i.tint.rgb * i.fx.x * (i.fx.y > 0.5 ? 1 : CabinLight);
    if (i.fx.z > 1.5 && i.fx.z < 2.5) c = toLinear(tex2D(LedS, float2(i.uv.x, (LedRow + i.uv.y) * 0.25)).rgb) * 2.2;
    else if (i.fx.z > 0.5 && i.fx.z < 1.5) c = toLinear(tex2D(TexS, i.uv).rgb) * 3;
    POut o;
    o.color = float4(max(c, 0), 1);
    o.depth = float4(length(i.wp - Eye), 0, 0, 1);
    return o;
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

// Height of the running sheet of water: ropes that wander sideways and slide down.
float sheet(float2 uv)
{
    float2 p = float2(uv.x * 13 + (noise2(float2(uv.x * 5, uv.y * 3 + GlassFlow * 0.5)) - 0.5) * 2.2, uv.y * 1.5 + GlassFlow * 0.42);
    return noise2(p) * 0.65 + noise2(p * float2(2.1, 2.7) + 5.3) * 0.35;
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
    c = c * (0.93 - 0.25 * fres) + float3(1, 0.93, 0.8) * CabinLight * (0.004 + 0.05 * fres);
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

technique Body { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 BodyPS(); } }
technique Glass { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 GlassPS(); } }
technique GlassOut { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 GlassOutPS(); } }
