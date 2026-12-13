// Post-process effect that tone-maps every MSAA sample of the scene and averages the results.
// See CapriKit.DirectX11.PostProcessing.IPostProcess for the binding contract.

Texture2DMS<float4> SceneColor : register(t0);

cbuffer Constants : register(b0)
{
    uint Method; // 0 = Off, 1 = Reinhard, 2 = ACES, matches ToneMapMethod in CapriKit.Tests.Tool
    float Headroom; // The brightest value the display can show, relative to SDR white (1.0)
    float2 Padding;
};

// Maps [0, inf) to [0, Headroom), so highlights use the extra range of an HDR display.
// Equal to the classic c / (1 + c) when Headroom is 1.
float3 Reinhard(float3 c)
{
    return c / (1.0f + c / Headroom);
}

// Krzysztof Narkowicz, "ACES Filmic Tone Mapping Curve" (2016).
// The input is pre-exposed by 0.6 to match the reference ACES curve, as in the post.
// This fit always maps to [0, 1], so it ignores Headroom and looks like SDR on an HDR display.
float3 Aces(float3 c)
{
    c *= 0.6f;
    return saturate((c * (2.51f * c + 0.03f)) / (c * (2.43f * c + 0.59f) + 0.14f));
}

float3 ToneMap(float3 c)
{
    if (Method == 1) { return Reinhard(c); }
    if (Method == 2) { return Aces(c); }
    return c;
}

#pragma PixelShader
float4 PS(float4 position : SV_POSITION) : SV_Target
{
    uint width, height, sampleCount;
    SceneColor.GetDimensions(width, height, sampleCount);

    float3 sum = float3(0.0f, 0.0f, 0.0f);
    for (uint i = 0; i < sampleCount; i++)
    {
        sum += ToneMap(SceneColor.Load(int2(position.xy), i).rgb);
    }

    return float4(sum / sampleCount, 1.0f);
}
