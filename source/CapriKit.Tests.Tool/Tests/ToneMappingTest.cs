using CapriKit.AssetLibrary.Shaders;
using CapriKit.AssetPipeline;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Buffers;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.DirectX11.Resources;
using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.Tests.Tool.Tests.Framework;
using ImGuiNET;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using static CapriKit.AssetLibrary.Shaders.BasicShader;

namespace CapriKit.Tests.Tool.Tests;

internal sealed record ToneMappingTestBundle(IVertexShader VertexShader, IPixelShader PixelShader, IPixelShader ToneMapPixelShader);

/// <summary>
/// Draws white, red, green and blue bands that run from linear 0 to 8 and resolves them with <see cref="ToneMapping"/>.
/// </summary>
internal sealed class ToneMappingTest : ITestScreen
{
    // BasicShader converts vertex colors with pow(c, 2.2), so 8^(1/2.2) becomes linear 8
    private static readonly float MaxColor = MathF.Pow(8.0f, 1.0f / 2.2f);

    public static Func<AssetManager, AssetBundle<ToneMappingTestBundle>> CreateBundleFactory()
    {
        return assetManager =>
        {
            var builder = new AssetBundleBuilder<ToneMappingTestBundle>(assetManager);
            var vs = builder.Request<IVertexShader>(new AssetId(BasicShader.Path, BasicShader.Vs));
            var ps = builder.Request<IPixelShader>(new AssetId(BasicShader.Path, BasicShader.Ps));
            var toneMap = builder.Request<IPixelShader>(new AssetId(ToneMapShader.Path, ToneMapShader.Ps));
            return builder.Build(r => new ToneMappingTestBundle(r.Get(vs), r.Get(ps), r.Get(toneMap)));
        };
    }

    private readonly IVertexShader VertexShader;
    private readonly IPixelShader PixelShader;
    private readonly IInputLayout InputLayout;
    private readonly VertexBuffer<VsInput> VertexBuffer;
    private readonly IndexBuffer<ushort> IndexBuffer;
    private readonly ConstantBuffer<Constants> ConstantBuffer;
    private readonly ToneMapping ToneMapping;

    private readonly VsInput[] Vertices;
    private readonly ushort[] Indices;
    private bool isDirty;

    public ToneMappingTest(Device device, [FromKeyedServices(nameof(ToneMappingTest))] ToneMappingTestBundle bundle)
    {
        VertexShader = bundle.VertexShader;
        PixelShader = bundle.PixelShader;
        InputLayout = VertexShader.CreateInputLayout(device, VsInputElementDescription);
        VertexBuffer = new VertexBuffer<VsInput>(device);
        IndexBuffer = IndexBuffers.CreateU16(device);
        ConstantBuffer = new ConstantBuffer<Constants>(device);
        ToneMapping = new ToneMapping(device, bundle.ToneMapPixelShader);

        Vector4[] colors = [new(1, 1, 1, 0), new(1, 0, 0, 0), new(0, 1, 0, 0), new(0, 0, 1, 0)];
        Vertices = new VsInput[colors.Length * 4];
        Indices = new ushort[colors.Length * 6];
        for (var i = 0; i < colors.Length; i++)
        {
            var top = 0.8f - (i * 0.4f);
            var bottom = top - 0.3f;
            var black = new Vector4(0, 0, 0, 1);
            var bright = (colors[i] * MaxColor) + new Vector4(0, 0, 0, 1);

            var v = i * 4;
            Vertices[v + 0] = new VsInput() { Position = new Vector2(-0.9f, top), Color = black };
            Vertices[v + 1] = new VsInput() { Position = new Vector2(0.9f, top), Color = bright };
            Vertices[v + 2] = new VsInput() { Position = new Vector2(-0.9f, bottom), Color = black };
            Vertices[v + 3] = new VsInput() { Position = new Vector2(0.9f, bottom), Color = bright };

            ushort[] quad = [(ushort)v, (ushort)(v + 1), (ushort)(v + 2), (ushort)(v + 2), (ushort)(v + 1), (ushort)(v + 3)];
            quad.CopyTo(Indices, i * 6);
        }

        isDirty = true;
    }

    public string Title => "Tone Mapping";

    public IPostProcess? PostProcess => ToneMapping;

    public void Render(DeviceContext context, float _)
    {
        UploadData(context);
        context.Setup(InputLayout, PrimitiveTopology.TriangleList, VertexShader, context.RasterizerStates.CullNone, PixelShader, context.BlendStates.Opaque, context.DepthStencilStates.None);
        context.IA.SetVertexBuffer(VertexBuffer);
        context.IA.SetIndexBuffer(IndexBuffer);
        context.VS.SetConstantBuffer(BasicShader.ConstantsRegister, ConstantBuffer);

        context.DrawIndexed((uint)Indices.Length);

        // Robot mode never creates an ImGui context
        if (ImGui.GetCurrentContext() != IntPtr.Zero)
        {
            UpdateGui();
        }
    }

    private void UpdateGui()
    {
        if (ImGui.Begin("Tone Mapping"))
        {
            var method = (int)ToneMapping.Method;
            ImGui.RadioButton("Off", ref method, (int)ToneMapMethod.Off);
            ImGui.RadioButton("Reinhard", ref method, (int)ToneMapMethod.Reinhard);
            ImGui.RadioButton("ACES", ref method, (int)ToneMapMethod.Aces);
            ToneMapping.Method = (ToneMapMethod)method;
        }
        ImGui.End();
    }

    private void UploadData(DeviceContext context)
    {
        if (isDirty)
        {
            VertexBuffer.Write(context, Vertices);
            IndexBuffer.Write(context, Indices);
            ConstantBuffer.Write(context, [new Constants() { ProjectionMatrix = Matrix4x4.Identity }]);

            isDirty = false;
        }
    }

    public void Dispose()
    {
        ToneMapping.Dispose();
        ConstantBuffer.Dispose();
        IndexBuffer.Dispose();
        VertexBuffer.Dispose();
        InputLayout.Dispose();
    }
}
