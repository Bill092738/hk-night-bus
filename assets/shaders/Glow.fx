// One billboard per light. Each pixel integrates the light scattered by fog along its own view ray,
// stopping at the scene depth, so halos sit correctly in front of and behind buildings.
texture DepthTex; sampler2D DepthS = sampler_state { Texture = <DepthTex>; };
float3 CamRight; float3 CamUp;
float FogDensity;
float GlowAmount;

struct VIn { float3 pos : POSITION0; float4 corner : TEXCOORD0; float4 color : TEXCOORD1; };   // corner: xy, z radius, w source size
struct VOut { float4 pos : POSITION0; float3 wp : TEXCOORD0; float3 centre : TEXCOORD1; float4 color : TEXCOORD2; float4 clip : TEXCOORD3; float2 rs : TEXCOORD4; };

VOut VS(VIn i)
{
    VOut o;
    float3 w = i.pos + (CamRight * i.corner.x + CamUp * i.corner.y) * i.corner.z;
    o.pos = mul(float4(w, 1), ViewProj);
    o.clip = o.pos; o.wp = w; o.centre = i.pos - Eye; o.color = i.color; o.rs = i.corner.zw;
    return o;
}

float4 PS(VOut i) : COLOR0
{
    float2 suv = i.clip.xy / i.clip.w * float2(0.5, -0.5) + 0.5;
    float depth = tex2Dlod(DepthS, float4(suv, 0, 0)).r;
    if (depth <= 0) depth = 600;
    float3 d = normalize(i.wp - Eye);
    float b = dot(i.centre, d);
    float h2 = max(dot(i.centre, i.centre) - b * b, 0);
    float window = saturate(1 - h2 / (i.rs.x * i.rs.x));
    float h = sqrt(h2 + i.rs.y * i.rs.y);
    float scatter = (atan((depth - b) / h) + atan(b / h)) / h;
    float3 c = i.color.rgb * scatter * window * window * FogDensity * GlowAmount * exp(-FogDensity * max(b, 0));
    return float4(max(c, 0), 0);
}

technique Glow { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PS(); } }
