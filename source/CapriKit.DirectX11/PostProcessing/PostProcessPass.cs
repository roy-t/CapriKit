using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Resources;
using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.IO;
using System.Drawing;

namespace CapriKit.DirectX11.PostProcessing;

/// <summary>
/// Draws a full-screen triangle that reads a multisampled <see cref="RenderTarget"/> and <see cref="DepthStencilBuffer"/>
/// through an <see cref="IPostProcess"/> and writes one color per pixel to any render target, such as the back buffer.
/// </summary>
public sealed class PostProcessPass : IDisposable
{
    private readonly IVertexShader VertexShader;
    private readonly IPixelShader DefaultPixelShader;

    public PostProcessPass(Device device)
    {
        var fileSystem = new InMemoryFileSystem();
        VertexShader = ShaderCompiler.CompileVertexShader(fileSystem, string.Empty, device, ShaderSource, "VS", "PostProcess.vs");
        DefaultPixelShader = ShaderCompiler.CompilePixelShader(fileSystem, string.Empty, device, ShaderSource, "PS", "PostProcess.ps");
        Default = new PixelShaderPostProcess(DefaultPixelShader);
    }

    /// <summary>
    /// Averages the samples of each pixel, without any other change.
    /// </summary>
    public IPostProcess Default { get; }

    /// <summary>
    /// Runs <paramref name="effect"/>, or <see cref="Default"/> when null, over <paramref name="viewport"/> of <paramref name="output"/>.
    /// Leaves <paramref name="output"/> bound without a depth buffer.
    /// </summary>
    public void Apply(DeviceContext context, RenderTarget color, DepthStencilBuffer depth, IRenderTargetView output, Rectangle viewport, IPostProcess? effect = null)
    {
        var active = effect ?? Default;

        // Binding the output without depth makes sure depth is not bound as a target while it is read as t1
        context.OM.SetRenderTarget(output);
        context.RS.SetViewport(viewport);
        context.RS.SetScissorRect(viewport);
        context.SetupFullScreenTriangle(VertexShader, context.RasterizerStates.CullNone, active.PixelShader, context.BlendStates.Opaque, context.DepthStencilStates.None);

        context.PS.SetShaderResource(0, color);
        context.PS.SetShaderResource(1, depth);
        active.SetConstants(context);

        context.Draw(3);

        // Unbind the inputs, otherwise the debug layer reports a hazard when the next frame binds them as targets
        context.PS.SetShaderResource(0, null);
        context.PS.SetShaderResource(1, null);
    }

    public void Dispose()
    {
        DefaultPixelShader.Dispose();
        VertexShader.Dispose();
    }

    internal const string FullScreenTriangleSource = """
        float4 VS(uint id : SV_VertexID) : SV_POSITION
        {
            // Vertices (-1, 1), (3, 1) and (-1, -3) form one triangle that covers the whole viewport
            float2 uv = float2((id << 1) & 2, id & 2);
            return float4(uv.x * 2.0f - 1.0f, 1.0f - uv.y * 2.0f, 0.0f, 1.0f);
        }
        """;

    private static readonly string ShaderSource = FullScreenTriangleSource + """

        Texture2DMS<float4> SceneColor : register(t0);

        float4 PS(float4 position : SV_POSITION) : SV_Target
        {
            uint width, height, sampleCount;
            SceneColor.GetDimensions(width, height, sampleCount);

            float4 sum = float4(0.0f, 0.0f, 0.0f, 0.0f);
            for (uint i = 0; i < sampleCount; i++)
            {
                sum += SceneColor.Load(int2(position.xy), i);
            }

            return sum / sampleCount;
        }
        """;
}
