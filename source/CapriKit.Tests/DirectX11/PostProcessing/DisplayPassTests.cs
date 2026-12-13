using CapriKit.DirectX11;
using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Surfaces;
using Microsoft.Extensions.Logging.Abstractions;
using System.Drawing;

namespace CapriKit.Tests.DirectX11.PostProcessing;

[NotInParallel("DirectX")]
internal class DisplayPassTests
{
    private const int Size = 16;

    [Test]
    public async Task Apply()
    {
        using var device = new Device(NullLoggerFactory.Instance);
        var context = device.ImmediateDeviceContext;
        using var input = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT);
        using var output = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT);
        using var pass = new DisplayPass(device);

        context.Clear(input, 0.25f, 0.5f, 2.0f, 0.0f);

        pass.Apply(context, input, output, new Rectangle(0, 0, Size, Size), scale: 2.0f);
        device.LogMessages();

        using var staging = new StagingBuffer2D<HalfColor>(device, output.ID3D11Texture2D.Description);
        var pixels = staging.CopySurfaceDataToSpan(context.ID3D11DeviceContext, output.ID3D11Texture2D);
        var expected = new HalfColor((Half)0.5f, (Half)1.0f, (Half)4.0f, (Half)1.0f);
        await Assert.That(pixels[0]).IsEqualTo(expected);
        await Assert.That(pixels.Distinct().Count()).IsEqualTo(1);
    }

    // One R16G16B16A16_FLOAT pixel, StagingBuffer2D reads one T per pixel
    private readonly record struct HalfColor(Half R, Half G, Half B, Half A);
}
