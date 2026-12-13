using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;

namespace CapriKit.Tests.Tool.Tests.Framework;

internal interface ITestScreen : IDisposable
{
    public string Title { get; }

    /// <summary>
    /// The effect that resolves this test's scene, null for the default. The test owns the effect it returns.
    /// </summary>
    public IPostProcess? PostProcess => null;

    public void Render(DeviceContext context, float elapsed);

    public void DrawGui() { }
}
