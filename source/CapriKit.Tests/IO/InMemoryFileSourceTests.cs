using CapriKit.IO;
using CapriKit.IO.Watchers;

namespace CapriKit.Tests.IO;

internal class InMemoryFileSourceTests
{
    [Test]
    public async Task Exists_NonCanonicalPath()
    {
        var sut = new InMemoryFileSource();
        using (sut.CreateReadWrite(new VirtualFilePath(@"Shaders\..\file.txt"))) { }

        await Assert.That(sut.Exists(new VirtualFilePath("file.txt"))).IsTrue();
    }

    [Test]
    public async Task OpenRead_IndependentReaders()
    {
        var sut = new InMemoryFileSource();
        var file = new VirtualFilePath("file.bin");
        using (var writer = sut.CreateReadWrite(file))
        {
            writer.Write([1, 2, 3]);
        }

        using var first = sut.OpenRead(file);
        using var second = sut.OpenRead(file);
        first.ReadByte();
        first.ReadByte();

        await Assert.That(second.ReadByte()).IsEqualTo(1);
    }

    [Test]
    public async Task Watch()
    {
        var sut = new InMemoryFileSource();
        var events = new List<VirtualFileSystemEvent>();
        var watcher = sut.Watch(new VirtualDirectoryPath("Shaders"), false);
        watcher.OnFileChanged += (_, e) => events.Add(e);

        using (sut.CreateReadWrite(new VirtualFilePath("Shaders/a.hlsl"))) { }
        using (sut.CreateReadWrite(new VirtualFilePath("Shaders/Nested/b.hlsl"))) { }
        using (sut.CreateReadWrite(new VirtualFilePath("Textures/c.png"))) { }

        await Assert.That(events.Count).IsEqualTo(1);
        await Assert.That(events[0]).IsEqualTo(new VirtualFileSystemEvent(new VirtualFilePath("Shaders/a.hlsl"), FileSystemChangeKind.Created));
    }

    [Test]
    public async Task TryGetPhysicalPath()
    {
        var sut = new InMemoryFileSource();

        await Assert.That(sut.TryGetPhysicalPath(new VirtualFilePath("file.txt"), out _)).IsFalse();
    }

    [Test]
    public async Task TryGetPhysicalDirectory()
    {
        var sut = new InMemoryFileSource();

        await Assert.That(sut.TryGetPhysicalDirectory(VirtualDirectoryPath.Empty, out _)).IsFalse();
    }
}
