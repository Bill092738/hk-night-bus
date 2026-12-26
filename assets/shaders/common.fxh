// Shared by every effect; NightBus.Tools splices this in before compiling. Shader Model 3 only.
float4x4 World;
float4x4 ViewProj;       // turns only: the eye is taken off first, see project()
float3 Eye;
float Time;
float3 SodiumColor;      // already includes sodiumWarmth and sodiumIntensity
float NeonIntensity;
float WindowIntensity;
float3 Ambient;
float3 HeadPos;          // bus headlights
float3 HeadDir;
float ViewDistance;       // metres; past this the night has swallowed everything
float SignalOn[8];        // NightBus.Core.Lens order

// The street is hundreds of metres long. Projected from there, rounding in depth outweighs the centimetre between a
// sign and its board, and one shows through the other whenever the view turns.
float4 project(float3 p) { return mul(float4(p - Eye, 1), ViewProj); }

float seen(float d) { return 1 - smoothstep(0.30, 1.0, d / ViewDistance); }

float hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float hash2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13 + p.y); }
float noise2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + float2(1, 1)), f.x), f.y);
}
float fbm(float2 p) { return noise2(p) * 0.5 + noise2(p * 2.03 + 7.1) * 0.3 + noise2(p * 4.1 + 3.7) * 0.2; }
float3 toLinear(float3 c) { return c * c * (c * 0.305 + 0.695); }

float3 headlight(float3 p, float3 n)
{
    float3 v = p - HeadPos;
    float d = length(v) + 0.001;
    v /= d;
    float cone = smoothstep(0.80, 0.985, dot(v, HeadDir));
    return float3(1, 0.86, 0.66) * cone * saturate(dot(n, -v) * 0.8 + 0.2) * 14 / (d * d * 0.35 + 6);
}
