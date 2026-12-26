texture Tex;
sampler2D TexS = sampler_state { Texture = <Tex>; };

struct VIn { float3 pos : POSITION0; float3 n : NORMAL0; float2 uv : TEXCOORD0; float4 tint : COLOR0; float4 light : TEXCOORD1; float4 fx : TEXCOORD2; };
struct VOut { float4 pos : POSITION0; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 tint : COLOR0; float4 light : TEXCOORD3; float4 fx : TEXCOORD4; };
struct POut { float4 color : COLOR0; float4 depth : COLOR1; };

VOut VS(VIn i)
{
    VOut o;
    float4 w = mul(float4(i.pos, 1), World);
    o.pos = project(w.xyz);
    o.wp = w.xyz;
    o.n = mul(float4(i.n, 0), World).xyz;
    o.uv = i.uv; o.tint = i.tint; o.light = i.light; o.fx = i.fx;
    // fx.z from 2 upwards names a traffic light lens; its glow follows the controller.
    if (i.fx.z > 1.5) o.fx.x *= SignalOn[(int)(i.fx.z - 1.5)];
    return o;
}

POut Emit(float3 c, float3 wp)
{
    POut o;
    o.color = float4(max(c, 0), 1);
    o.depth = float4(length(wp - Eye), 0, 0, 1);
    return o;
}

float CityGlow; float GroundY;
// The glow of the whole city: cool from the harbour side and above, warm from the street below.
float3 city(float3 n, float height)
{
    float key = saturate(dot(n, normalize(float3(0.66, 0.34, 0.67))));
    float below = saturate(0.45 - 0.55 * n.y) * exp(-max(height, 0) / 16);
    return CityGlow * (float3(0.50, 0.58, 0.78) * key * 0.055 + float3(1.0, 0.60, 0.32) * below * 0.022);
}

float3 lit(VOut i, float3 n)
{
    return city(n, i.wp.y - GroundY) + Ambient * (0.7 + 0.3 * n.y) + i.light.rgb * NeonIntensity + i.light.w * SodiumColor + headlight(i.wp, n);
}

// fx: x emissive gain, y seed, z flicker, w sodium flag
POut SurfacePS(VOut i)
{
    float3 n = normalize(i.n);
    float3 a = toLinear(tex2D(TexS, i.uv * 0.5).rgb) * i.tint.rgb;
    // Rain streaks and soot, stronger lower down on vertical faces.
    float along = dot(i.wp, float3(n.z, 0, -n.x));
    float grime = fbm(float2(along * 2.6, i.wp.y * 0.22)) * 0.65 + fbm(float2(along, i.wp.y) * 0.7) * 0.35;
    a *= lerp(1, 0.35 + grime * 1.1, saturate(1 - abs(n.y)) * 0.85);
    float3 c = a * lit(i, n);
    c += lerp(i.tint.rgb, SodiumColor, i.fx.w) * i.fx.x;
    return Emit(c, i.wp);
}

// Seeds are thousandths. Between the corners of a pane they come out a hair off, and the hashes make noise of a hair.
float whole(float seed) { return floor(seed * 1000 + 0.5) / 1000; }

// One of the pictures of a sheet, a little inside its edges so that neighbours never show.
float3 picture(float2 cells, float which, float2 q)
{
    float2 cell = float2(fmod(which, cells.x), floor(which / cells.x));
    return toLinear(tex2D(TexS, (cell + 0.01 + 0.98 * saturate(q)) / cells).rgb);
}

// Home windows: a room behind curtains, the odd TV. fx.x lit amount, fx.y seed. Rooms: sixteen photographs of rooms that do not exist.
POut WindowPS(VOut i)
{
    float3 n = normalize(i.n);
    float3 v = normalize(Eye - i.wp);
    float seed = whole(i.fx.y);
    float fres = 0.05 + 0.5 * pow(saturate(1 - dot(n, v)), 3);
    float3 env = i.light.rgb * NeonIntensity + i.light.w * SodiumColor;
    float3 c = env * fres * 0.5 + Ambient * 0.4 + city(n, i.wp.y - GroundY) * 0.25;
    float kind = hash1(seed + 0.3);
    float3 warm = float3(1.0, 0.60, 0.27), tube = float3(0.72, 0.95, 0.86), tv = float3(0.30, 0.45, 1.0);
    float3 col = kind < 0.55 ? warm : kind < 0.88 ? tube : tv * (0.6 + 0.4 * noise2(float2(Time * 5, seed * 90)));
    float open = 0.12 + 0.55 * hash1(seed + 1.7);
    float side = abs(i.uv.x - hash1(seed + 4.2));
    float curtain = smoothstep(open, open + 0.02, side);
    float folds = 0.72 + 0.28 * sin(i.uv.x * 70 + sin(i.uv.y * 3 + seed * 20) * 1.2);
    float ceilingGlow = 0.45 + 0.75 * saturate(1 - i.uv.y * 1.1);
    // The room lies behind the glass, so it moves against the frame as one passes.
    float3 across = normalize(cross(float3(0, 1, 0), n));
    float into = max(dot(n, v), 0.25);
    float2 q = 0.5 + (i.uv - 0.5) * 0.66 + float2(-dot(v, across), dot(v, float3(0, 1, 0))) / into * 0.13;
    if (hash1(seed + 5.3) < 0.5) q.x = 1 - q.x;
    float3 room = picture(4, floor(hash1(seed + 9.1) * 15.99), q) * lerp(1, col, 0.6) * 3.8;
    float3 cloth = col * lerp(float3(1, 0.86, 0.7), float3(0.7, 0.95, 0.9), hash1(seed + 8)) * folds * 0.5 * (0.6 + 0.4 * ceilingGlow);
    c += lerp(room, cloth, curtain) * i.fx.x * WindowIntensity;
    return Emit(c, i.wp);
}

// Shop interior by intersecting the view ray with a virtual room, so it has parallax from a moving bus. Photographs of
// shops that do not exist: sixteen that go with the signs, a stairway, and seven for shops without a sign. fx.w says which, from 1.
POut ShopPS(VOut i)
{
    float3 n = normalize(i.n);
    float3 across = normalize(cross(float3(0, 1, 0), n));
    float3 d = normalize(i.wp - Eye);
    float3 r = float3(dot(d, across), d.y, max(-dot(d, n), 0.02));
    float seed = whole(i.fx.y);
    float3 room = float3(2.7, 2.7, 2.6 + 2 * hash1(seed));
    float3 p = float3(i.uv.x * room.x, (1 - i.uv.y) * room.y, 0);
    // Level or square on, r passes through 0. It must keep its sign there, or the wall ends up far behind the eye, blazing.
    r = (r < 0 ? -1 : 1) * max(abs(r), 1e-4);
    float3 t3 = (step(0, r) * room - p) / r;
    float t = min(t3.x, min(t3.y, t3.z));
    float3 q = p + r * t;
    // A photograph taken from the street, thrown back onto the walls of the room from where its camera stood.
    float2 middle = room.xy * float2(0.5, 0.48);
    float2 from = (middle + (q.xy - middle) * 3.0 / (3.0 + q.z)) / room.xy;
    float3 light = lerp(float3(1, 0.86, 0.68), float3(1.0, 0.95, 0.84), step(0.45, hash1(seed + 2.1)));
    float which = i.fx.w > 0.5 ? floor(i.fx.w - 0.5) : 17 + floor(hash1(seed + 7.7) * 6.99);
    float3 c = picture(float2(6, 4), which, float2(from.x, 1 - from.y)) * light * 1.9;
    float3 env = i.light.rgb * NeonIntensity + i.light.w * SodiumColor;
    return Emit(c * i.fx.x * WindowIntensity + env * 0.05, i.wp);
}

POut SignPS(VOut i)
{
    float3 t = tex2D(TexS, i.uv).rgb;
    float3 e = t * t * (0.4 + 0.6 * t);
    float buzz = 1;
    if (i.fx.z > 0.5 && i.fx.z < 1.5)
        buzz = 0.25 + 0.75 * step(0.35, noise2(float2(Time * 11, i.fx.y * 77))) * step(0.22, noise2(float2(Time * 1.7, i.fx.y * 31)));
    float3 c = e * i.fx.x * buzz * NeonIntensity + t * t * (0.05 + 0.6 * i.fx.w) * lit(i, normalize(i.n));   // fx.w: painted panel rather than a lamp
    return Emit(c, i.wp);
}

// Distant blocks: uv in metres.
POut TowerPS(VOut i)
{
    float2 g = i.uv / float2(2.4, 3.0);
    float2 id = floor(g), f = frac(g);
    float h = hash2(id + floor(i.fx.y * 2048 + 0.3) / 2048 * 97);      // steady, like whole(); these come in half precision
    float on = step(0.70, h);
    float pane = step(0.18, f.x) * step(f.x, 0.80) * step(0.28, f.y) * step(f.y, 0.80);
    float3 col = lerp(float3(1, 0.62, 0.3), float3(0.7, 0.95, 1), step(0.86, h));
    float blur = saturate(max(fwidth(g.x), fwidth(g.y)) * 1.3);
    float3 c = (Ambient * 0.5 + city(normalize(i.n), 30) * 0.8) * i.tint.rgb + col * lerp(on * pane, 0.10, blur) * 0.55 * WindowIntensity * i.fx.x;
    return Emit(c, i.wp);
}

float WaterReflection;
float RainAmount;

// The far shore as a function of direction, matched loosely to the real tower blocks standing there.
float3 shore(float3 d)
{
    float az = d.z / max(d.x, 0.05);
    float g = az * 26, id = floor(g);
    float h = 0.10 + 0.36 * hash1(id + 3.3) * hash1(id + 8.1);
    float inside = smoothstep(h, h - 0.03, d.y) * step(0.05, d.x);
    float3 col = lerp(float3(1, 0.58, 0.26), float3(0.62, 0.85, 1), step(0.72, hash1(id * 1.7)));
    float crown = smoothstep(0.02, 0, abs(d.y - h + 0.02)) * step(0.6, hash1(id * 2.3 + 1));
    float3 neon = lerp(float3(1, 0.12, 0.08), float3(0.1, 0.7, 1), step(0.5, hash1(id * 5.1)));
    return (col * inside * (0.25 + 0.75 * smoothstep(0.1, 0.4, abs(frac(g) - 0.5) + 0.2)) * 0.55 + neon * crown * 2.5) * WindowIntensity;
}

// Harbour: ripples smear the far lights into long vertical columns. fx.x is the reflection gain.
POut WaterPS(VOut i)
{
    float3 v = normalize(i.wp - Eye);
    float dist = length(i.wp - Eye);
    float2 p = i.wp.xz;
    float chop = saturate(12 / dist + 0.25);
    float2 slope = float2(fbm(p * 0.55 + Time * float2(0.35, 0.10)) - 0.5, fbm(p * 0.55 + 31 + Time * float2(-0.12, 0.30)) - 0.5) * 0.30 * chop
                 + float2(noise2(p * 2.7 + Time * 0.9) - 0.5, noise2(p * 2.7 + 17 - Time * 0.8) - 0.5) * 0.12 * chop;
    float3 n = normalize(float3(slope.x, 1, slope.y * 0.35));
    float3 r = reflect(v, n);
    r.y = abs(r.y);
    float3 c = (shore(r) + shore(normalize(r + float3(0, 0.10, 0))) + shore(normalize(r + float3(0, -0.05, 0.01)))) / 3;
    float fres = 0.04 + 0.96 * pow(1 - saturate(dot(n, -v)), 4);
    c = c * fres * i.fx.x * WaterReflection + Ambient * 0.25 + (i.light.w * SodiumColor + i.light.rgb * NeonIntensity) * 0.05;
    return Emit(c, i.wp);
}

// People. Hair strands are cut out by the texture's alpha; skin and cloth turn softly out of the light.
POut PersonPS(VOut i)
{
    float4 t = tex2D(TexS, i.uv);
    clip(t.a - 0.4);
    float3 n = normalize(i.n);
    float3 v = normalize(Eye - i.wp);
    float3 a = toLinear(t.rgb) * i.tint.rgb;
    float3 l = lit(i, n);
    return Emit(a * l + l * pow(1 - saturate(abs(dot(n, v))), 4) * 0.05, i.wp);
}

// Shop interiors: light is baked per vertex in Blender, so this only multiplies. fx.x is the glow of lit parts.
POut InteriorPS(VOut i)
{
    float4 t = tex2D(TexS, i.uv);
    clip(t.a - 0.4);
    float3 a = toLinear(t.rgb) * i.tint.rgb;
    return Emit(a * (i.fx.x > 0 ? i.fx.x : i.light.rgb) * WindowIntensity, i.wp);
}

// Shop glass: a faint reflection of the lights nearby, streaked where rain has run down it. Premultiplied, no depth.
POut PanePS(VOut i)
{
    float3 n = normalize(i.n);
    float3 v = normalize(Eye - i.wp);
    float fres = 0.05 + 0.75 * pow(saturate(1 - abs(dot(n, v))), 4);
    float along = dot(i.wp, float3(n.z, 0, -n.x));
    float run = smoothstep(0.62, 0.8, noise2(float2(along * 42, i.wp.y * 1.3 + Time * 0.12))) * RainAmount;
    float3 env = i.light.rgb * NeonIntensity + i.light.w * SodiumColor + Ambient;
    POut o;
    o.color = float4(env * (fres * 0.7 + run * 0.10), saturate(fres * 0.55 + run * 0.10));
    o.depth = 0;
    return o;
}

technique Person { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PersonPS(); } }
technique Interior { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 InteriorPS(); } }
technique Pane { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PanePS(); } }
technique Water { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 WaterPS(); } }
technique Surface { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 SurfacePS(); } }
technique Window { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 WindowPS(); } }
technique Shop { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 ShopPS(); } }
technique Sign { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 SignPS(); } }
technique Tower { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 TowerPS(); } }
