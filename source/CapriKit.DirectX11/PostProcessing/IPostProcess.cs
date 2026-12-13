using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Resources.Shaders;

namespace CapriKit.DirectX11.PostProcessing;

/// <summary>
/// A full-screen effect that <see cref="PostProcessPass"/> runs to turn the multisampled scene into the final image.
/// </summary>
/// <remarks>
/// The pixel shader must follow this binding contract:
/// <list type="bullet">
/// <item>t0: the scene color as <c>Texture2DMS&lt;float4&gt;</c>, linear and possibly above 1.0.</item>
/// <item>t1: the scene depth as <c>Texture2DMS&lt;float&gt;</c>, reverse-Z (1 is near, 0 is far or cleared).</item>
/// <item>The signature is <c>float4 PS(float4 position : SV_POSITION) : SV_Target</c>. Read samples with
/// <c>Load(int2(position.xy), i)</c> and get the sample count with <c>GetDimensions</c>; do not hard-code it.</item>
/// <item>Output linear color where 1.0 is SDR white. Values above 1.0 are clipped on an SDR display and shown brighter
/// on an HDR display, see <see cref="DisplayPass"/>.</item>
/// <item>Constant buffers start at b0 and are bound in <see cref="SetConstants"/>. Do not use samplers.</item>
/// </list>
/// The pass binds and unbinds the render target and t0/t1 itself. The creator of an effect owns and disposes it,
/// the pass never disposes an effect.
/// </remarks>
public interface IPostProcess
{
    IPixelShader PixelShader { get; }

    /// <summary>
    /// Called by the pass after binding the inputs; bind the effect's constant buffers here.
    /// </summary>
    void SetConstants(DeviceContext context);
}
