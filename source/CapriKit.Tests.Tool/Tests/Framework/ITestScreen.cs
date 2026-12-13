using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.PostProcessing;

namespace CapriKit.Tests.Tool.Tests.Framework;

internal interface ITestScreen : IDisposable
{
    public string Title { get; }

    public IPostProcess? PostProcess => null;

    public void Render(DeviceContext context, float elapsed);

    public void DrawGui() { }
}
