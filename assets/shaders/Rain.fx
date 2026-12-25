// Falling rain, drips and splashes. Every drop is a quad placed in the vertex shader, lit by the same ranked
// lights that streak on the road: rain is close to invisible until it crosses a lamp, a sign or the headlights.
#define LIGHTS 32
#define LANES 16
texture DepthTex; sampler2D DepthS = sampler_state { Texture = <DepthTex>; };
float4 LightPos[LIGHTS];
float4 LightCol[LIGHTS];
float4 Lane[LANES];      // street cross-sections ahead of LaneBase: x offset of the centre, y half width left, z half width right, w ground height
float3 LaneBase; float3 LaneFwd; float3 LaneRight; float LaneStep;
float3 BoxSize; float3 BoxCentre;
float3 Fallen;           // distance fallen so far, wrapped to BoxSize by the game
float3 Relative;         // drop velocity as seen by the camera, m/s
float RainAmount; float RainStreaks; float FogDensity;
float3 Haze;
float3 BusPos; float3 BusX; float3 BusY; float3 BusZ;
float2 Pixel;            // metres per pixel at one metre: x across; y unused

struct VIn { float3 pos : POSITION0; float4 corner : TEXCOORD0; };       // corner: xy, z random, w phase
struct VOut { float4 pos : POSITION0; float4 color : TEXCOORD0; float4 clip : TEXCOORD1; float3 q : TEXCOORD2; };

float3 lightAt(float3 p, float3 view, float forward)
{
    float3 sum = 0;
    for (int k = 0; k < LIGHTS; k++)
    {
        float3 l = LightPos[k].xyz - p;
        float d2 = dot(l, l) + 0.3;
        // Drops throw light forwards, so those between the eye and a lamp are the bright ones.
        float ahead = saturate(dot(l, view) / sqrt(d2));
        float size = LightPos[k].w;
        sum += LightCol[k].rgb * (4 * size * size + 0.25) / d2 * lerp(1, 0.35 + 3 * ahead * ahead * ahead, forward);
    }
    float3 h = p - HeadPos;
    float hd = length(h) + 0.01;
    h /= hd;
    sum += float3(1, 0.86, 0.66) * smoothstep(0.78, 0.97, dot(h, HeadDir)) * 26 / (hd * hd * 0.35 + 5);
    return sum;
}

float inBus(float3 p)
{
    float3 b = p - BusPos;
    float3 l = float3(dot(b, BusX), dot(b, BusY), dot(b, BusZ));
    return step(abs(l.x), 1.27) * step(0.0, l.y) * step(l.y, 4.45) * step(abs(l.z), 6.05);
}

// 1 under the open sky of the street, 0 inside a building.
float outdoors(float3 p, out float ground)
{
    float3 d = p - LaneBase;
    float t = clamp(dot(d, LaneFwd) / LaneStep, 0, LANES - 1.001);
    int k = (int)t;
    float4 lane = lerp(Lane[k], Lane[k + 1], t - k);
    float x = dot(d, LaneRight) - lane.x;
    ground = lane.w;
    return step(-lane.y, x) * step(x, lane.z);
}

VOut FallVS(VIn i)
{
    VOut o;
    float3 low = BoxCentre - BoxSize * 0.5;
    float3 p = low + frac((i.pos * BoxSize + Fallen - low) / BoxSize) * BoxSize;
    float3 to = p - Eye;
    float dist = length(to);
    float3 view = to / dist;
    float ground;
    float open = outdoors(p, ground) * step(ground, p.y) * (1 - inBus(p));
    // A camera shutter of about 1/50 s.
    float3 streak = Relative * 0.020;
    float3 side = cross(view, streak);
    side = side / (length(side) + 1e-4);
    float natural = 0.0011 + 0.0011 * i.corner.z;
    float w = max(natural, dist * Pixel.x * 0.55);
    float3 pos = p + streak * i.corner.y * 0.5 + side * i.corner.x * w;
    // Fade at the walls of the box, in fog, and right against the lens.
    float3 e = abs(p - BoxCentre) / (BoxSize * 0.5);
    float a = saturate((1 - max(e.x, e.z)) * 5) * saturate((dist - 0.5) * 1.2) * exp(-FogDensity * dist);
    a *= smoothstep(0, 0.10, RainAmount - i.corner.z * 0.92) * natural / w * open;
    o.pos = mul(float4(pos, 1), ViewProj);
    if (a < 0.002) o.pos = float4(0, 0, -2, 1);
    o.color = float4((lightAt(p, view, 1) * 0.30 + Haze * 1.6 + Ambient) * a * RainStreaks, 1);
    o.clip = o.pos;
    o.q = float3(i.corner.xy, dist);
    return o;
}

// Water falling from the edge of an awning or a shelter. pos is the edge.
VOut DripVS(VIn i)
{
    VOut o;
    float t = frac(Time * (0.55 + 0.5 * i.corner.z) + i.corner.w) * 1.15;
    float3 p = i.pos - float3(0, 4.9 * t * t, 0);
    float3 to = p - Eye;
    float dist = length(to);
    float3 view = to / dist;
    float len = 0.02 + 9.8 * t * 0.020;
    float3 side = normalize(cross(view, float3(0, 1, 0)));
    float w = max(0.0022, dist * Pixel.x * 0.6);
    float3 pos = p + float3(0, len * i.corner.y * 0.5, 0) + side * i.corner.x * w;
    float ground;
    float inside = outdoors(p, ground);
    float a = smoothstep(0, 0.12, RainAmount - i.corner.z * 0.8) * 0.0022 / w * exp(-FogDensity * dist) * saturate((45 - dist) * 0.1) * step(ground + 0.1, p.y);
    o.pos = mul(float4(pos, 1), ViewProj);
    if (a < 0.002) o.pos = float4(0, 0, -2, 1);
    o.color = float4((lightAt(p, view, 0.5) * 0.45 + Haze * 1.6 + Ambient) * a * RainStreaks, 1);
    o.clip = o.pos;
    o.q = float3(i.corner.xy, dist);
    return o;
}

float visible(float4 clip, float dist, float soft)
{
    float2 suv = clip.xy / clip.w * float2(0.5, -0.5) + 0.5;
    float depth = tex2Dlod(DepthS, float4(suv, 0, 0)).r;
    if (depth <= 0) depth = 600;
    return saturate((depth - dist) / soft + 0.5);
}

float4 StreakPS(VOut i) : COLOR0
{
    float shape = saturate(1 - i.q.x * i.q.x) * saturate(1.15 - i.q.y * i.q.y);
    return float4(i.color.rgb * shape * visible(i.clip, i.q.z, 0.05), 0);
}

// Splash crowns and wheel spray: camera-facing puffs filled in by the game. corner: xy, z size, w brightness (negative = spray).
struct PIn { float3 pos : POSITION0; float4 corner : TEXCOORD0; };
float3 CamRight;
VOut PuffVS(PIn i)
{
    VOut o;
    float3 p = i.pos + CamRight * i.corner.x * i.corner.z + float3(0, (i.corner.y + 1) * abs(i.corner.z) * 0.8, 0);
    float3 to = i.pos - Eye;
    float dist = length(to);
    float b = abs(i.corner.w);
    o.pos = mul(float4(p, 1), ViewProj);
    o.color = float4((lightAt(i.pos + float3(0, 0.1, 0), to / dist, 0.3) + Haze + Ambient) * b * exp(-FogDensity * dist) * RainStreaks, i.corner.w < 0 ? 1 : 0);
    o.clip = o.pos;
    o.q = float3(i.corner.xy, dist);
    return o;
}
float4 PuffPS(VOut i) : COLOR0
{
    float r = length(i.q.xy);
    // A splash is a thin crown opening upwards; spray is a soft cloud.
    float up = i.q.y * 0.5 + 0.5;
    float crown = smoothstep(0.30, 0.0, abs(abs(i.q.x) - (0.25 + 0.65 * up))) * (1 - up) + smoothstep(0.35, 0, length(i.q.xy + float2(0, 0.8))) * 0.5;
    float cloud = pow(saturate(1 - r), 2);
    return float4(i.color.rgb * lerp(crown, cloud, i.color.a) * visible(i.clip, i.q.z, lerp(0.15, 0.6, i.color.a)), 0);
}

technique Fall { pass P0 { VertexShader = compile vs_3_0 FallVS(); PixelShader = compile ps_3_0 StreakPS(); } }
technique Drip { pass P0 { VertexShader = compile vs_3_0 DripVS(); PixelShader = compile ps_3_0 StreakPS(); } }
technique Puff { pass P0 { VertexShader = compile vs_3_0 PuffVS(); PixelShader = compile ps_3_0 PuffPS(); } }
