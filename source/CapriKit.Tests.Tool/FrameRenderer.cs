using CapriKit.DirectX11;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Surfaces;
using Vortice.Mathematics;

namespace CapriKit.Tests.Tool;

/// <summary>
/// Owns the multisampled scene targets, the display target and the passes between them and the back buffer.
/// Scenes draw between <see cref="BeginScene"/> and <see cref="EndScene"/>, overlays such as the GUI draw between
/// <see cref="EndScene"/> and <see cref="Display"/>.
/// </summary>
internal sealed class FrameRenderer : IDisposable
{
    public const int SampleCount = 8;

    private readonly Device Device;
    private readonly SwapChain SwapChain;
    private readonly DisplaySettings DisplaySettings;
    private readonly PostProcessPass Pass;
    private readonly DisplayPass DisplayPass;

    private RenderTarget color;
    private DepthStencilBuffer depth;
    private RenderTarget display;

    public FrameRenderer(Device device, SwapChain swapChain, DisplaySettings displaySettings)
    {
        Device = device;
        SwapChain = swapChain;
        DisplaySettings = displaySettings;
        Pass = new PostProcessPass(device);
        DisplayPass = new DisplayPass(device);
        (color, depth, display) = CreateTargets(swapChain.Width, swapChain.Height);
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
            display.Dispose();
            (color, depth, display) = CreateTargets(SwapChain.Width, SwapChain.Height);
        }

        var clearColor = Colors.CornflowerBlue.ToLinear();
        context.Clear(color, clearColor.R, clearColor.G, clearColor.B, clearColor.A);
        context.Clear(depth, 0.0f);

        context.OM.SetRenderTarget(color, depth);
        context.RS.SetViewport(SwapChain.Viewport);
        context.RS.SetScissorRect(SwapChain.Viewport);
    }

    /// <summary>
    /// Draws the scene targets to the display target through <paramref name="effect"/>, or the default effect when
    /// null, and leaves the display target bound. Can be called again before the next <see cref="BeginScene"/> to show
    /// the same frame through another effect.
    /// </summary>
    public void EndScene(DeviceContext context, IPostProcess? effect = null)
    {
        Pass.Apply(context, color, depth, display, SwapChain.Viewport, effect);
    }

    /// <summary>
    /// Copies the display target to the back buffer, converting it for an SDR or HDR display.
    /// </summary>
    public void Display(DeviceContext context)
    {
        DisplayPass.Apply(context, display, SwapChain, SwapChain.Viewport, DisplaySettings.OutputScale);
    }

    private (RenderTarget, DepthStencilBuffer, RenderTarget) CreateTargets(int width, int height)
    {
        return (new RenderTarget(Device, width, height, TextureFormat.R16G16B16A16_FLOAT, SampleCount),
                new DepthStencilBuffer(Device, width, height, SampleCount),
                new RenderTarget(Device, width, height, TextureFormat.R16G16B16A16_FLOAT));
    }

    public void Dispose()
    {
        display.Dispose();
        depth.Dispose();
        color.Dispose();
        DisplayPass.Dispose();
        Pass.Dispose();
    }
}
