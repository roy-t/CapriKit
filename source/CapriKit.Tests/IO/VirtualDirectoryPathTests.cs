using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class VirtualDirectoryPathTests
{
    private readonly VirtualDirectoryPath AbsolutePath = new("/Lib/Shaders");
    private readonly VirtualDirectoryPath RelativePath = new("Shaders");

    [Test]
    public async Task Constructor()
    {
        var path = new VirtualDirectoryPath(@"\Lib\Textures\..\Shaders");
        await Assert.That(path.ToString()).IsEqualTo("/Lib/Shaders/");
    }

    [Test]
    public async Task Root()
    {
        await Assert.That(VirtualDirectoryPath.Root.ToString()).IsEqualTo("/");
    }

    [Test]
    public async Task IsAbsolute()
    {
        await Assert.That(AbsolutePath.IsAbsolute).IsTrue();
        await Assert.That(RelativePath.IsAbsolute).IsFalse();
    }

    [Test]
    public async Task Parent()
    {
        await Assert.That(AbsolutePath.Parent).IsEqualTo(new VirtualDirectoryPath("/Lib"));
        await Assert.That(VirtualDirectoryPath.Root.Parent).IsNull();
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
        await Assert.That(AbsolutePath.StartsWith(AbsolutePath)).IsTrue();
        await Assert.That(AbsolutePath.StartsWith("/Other")).IsFalse();
    }

    [Test]
    public async Task Contains()
    {
        await Assert.That(AbsolutePath.Contains("Lib")).IsTrue();
        await Assert.That(AbsolutePath.Contains("Textures")).IsFalse();
    }

    [Test]
    public async Task EndsWith()
    {
        await Assert.That(AbsolutePath.EndsWith("Shaders/")).IsTrue();
        await Assert.That(AbsolutePath.EndsWith("/Lib")).IsFalse();
    }

    [Test]
    public async Task Append()
    {
        var joinedWithSubPath = new VirtualDirectoryPath("/Lib/Shaders/Common");
        await Assert.That(AbsolutePath.Append([new VirtualDirectoryPath("Common")])).IsEqualTo(joinedWithSubPath);

        var joinedWithFileName = new VirtualFilePath("/Lib/Common.hlsli");
        await Assert.That(AbsolutePath.Append(new VirtualFilePath("../Common.hlsli"))).IsEqualTo(joinedWithFileName);
    }

    [Test]
    public async Task Equals()
    {
        var alternativePath = new VirtualDirectoryPath(@"\lib\SHADERS\");
        var badPath = new VirtualDirectoryPath("/Lib/Textures");
        await Assert.That(AbsolutePath.Equals(alternativePath)).IsTrue();
        await Assert.That(AbsolutePath == alternativePath).IsTrue();
        await Assert.That(AbsolutePath.GetHashCode()).IsEqualTo(alternativePath.GetHashCode());

        await Assert.That(AbsolutePath.Equals(badPath)).IsFalse();
        await Assert.That(AbsolutePath == badPath).IsFalse();
    }
}
