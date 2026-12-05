using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.Resources;
using System.Runtime.CompilerServices;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CapriKit.DirectX11;

public sealed class DepthStencilBuffer : IDepthStencilView
{
    private static Format DepthStencilFormat = Format.D32_Float;

    private readonly ID3D11Texture2D Texture;
    private readonly ID3D11DepthStencilView View;
    private readonly Device Device;

    public DepthStencilBuffer(Device device, int width, int height, int sampleCount = 1,
        [CallerMemberName] string? caller = null, [CallerFilePath] string? callerFile = null, [CallerLineNumber] int callerLine = 0)
    {
        if (device.ID3D11Device.CheckMultisampleQualityLevels(DepthStencilFormat, (uint)sampleCount) == 0)
        {
            throw new Exception($"Device does not support MSAAx{sampleCount} for {DepthStencilFormat}");
        }

        Device = device;
        var textureDescription = new Texture2DDescription(DepthStencilFormat, (uint)width, (uint)height, 1u, 1u,
            BindFlags.DepthStencil, sampleCount: (uint)sampleCount, sampleQuality: 0u);
        Texture = device.ID3D11Device.CreateTexture2D(in textureDescription);
        Texture.DebugName = DebugName.For(Texture, caller: caller, callerFile: callerFile, callerLine: callerLine);

        View = device.ID3D11Device.CreateDepthStencilView(Texture);
        View.DebugName = DebugName.For(View, caller: caller, callerFile: callerFile, callerLine: callerLine);
    }

    /// <summary>
    /// Copies the depth buffer to CPU memory.
    /// </summary>
    public float[] ReadDepth(ImmediateDeviceContext context)
    {
        using var staging = new StagingBuffer2D<float>(Device, Texture.Description);
        return staging.CopySurfaceDataToSpan(context.ID3D11DeviceContext, Texture);
    }

    ID3D11DepthStencilView IDepthStencilView.ID3D11DepthStencilView => View;

    public void Dispose()
    {
        View.Dispose();
        Texture.Dispose();
    }
}
