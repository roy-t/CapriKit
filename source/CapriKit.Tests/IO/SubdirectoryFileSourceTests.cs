using CapriKit.IO;
using CapriKit.IO.Watchers;

namespace CapriKit.Tests.IO;

internal class SubdirectoryFileSourceTests
{
    [Test]
    public async Task Exists()
    {
        var inner = new InMemoryFileSource();
        using (inner.CreateReadWrite("Shaders/a.hlsl")) { }
        var sut = new SubdirectoryFileSource(inner, "Shaders");

        await Assert.That(sut.Exists("a.hlsl")).IsTrue();
    }

    [Test]
    public async Task Exists_OutsideSubdirectory()
    {
        var sut = new SubdirectoryFileSource(new InMemoryFileSource(), "Shaders");

        await Assert.That(() => sut.Exists("../a.hlsl")).Throws<ForbiddenPathException>();
    }

    [Test]
    public async Task List()
    {
        var inner = new InMemoryFileSource();
        using (inner.CreateReadWrite("Shaders/a.hlsl")) { }
        var sut = new SubdirectoryFileSource(inner, "Shaders");

        await Assert.That(sut.List(VirtualDirectoryPath.Empty)).IsEquivalentTo([new VirtualFilePath("a.hlsl")]);
    }

    [Test]
    public async Task Watch()
    {
        var inner = new InMemoryFileSource();
        var sut = new SubdirectoryFileSource(inner, "Shaders");
        var events = new List<VirtualFileSystemEvent>();
        var watcher = sut.Watch(VirtualDirectoryPath.Empty, true);
        watcher.OnFileChanged += (_, e) => events.Add(e);

        using (inner.CreateReadWrite("Shaders/a.hlsl")) { }
        using (inner.CreateReadWrite("Textures/b.png")) { }

        await Assert.That(events).IsEquivalentTo([new VirtualFileSystemEvent("a.hlsl", FileSystemChangeKind.Created)]);
    }

    [Test]
    public async Task TryGetPhysicalPath()
    {
        var sut = new SubdirectoryFileSource(new PhysicalFileSource("C:/Assets"), "Shaders");

        await Assert.That(sut.TryGetPhysicalPath("a.hlsl", out var physicalPath)).IsTrue();
        await Assert.That(physicalPath).IsEqualTo(new FilePath("C:/Assets/Shaders/a.hlsl"));
    }

    [Test]
    public async Task TryGetRelativePath()
    {
        var sut = new SubdirectoryFileSource(new PhysicalFileSource("C:/Assets"), "Shaders");

        await Assert.That(sut.TryGetRelativePath("C:/Assets/Shaders/a.hlsl", out var relativePath)).IsTrue();
        await Assert.That(relativePath).IsEqualTo(new VirtualFilePath("a.hlsl"));
        await Assert.That(sut.TryGetRelativePath("C:/Assets/Textures/b.png", out _)).IsFalse();
    }
}
