using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class VirtualFilePathTests
{
    private readonly VirtualFilePath AbsolutePath = new("/Lib/Shaders/Basic.hlsl");
    private readonly VirtualFilePath RelativePath = new("Shaders/Basic.hlsl");

    [Test]
    public async Task Constructor()
    {
        var path = new VirtualFilePath(@"\Lib\.\Shaders\..\Shaders\Basic.hlsl");
        await Assert.That(path.ToString()).IsEqualTo("/Lib/Shaders/Basic.hlsl");
    }

    [Test]
    public async Task Constructor_AboveRoot()
    {
        await Assert.That(() => new VirtualFilePath("/../Basic.hlsl")).Throws<Exception>();
    }

    [Test]
    public async Task FileName()
    {
        await Assert.That(AbsolutePath.FileName.ToString()).IsEqualTo("Basic.hlsl");
    }

    [Test]
    public async Task FileNameWithoutExtension()
    {
        await Assert.That(AbsolutePath.FileNameWithoutExtension.ToString()).IsEqualTo("Basic");
    }

    [Test]
    public async Task Extension()
    {
        await Assert.That(AbsolutePath.Extension.ToString()).IsEqualTo(".hlsl");
    }

    [Test]
    public async Task Directory()
    {
        await Assert.That(AbsolutePath.Directory).IsEqualTo(new VirtualDirectoryPath("/Lib/Shaders/"));
        await Assert.That(new VirtualFilePath("/Basic.hlsl").Directory).IsEqualTo(VirtualDirectoryPath.Root);
    }

    [Test]
    public async Task IsAbsolute()
    {
        await Assert.That(AbsolutePath.IsAbsolute).IsTrue();
        await Assert.That(RelativePath.IsAbsolute).IsFalse();
    }

    [Test]
    public async Task ToAbsolute()
    {
        var basePath = new VirtualDirectoryPath("/Lib");
        await Assert.That(RelativePath.ToAbsolute(basePath)).IsEqualTo(AbsolutePath);
    }

    [Test]
    public async Task GetPathRelativeTo()
    {
        var basePath = new VirtualDirectoryPath("/Lib");
        await Assert.That(AbsolutePath.GetPathRelativeTo(basePath)).IsEqualTo(RelativePath);

        var badBasePath = new VirtualDirectoryPath("/Other");
        await Assert.That(() => AbsolutePath.GetPathRelativeTo(badBasePath)).Throws<Exception>();
    }

    [Test]
    public async Task StartsWith()
    {
        await Assert.That(AbsolutePath.StartsWith(new VirtualDirectoryPath("/Lib"))).IsTrue();
        await Assert.That(AbsolutePath.StartsWith(new VirtualDirectoryPath("/Li"))).IsFalse();
        await Assert.That(AbsolutePath.StartsWith("/Other")).IsFalse();
    }

    [Test]
    public async Task Contains()
    {
        await Assert.That(AbsolutePath.Contains("Shaders")).IsTrue();
        await Assert.That(AbsolutePath.Contains("Textures")).IsFalse();
    }

    [Test]
    public async Task EndsWith()
    {
        await Assert.That(AbsolutePath.EndsWith(RelativePath.ToString())).IsTrue();
        await Assert.That(AbsolutePath.EndsWith("/Lib")).IsFalse();
    }

    [Test]
    public async Task Equals()
    {
        var alternativePath = new VirtualFilePath(@"\lib\shaders\BASIC.hlsl");
        var badPath = new VirtualFilePath("/Lib/Shaders/Other.hlsl");
        await Assert.That(AbsolutePath.Equals(alternativePath)).IsTrue();
        await Assert.That(AbsolutePath == alternativePath).IsTrue();
        await Assert.That(AbsolutePath.GetHashCode()).IsEqualTo(alternativePath.GetHashCode());

        await Assert.That(AbsolutePath.Equals(badPath)).IsFalse();
        await Assert.That(AbsolutePath == badPath).IsFalse();
    }
}
