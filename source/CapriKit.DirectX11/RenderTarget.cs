using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.Resources;
using CapriKit.DirectX11.Resources.Surfaces;
using CapriKit.DirectX11.Resources.Views;
using System.Runtime.CompilerServices;
using Vortice.Direct3D11;

namespace CapriKit.DirectX11;

public sealed class RenderTarget : IRenderTargetView, IShaderResourceView
{
    private readonly ID3D11Texture2D Texture;
    private readonly ID3D11RenderTargetView RenderTargetView;
    private readonly ID3D11ShaderResourceView ShaderResourceView;

    public RenderTarget(Device device, int width, int height, TextureFormat format, int sampleCount = 1,
        [CallerMemberName] string? caller = null, [CallerFilePath] string? callerFile = null, [CallerLineNumber] int callerLine = 0)
    {
        if (device.ID3D11Device.CheckMultisampleQualityLevels(format.InternalFormat, (uint)sampleCount) == 0)
        {
            throw new Exception($"Device does not support MSAAx{sampleCount} for {format}");
        }


        var description = new Texture2DDescription(format.InternalFormat, (uint)width, (uint)height, 1u, 1u,
            BindFlags.RenderTarget | BindFlags.ShaderResource, sampleCount: (uint)sampleCount, sampleQuality: 0u);

        Texture = device.ID3D11Device.CreateTexture2D(description);
        Texture.DebugName = DebugName.For(Texture, caller: caller, callerFile: callerFile, callerLine: callerLine);

        RenderTargetView = device.ID3D11Device.CreateRenderTargetView(Texture);
        RenderTargetView.DebugName = DebugName.For(RenderTargetView, caller: caller, callerFile: callerFile, callerLine: callerLine);

        ShaderResourceView = device.ID3D11Device.CreateShaderResourceView(Texture);
        ShaderResourceView.DebugName = DebugName.For(ShaderResourceView, caller: caller, callerFile: callerFile, callerLine: callerLine);

        Width = width;
        Height = height;
        SampleCount = sampleCount;
    }

    public int Width { get; }
    public int Height { get; }
    public int SampleCount { get; }

    internal ID3D11Texture2D ID3D11Texture2D => Texture;

    ID3D11ShaderResourceView IShaderResourceView.ID3D11ShaderResourceView => ShaderResourceView;

    ID3D11RenderTargetView IRenderTargetView.ID3D11RenderTargetView => RenderTargetView;

    public void Dispose()
    {
        ShaderResourceView.Dispose();
        RenderTargetView.Dispose();
        Texture.Dispose();
    }
}
