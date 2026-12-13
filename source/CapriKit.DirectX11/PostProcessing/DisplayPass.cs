using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Resources;
using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.IO;
using System.Drawing;
using System.Runtime.InteropServices;

namespace CapriKit.DirectX11.PostProcessing;

/// <summary>
/// Copies the final image, linear and with 1.0 as SDR white, to the back buffer and multiplies it by a scale.
/// This is the only pass that depends on the display: use a scale of 1 for an SDR back buffer, and the SDR white level
/// in nits divided by 80 for an HDR (scRGB) back buffer.
/// </summary>
public sealed class DisplayPass : IDisposable
{
    private readonly IVertexShader VertexShader;
    private readonly IPixelShader PixelShader;
    private readonly ConstantBuffer<Constants> ConstantBuffer;

    public DisplayPass(Device device)
    {
        var fileSystem = new InMemoryFileSystem();
        VertexShader = ShaderCompiler.CompileVertexShader(fileSystem, string.Empty, device, ShaderSource, "VS", "Display.vs");
        PixelShader = ShaderCompiler.CompilePixelShader(fileSystem, string.Empty, device, ShaderSource, "PS", "Display.ps");
        ConstantBuffer = new ConstantBuffer<Constants>(device);
    }

    /// <summary>
    /// Draws <paramref name="input"/> multiplied by <paramref name="scale"/> to <paramref name="viewport"/> of
    /// <paramref name="output"/>. Leaves <paramref name="output"/> bound.
    /// For SDR use a <paramref name="scale"/> of 1.0. For HDR (scRGB) use the SDR white level in nits divided by 80, the
    /// brightness of scRGB 1.0.
    /// </summary>
    public void Apply(DeviceContext context, RenderTarget input, IRenderTargetView output, Rectangle viewport, float scale)
    {
        context.OM.SetRenderTarget(output);
        context.RS.SetViewport(viewport);
        context.RS.SetScissorRect(viewport);
        context.SetupFullScreenTriangle(VertexShader, context.RasterizerStates.CullNone, PixelShader, context.BlendStates.Opaque, context.DepthStencilStates.None);

        ConstantBuffer.Write(context, [new Constants { Scale = scale }]);
        context.PS.SetConstantBuffer(0, ConstantBuffer);
        context.PS.SetShaderResource(0, input);

        context.Draw(3);

        // Unbind the input, otherwise the debug layer reports a hazard when the next frame binds it as a target
        context.PS.SetShaderResource(0, null);
    }

    public void Dispose()
    {
        ConstantBuffer.Dispose();
        PixelShader.Dispose();
        VertexShader.Dispose();
    }

    [StructLayout(LayoutKind.Sequential, Size = 16)]
    private struct Constants
    {
        public float Scale;
    }

    private static readonly string ShaderSource = FullScreenTriangleShader.Source + """

        Texture2D<float4> Input : register(t0);

        cbuffer Constants : register(b0)
        {
            float Scale;
            float3 Padding;
        };

        float4 PS(float4 position : SV_POSITION) : SV_Target
        {
            return float4(Input.Load(int3(position.xy, 0)).rgb * Scale, 1.0f);
        }
        """;
}
