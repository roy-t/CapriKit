using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.Resources;
using CapriKit.Win32;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CapriKit.DirectX11;

/// <summary>
/// The monitor that shows the window and its HDR capabilities, all brightness values are in nits.
/// </summary>
/// <param name="Monitor">The monitor handle, as returned by <see cref="DisplayConfiguration.GetMonitor"/>.</param>
/// <param name="MaxLuminance">The peak brightness the monitor reports, often only reachable in a small area.</param>
/// <param name="SupportsHdr">True when HDR is turned on for this monitor in Windows.</param>
/// <param name="SdrWhiteLevel">The brightness Windows uses for SDR white on this monitor while in HDR mode.</param>
public sealed record DisplayOutput(nint Monitor, bool SupportsHdr, float MaxLuminance, float SdrWhiteLevel);

public sealed class SwapChain : IRenderTargetView, IDisposable
{
    // In SDR the RTV has an SRGB format while the back buffer does not, so writes are gamma corrected.
    // See: https://docs.microsoft.com/en-us/windows/win32/direct3ddxgi/converting-data-color-space
    // In HDR the back buffer holds linear scRGB, where 1.0 is 80 nits.
    private const Format SdrBackBufferFormat = Format.R8G8B8A8_UNorm;
    private const Format SdrRenderTargetViewFormat = Format.R8G8B8A8_UNorm_SRgb;
    private const Format HdrFormat = Format.R16G16B16A16_Float;

    internal readonly IDXGISwapChain IDXGISwapChain;
    internal ID3D11RenderTargetView BackBufferView;

    private readonly Device Device;
    private readonly Win32Window Window;
    private IDXGIFactory1 Factory;

    public SwapChain(Device device, Win32Window window)
    {
        Device = device;
        Window = window;
        Viewport = new Rectangle(0, 0, window.Width, window.Height);

        AllowTearing = SupportsTearingDuringPresent(device.ID3D11Device);
        var swapChainDescription = CreateSwapChainDescription(window.Width, window.Height, AllowTearing, IsHdr);
        IDXGISwapChain = CreateSwapChain(device.ID3D11Device, swapChainDescription, window.Handle);

        CreateBackBuffer(device);

        Factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        Output = ReadOutput(Factory, DisplayConfiguration.GetMonitor(window.Handle));
    }

    ID3D11RenderTargetView IRenderTargetView.ID3D11RenderTargetView => BackBufferView;

    public Rectangle Viewport { get; private set; }
    public int Width => Viewport.Width;
    public int Height => Viewport.Height;
    public bool VSync { get; set; } = true;
    public bool AllowTearing { get; private set; }

    public float AspectRatio => Width / (float)Height;

    /// <summary>
    /// The monitor that showed the window during the last <see cref="RefreshOutput"/>.
    /// </summary>
    public DisplayOutput Output { get; private set; }

    /// <summary>
    /// True when the back buffer holds linear scRGB (1.0 is 80 nits), false when it is SDR and encodes linear values
    /// written to it as sRGB.
    /// </summary>
    public bool IsHdr { get; private set; }

    /// <summary>
    /// Updates <see cref="Output"/> when the window moved to another monitor or the display configuration changed,
    /// for example because HDR was turned on or off in Windows. Cheap enough to call every frame.
    /// </summary>
    /// <returns>True when <see cref="Output"/> was updated.</returns>
    public bool RefreshOutput()
    {
        var monitor = DisplayConfiguration.GetMonitor(Window.Handle);
        if (Factory.IsCurrent && monitor == Output.Monitor)
        {
            return false;
        }

        // A factory that is no longer current reports outdated output information
        Factory.Dispose();
        Factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        Output = ReadOutput(Factory, monitor);
        return true;
    }

    /// <summary>
    /// Switches the back buffer between SDR and HDR. Only call this between frames, while the back buffer is not bound.
    /// </summary>
    public void SetHdr(bool hdr)
    {
        if (hdr == IsHdr)
        {
            return;
        }

        IsHdr = hdr;
        RecreateBuffers(Width, Height);
    }

    public void Resize(Device device, int width, int height)
    {
        Viewport = new Rectangle(0, 0, width, height);
        RecreateBuffers(width, height);
    }

    public void Present()
    {
        if (!VSync && AllowTearing)
        {
            IDXGISwapChain.Present(0, PresentFlags.AllowTearing);
        }
        else
        {
            IDXGISwapChain.Present(1, PresentFlags.None);
        }

        Device.LogMessages();
    }

    /// <summary>
    /// Copies the back buffer to CPU memory as tightly packed, sRGB encoded, RGBA8 pixels.
    /// Call after rendering and before <see cref="Present"/>. Not available in HDR mode.
    /// </summary>
    public byte[] ReadBackBuffer(ImmediateDeviceContext context)
    {
        if (IsHdr)
        {
            throw new InvalidOperationException("The back buffer can only be read in SDR mode");
        }

        using var backBuffer = IDXGISwapChain.GetBuffer<ID3D11Texture2D>(0);
        using var staging = new StagingBuffer2D<uint>(Device, backBuffer.Description);
        var pixels = staging.CopySurfaceDataToSpan(context.ID3D11DeviceContext, backBuffer);
        return MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
    }

    private void RecreateBuffers(int width, int height)
    {
        BackBufferView.Dispose();

        var swapChainDescription = CreateSwapChainDescription(width, height, AllowTearing, IsHdr);
        var result = IDXGISwapChain.ResizeBuffers(swapChainDescription.BufferCount,
            swapChainDescription.Width,
            swapChainDescription.Height,
            swapChainDescription.Format,
            swapChainDescription.Flags);

        result.CheckError();

        using var swapChain3 = IDXGISwapChain.QueryInterface<IDXGISwapChain3>();
        swapChain3.SetColorSpace1(IsHdr ? ColorSpaceType.RgbFullG10NoneP709 : ColorSpaceType.RgbFullG22NoneP709);

        CreateBackBuffer(Device);
    }

    [MemberNotNull(nameof(BackBufferView))]
    private void CreateBackBuffer(Device device)
    {
        using var backBuffer = IDXGISwapChain.GetBuffer<ID3D11Texture2D1>(0);
        var format = IsHdr ? HdrFormat : SdrRenderTargetViewFormat;
        var view = new RenderTargetViewDescription(backBuffer, RenderTargetViewDimension.Texture2D, format);
        BackBufferView = device.ID3D11Device.CreateRenderTargetView(backBuffer, view);
        BackBufferView.DebugName = DebugName.For(BackBufferView);
    }

    private static DisplayOutput ReadOutput(IDXGIFactory1 factory, nint monitor)
    {
        var sdrWhiteLevel = DisplayConfiguration.GetSdrWhiteLevel(monitor);
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
        {
            using (adapter)
            {
                for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
                {
                    using (output)
                    {
                        using var output6 = output.QueryInterface<IDXGIOutput6>();
                        var description = output6.Description1;
                        if (description.Monitor == monitor)
                        {
                            var supportsHdr = description.ColorSpace == ColorSpaceType.RgbFullG2084NoneP2020;
                            return new DisplayOutput(monitor, supportsHdr, description.MaxLuminance, sdrWhiteLevel);
                        }
                    }
                }
            }
        }

        return new DisplayOutput(monitor, false, sdrWhiteLevel, sdrWhiteLevel);
    }

    private static IDXGISwapChain1 CreateSwapChain(ID3D11Device device, SwapChainDescription1 description, nint windowHandle)
    {
        using var dxgiDevice = device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetParent<IDXGIAdapter>();
        using var factory = adapter.GetParent<IDXGIFactory2>();

        var swapChain = factory.CreateSwapChainForHwnd(device, windowHandle, description);
        factory.MakeWindowAssociation(windowHandle, WindowAssociationFlags.IgnoreAltEnter);

        return swapChain;
    }

    private static SwapChainDescription1 CreateSwapChainDescription(int width, int height, bool allowTearing, bool hdr)
    {
        return new SwapChainDescription1()
        {
            AlphaMode = AlphaMode.Unspecified,
            BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput,
            Flags = allowTearing ? SwapChainFlags.AllowTearing : SwapChainFlags.None,
            Format = hdr ? HdrFormat : SdrBackBufferFormat,
            Height = (uint)height,
            SampleDescription = new SampleDescription(1, 0),
            Scaling = Scaling.None,
            Stereo = false,
            SwapEffect = SwapEffect.FlipDiscard, // for v-sync off and GSync support
            Width = (uint)width,
        };
    }

    private static bool SupportsTearingDuringPresent(ID3D11Device device)
    {
        // Tearing support requires DXGI 1.5 which was added in Windows 10 Anniversary edition
        using var dxgiDevice = device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetParent<IDXGIAdapter>();
        using var factory5 = adapter.GetParent<IDXGIFactory5>();
        return factory5 != null && factory5.PresentAllowTearing;
    }

    public void Dispose()
    {
        Factory.Dispose();
        BackBufferView.Dispose();
        IDXGISwapChain.Dispose();
    }
}
