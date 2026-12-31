namespace CapriKit.DirectX11.PostProcessing;

internal static class FullScreenTriangleShader
{
    /// <summary>
    /// Set this vertex shader and draw 3 vertices without setting any input layout or vertex data to get a triangle that covers
    /// the entire screen. Useful for full-screen effects like post processing or color correction.
    /// </summary>
    public const string Source = """
        float4 VS(uint id : SV_VertexID) : SV_POSITION
        {
            // Vertices (-1, 1), (3, 1) and (-1, -3) form one triangle that covers the whole viewport
            float2 uv = float2((id << 1) & 2, id & 2);
            return float4(uv.x * 2.0f - 1.0f, 1.0f - uv.y * 2.0f, 0.0f, 1.0f);
        }
        """;
}
