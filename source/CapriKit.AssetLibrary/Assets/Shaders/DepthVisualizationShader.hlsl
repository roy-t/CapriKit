// Post-process effect that shows the reverse-Z scene depth as grey levels: white at the near plane,
// grey at MaxDistance or farther, black where nothing was drawn.
// See CapriKit.DirectX11.PostProcessing.IPostProcess for the binding contract.

Texture2DMS<float> SceneDepth : register(t1);

cbuffer Constants : register(b0)
{
    float Near;
    float MaxDistance;
    float2 Padding;
};

float ToGrey(float depth)
{
    if (depth <= 0.0f) { return 0.0f; }

    // With an infinite far plane and reverse-Z, depth = near / distance
    float distance = Near / depth;
    return lerp(1.0f, 0.125f, saturate(distance / MaxDistance));
}

#pragma PixelShader
float4 PS(float4 position : SV_POSITION) : SV_Target
{
    uint width, height, sampleCount;
    SceneDepth.GetDimensions(width, height, sampleCount);

    float sum = 0.0f;
    for (uint i = 0; i < sampleCount; i++)
    {
        sum += ToGrey(SceneDepth.Load(int2(position.xy), i));
    }

    float grey = sum / sampleCount;
    return float4(grey, grey, grey, 1.0f);
}
