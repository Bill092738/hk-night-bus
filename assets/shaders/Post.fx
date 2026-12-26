texture Tex; sampler2D TexS = sampler_state { Texture = <Tex>; };
texture DepthTex; sampler2D DepthS = sampler_state { Texture = <DepthTex>; };
texture BloomTex; sampler2D BloomS = sampler_state { Texture = <BloomTex>; };
float2 Texel;
float3 RayFwd; float3 RayRight; float3 RayUp;
float FogDensity; float3 FogColor; float3 FogTint; float GroundY;
float BloomThreshold; float BloomAmount;
float Exposure; float Temperature; float Contrast; float Grain; float Vignette; float Fade;
float Gamma;             // the player's screen, see the brightness page

struct VOut { float4 pos : POSITION0; float2 uv : TEXCOORD0; float2 ndc : TEXCOORD1; };
VOut VS(float3 pos : POSITION0, float2 uv : TEXCOORD0)
{
    VOut o; o.pos = float4(pos, 1); o.uv = uv; o.ndc = pos.xy; return o;
}

// Where nothing is drawn, the night is still far away.
struct Far { float4 color : COLOR0; float4 depth : COLOR1; };
Far NightPS(VOut i) { Far o; o.color = float4(0, 0, 0, 1); o.depth = float4(600, 0, 0, 1); return o; }

float4 CopyPS(VOut i) : COLOR0 { return tex2D(TexS, i.uv); }

float4 FogPS(VOut i) : COLOR0
{
    float3 c = tex2D(TexS, i.uv).rgb;
    float d = tex2D(DepthS, i.uv).r;
    if (d <= 0) d = 600;
    float3 dir = normalize(RayFwd + RayRight * i.ndc.x + RayUp * i.ndc.y);
    // Fog thins with height; closed-form integral of exp(-(y-ground)/H).
    float H = 34, y0 = (Eye.y - GroundY) / H, k = dir.y / H * d;
    float thick = exp(-max(y0, 0)) * (abs(k) < 0.001 ? 1 : (1 - exp(-clamp(k, -6, 20))) / k);
    float f = 1 - exp(-FogDensity * d * thick);
    float3 fog = FogColor + FogTint * (0.6 + 0.4 * saturate(1 - dir.y * 2.5));
    return float4(lerp(lerp(c, fog, saturate(f)), FogColor * 0.6 + fog * 0.12, 1 - seen(d)), 1);
}

float3 pick(float2 uv) { return tex2D(TexS, uv).rgb; }
float3 downsample(float2 uv)
{
    float3 c = pick(uv) * 4;
    c += pick(uv + Texel * float2(1, 1)) + pick(uv + Texel * float2(-1, 1)) + pick(uv + Texel * float2(1, -1)) + pick(uv + Texel * float2(-1, -1));
    return c / 8;
}
float4 DownPS(VOut i) : COLOR0 { return float4(downsample(i.uv), 1); }
float4 BrightPS(VOut i) : COLOR0
{
    float3 c = min(downsample(i.uv), 24);
    float l = max(c.r, max(c.g, c.b));
    float soft = saturate((l - BloomThreshold * 0.5) / max(BloomThreshold, 0.01));
    return float4(c * soft * soft, 1);
}
float4 UpPS(VOut i) : COLOR0
{
    float2 t = Texel;
    float3 c = pick(i.uv + t * float2(-2, 0)) + pick(i.uv + t * float2(2, 0)) + pick(i.uv + t * float2(0, 2)) + pick(i.uv + t * float2(0, -2));
    c += 2 * (pick(i.uv + t * float2(-1, 1)) + pick(i.uv + t * float2(1, 1)) + pick(i.uv + t * float2(1, -1)) + pick(i.uv + t * float2(-1, -1)));
    return float4(c / 12, 1);
}

float3 film(float3 x)
{
    return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
}

float4 FinalPS(VOut i) : COLOR0
{
    float3 c = tex2D(TexS, i.uv).rgb + tex2D(BloomS, i.uv).rgb * BloomAmount;
    c *= Exposure * float3(1 + Temperature * 0.25, 1, 1 - Temperature * 0.25);
    float2 q = i.uv - 0.5;
    c *= 1 - Vignette * smoothstep(0.15, 0.75, dot(q, q) * 1.9);
    // Let very bright neon drift towards white instead of clipping to a flat hue.
    float l = dot(c, float3(0.3, 0.59, 0.11));
    c = lerp(c, l.xxx, saturate((l - 2.5) * 0.06));
    c = film(c * 0.8);
    c = pow(c, 1 / 2.2);
    c = saturate((c - 0.5) * Contrast + 0.5);
    float g = hash2(i.uv * float2(1913, 1077) + frac(Time * 7.13) * 91) - 0.5;
    c += g * Grain * (1.05 - saturate(l) * 0.8);
    return float4(pow(saturate(c), 1 / Gamma) * Fade, 1);
}

// While the bag is open: the picture blurs and darkens, and a little warm light stays in the middle. Laid over the sharp
// one, whose share is the alpha.
float Blurred; float Darker; float Warm;
float4 DimPS(VOut i) : COLOR0
{
    float3 c = tex2D(TexS, i.uv).rgb * Blurred * Darker;
    float2 q = (i.uv - float2(0.5, 0.45)) * float2(Texel.y / Texel.x, 1);
    c += float3(0.105, 0.075, 0.045) * Warm * exp(-dot(q, q) * 9);
    c += (hash2(i.uv * float2(1913, 1077) + frac(Time * 7.13) * 91) - 0.5) * 0.012 * Blurred;      // or the dark would show steps
    return float4(max(c, 0), (1 - Blurred) * Darker);
}

technique Dim { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 DimPS(); } }
technique Night { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 NightPS(); } }
technique Copy { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 CopyPS(); } }
technique Fog { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 FogPS(); } }
technique Bright { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 BrightPS(); } }
technique Down { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 DownPS(); } }
technique Up { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 UpPS(); } }
technique Final { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 FinalPS(); } }
