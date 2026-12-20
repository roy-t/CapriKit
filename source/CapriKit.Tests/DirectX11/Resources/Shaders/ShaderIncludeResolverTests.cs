using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.IO;
using Vortice.Direct3D;

namespace CapriKit.Tests.DirectX11.Resources.Shaders;

internal class ShaderIncludeResolverTests
{
    [Test]
    public async Task Open_NestedInclude()
    {
        var source = new InMemoryFileSource();
        await WriteText(source, "Shaders/Lights/Light.hlsl", "#include \"../Common.hlsl\"");
        await WriteText(source, "Shaders/Common.hlsl", "// common");
        var fileSystem = new VirtualFileSystem.Builder().Mount("/Lib", source).Build();
        using var sut = new ShaderIncludeResolver(fileSystem, "/Lib/Shaders");

        using var light = sut.Open(IncludeType.Local, "Lights/Light.hlsl", null);
        using var common = sut.Open(IncludeType.Local, "../Common.hlsl", light);

        await Assert.That(new StreamReader(common).ReadToEnd()).IsEqualTo("// common");
    }

    [Test]
    public async Task Open_AbsoluteInclude()
    {
        var source = new InMemoryFileSource();
        await WriteText(source, "Common.hlsl", "// common");
        var fileSystem = new VirtualFileSystem.Builder().Mount("/OtherLib", source).Build();
        using var sut = new ShaderIncludeResolver(fileSystem, "/Lib/Shaders");

        using var common = sut.Open(IncludeType.Local, "/OtherLib/Common.hlsl", null);

        await Assert.That(new StreamReader(common).ReadToEnd()).IsEqualTo("// common");
    }

    private static async Task WriteText(InMemoryFileSource source, string path, string text)
    {
        using var stream = source.CreateReadWrite(path);
        using var writer = new StreamWriter(stream);
        await writer.WriteAsync(text);
    }
}
