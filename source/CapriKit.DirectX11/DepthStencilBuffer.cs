using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.Resources;
using CapriKit.DirectX11.Resources.Views;
using System.Runtime.CompilerServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CapriKit.DirectX11;

public sealed class DepthStencilBuffer : IDepthStencilView, IShaderResourceView
{
    // The texture is typeless so it can be viewed both as depth (D32) and as a shader resource (R32)
    private static readonly Format TextureFormat = Format.R32_Typeless;
    private static readonly Format DepthStencilFormat = Format.D32_Float;
    private static readonly Format ShaderResourceFormat = Format.R32_Float;

    private readonly ID3D11Texture2D Texture;
    private readonly ID3D11DepthStencilView View;
    private readonly ID3D11ShaderResourceView ShaderResourceView;

    public DepthStencilBuffer(Device device, int width, int height, int sampleCount = 1,
        [CallerMemberName] string? caller = null, [CallerFilePath] string? callerFile = null, [CallerLineNumber] int callerLine = 0)
    {
        if (device.ID3D11Device.CheckMultisampleQualityLevels(DepthStencilFormat, (uint)sampleCount) == 0)
        {
            throw new Exception($"Device does not support MSAAx{sampleCount} for {DepthStencilFormat}");
        }

        var textureDescription = new Texture2DDescription(TextureFormat, (uint)width, (uint)height, 1u, 1u,
            BindFlags.DepthStencil | BindFlags.ShaderResource, sampleCount: (uint)sampleCount, sampleQuality: 0u);
        Texture = device.ID3D11Device.CreateTexture2D(in textureDescription);
        Texture.DebugName = DebugName.For(Texture, caller: caller, callerFile: callerFile, callerLine: callerLine);

        var isMultisampled = sampleCount > 1;
        var viewDescription = new DepthStencilViewDescription(
            isMultisampled ? DepthStencilViewDimension.Texture2DMultisampled : DepthStencilViewDimension.Texture2D,
            DepthStencilFormat);
        View = device.ID3D11Device.CreateDepthStencilView(Texture, viewDescription);
        View.DebugName = DebugName.For(View, caller: caller, callerFile: callerFile, callerLine: callerLine);

        var shaderResourceDescription = new ShaderResourceViewDescription(
            isMultisampled ? ShaderResourceViewDimension.Texture2DMultisampled : ShaderResourceViewDimension.Texture2D,
            ShaderResourceFormat, mostDetailedMip: 0, mipLevels: 1);
        ShaderResourceView = device.ID3D11Device.CreateShaderResourceView(Texture, shaderResourceDescription);
        ShaderResourceView.DebugName = DebugName.For(ShaderResourceView, caller: caller, callerFile: callerFile, callerLine: callerLine);
    }

    ID3D11DepthStencilView IDepthStencilView.ID3D11DepthStencilView => View;

    ID3D11ShaderResourceView IShaderResourceView.ID3D11ShaderResourceView => ShaderResourceView;

    public void Dispose()
    {
        ShaderResourceView.Dispose();
        View.Dispose();
        Texture.Dispose();
    }
}
