using CapriKit.DirectX11;
using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.DirectX11.Resources.Surfaces;
using CapriKit.IO;
using Microsoft.Extensions.Logging.Abstractions;
using System.Drawing;

namespace CapriKit.Tests.DirectX11.PostProcessing;

[NotInParallel("DirectX")]
internal class PostProcessPassTests
{
    private const int Size = 16;
    private const int SampleCount = 8;

    [Test]
    public async Task Apply()
    {
        using var device = new Device(NullLoggerFactory.Instance);
        var context = device.ImmediateDeviceContext;
        using var color = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT, SampleCount);
        using var depth = new DepthStencilBuffer(device, Size, Size, SampleCount);
        using var output = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT);
        using var pass = new PostProcessPass(device);

        // A value above 1.0 shows the scene color is not clamped on its way through the pass
        context.Clear(color, 0.25f, 0.5f, 2.0f, 1.0f);

        pass.Apply(context, color, depth, output, new Rectangle(0, 0, Size, Size));
        device.LogMessages();

        var pixels = ReadBack(device, context, output);
        var expected = new HalfColor((Half)0.25f, (Half)0.5f, (Half)2.0f, (Half)1.0f);
        await Assert.That(pixels.All(pixel => pixel == expected)).IsTrue();
    }

    [Test]
    public async Task Apply_ReadsDepth()
    {
        using var device = new Device(NullLoggerFactory.Instance);
        var context = device.ImmediateDeviceContext;
        using var color = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT, SampleCount);
        using var depth = new DepthStencilBuffer(device, Size, Size, SampleCount);
        using var output = new RenderTarget(device, Size, Size, TextureFormat.R16G16B16A16_FLOAT);
        using var pass = new PostProcessPass(device);
        using var shader = ShaderCompiler.CompilePixelShader(VirtualFileSystem.Empty, VirtualDirectoryPath.Root, device, DepthToRedShader, "PS", "DepthToRed.ps");
        var effect = new PixelShaderPostProcess(shader);

        context.Clear(depth, 0.5f);

        pass.Apply(context, color, depth, output, new Rectangle(0, 0, Size, Size), effect);
        device.LogMessages();

        var pixels = ReadBack(device, context, output);
        var expected = new HalfColor((Half)0.5f, (Half)0.0f, (Half)0.0f, (Half)1.0f);
        await Assert.That(pixels.All(pixel => pixel == expected)).IsTrue();
    }

    private static HalfColor[] ReadBack(Device device, DeviceContext context, RenderTarget target)
    {
        using var staging = new StagingBuffer2D<HalfColor>(device, target.ID3D11Texture2D.Description);
        return staging.CopySurfaceDataToSpan(context.ID3D11DeviceContext, target.ID3D11Texture2D);
    }

    // One R16G16B16A16_FLOAT pixel, StagingBuffer2D reads one T per pixel
    private readonly record struct HalfColor(Half R, Half G, Half B, Half A);

    private const string DepthToRedShader = """
        Texture2DMS<float> SceneDepth : register(t1);

        float4 PS(float4 position : SV_POSITION) : SV_Target
        {
            uint width, height, sampleCount;
            SceneDepth.GetDimensions(width, height, sampleCount);

            float sum = 0.0f;
            for (uint i = 0; i < sampleCount; i++)
            {
                sum += SceneDepth.Load(int2(position.xy), i);
            }

            return float4(sum / sampleCount, 0.0f, 0.0f, 1.0f);
        }
        """;
}
