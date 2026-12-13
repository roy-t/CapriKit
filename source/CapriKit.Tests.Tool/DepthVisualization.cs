using CapriKit.AssetLibrary.Shaders;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Shaders;

namespace CapriKit.Tests.Tool;

/// <summary>
/// Shows the scene depth as grey levels: white at <c>near</c>, grey at <c>maxDistance</c> or farther, black where nothing was drawn.
/// Assumes a reverse-Z projection with an infinite far plane. Does not own the shader.
/// </summary>
internal sealed class DepthVisualization : IPostProcess, IDisposable
{
    private readonly ConstantBuffer<DepthVisualizationShader.Constants> ConstantBuffer;
    private readonly float Near;
    private readonly float MaxDistance;

    public DepthVisualization(Device device, IPixelShader shader, float near, float maxDistance)
    {
        PixelShader = shader;
        Near = near;
        MaxDistance = maxDistance;
        ConstantBuffer = new ConstantBuffer<DepthVisualizationShader.Constants>(device);
    }

    public IPixelShader PixelShader { get; }

    public void SetConstants(DeviceContext context)
    {
        ConstantBuffer.Write(context, [new DepthVisualizationShader.Constants { Near = Near, MaxDistance = MaxDistance }]);
        context.PS.SetConstantBuffer(DepthVisualizationShader.ConstantsRegister, ConstantBuffer);
    }

    public void Dispose()
    {
        ConstantBuffer.Dispose();
    }
}
