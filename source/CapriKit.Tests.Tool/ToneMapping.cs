using CapriKit.AssetLibrary.Shaders;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Shaders;

namespace CapriKit.Tests.Tool;

/// <summary>
/// The tone-mapping curves of ToneMapShader.hlsl, the values must match its <c>Method</c> constant.
/// </summary>
internal enum ToneMapMethod : uint
{
    Off = 0,
    Reinhard = 1,

    /// <summary>
    /// Always maps to SDR, even on an HDR display.
    /// </summary>
    Aces = 2
}

/// <summary>
/// Maps linear colors above 1.0 into the range the display can show, per MSAA sample. Does not own the shader.
/// </summary>
internal sealed class ToneMapping : IPostProcess, IDisposable
{
    private readonly DisplaySettings DisplaySettings;
    private readonly ConstantBuffer<ToneMapShader.Constants> ConstantBuffer;

    public ToneMapping(Device device, IPixelShader shader, DisplaySettings displaySettings)
    {
        PixelShader = shader;
        DisplaySettings = displaySettings;
        ConstantBuffer = new ConstantBuffer<ToneMapShader.Constants>(device);
    }

    public IPixelShader PixelShader { get; }

    public ToneMapMethod Method { get; set; } = ToneMapMethod.Reinhard;

    public void SetConstants(DeviceContext context)
    {
        ConstantBuffer.Write(context, [new ToneMapShader.Constants { Method = (uint)Method, Headroom = DisplaySettings.Headroom }]);
        context.PS.SetConstantBuffer(ToneMapShader.ConstantsRegister, ConstantBuffer);
    }

    public void Dispose()
    {
        ConstantBuffer.Dispose();
    }
}
