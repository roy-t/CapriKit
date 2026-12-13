using CapriKit.DirectX11;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Surfaces;
using Vortice.Mathematics;

namespace CapriKit.Tests.Tool;

/// <summary>
/// Owns the multisampled scene targets and the post-process pass that resolves them to the back buffer.
/// Scenes draw between <see cref="BeginScene"/> and <see cref="EndScene"/>.
/// </summary>
internal sealed class FrameRenderer : IDisposable
{
    public const int SampleCount = 8;

    private readonly Device Device;
    private readonly SwapChain SwapChain;
    private readonly PostProcessPass Pass;

    private RenderTarget color;
    private DepthStencilBuffer depth;

    public FrameRenderer(Device device, SwapChain swapChain)
    {
        Device = device;
        SwapChain = swapChain;
        Pass = new PostProcessPass(device);
        (color, depth) = CreateTargets(swapChain.Width, swapChain.Height);
    }

    /// <summary>
    /// Clears the scene targets and binds them, recreating them first if the swap chain was resized.
    /// </summary>
    public void BeginScene(DeviceContext context)
    {
        if ((color.Width != SwapChain.Width || color.Height != SwapChain.Height) && SwapChain.Width > 0 && SwapChain.Height > 0)
        {
            color.Dispose();
            depth.Dispose();
            (color, depth) = CreateTargets(SwapChain.Width, SwapChain.Height);
        }

        var clearColor = Colors.CornflowerBlue.ToLinear();
        context.Clear(color, clearColor.R, clearColor.G, clearColor.B, clearColor.A);
        context.Clear(depth, 0.0f);

        context.OM.SetRenderTarget(color, depth);
        context.RS.SetViewport(SwapChain.Viewport);
        context.RS.SetScissorRect(SwapChain.Viewport);
    }

    /// <summary>
    /// Draws the scene targets to the back buffer through <paramref name="effect"/>, or the default effect when null.
    /// Can be called again before the next <see cref="BeginScene"/> to show the same frame through another effect.
    /// </summary>
    public void EndScene(DeviceContext context, IPostProcess? effect = null)
    {
        Pass.Apply(context, color, depth, SwapChain, SwapChain.Viewport, effect);
    }

    private (RenderTarget, DepthStencilBuffer) CreateTargets(int width, int height)
    {
        return (new RenderTarget(Device, width, height, TextureFormat.R16G16B16A16_FLOAT, SampleCount),
                new DepthStencilBuffer(Device, width, height, SampleCount));
    }

    public void Dispose()
    {
        depth.Dispose();
        color.Dispose();
        Pass.Dispose();
    }
}
