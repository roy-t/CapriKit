using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Resources.Shaders;

namespace CapriKit.DirectX11.PostProcessing;

/// <summary>
/// An <see cref="IPostProcess"/> for a pixel shader without constants. Does not own or dispose the shader.
/// </summary>
public sealed class PixelShaderPostProcess(IPixelShader pixelShader) : IPostProcess
{
    public IPixelShader PixelShader { get; } = pixelShader;

    public void SetConstants(DeviceContext context) { }
}
