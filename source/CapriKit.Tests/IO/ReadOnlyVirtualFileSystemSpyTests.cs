using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class ReadOnlyVirtualFileSystemSpyTests
{
    [Test]
    public async Task OpenedFiles()
    {
        var fileSystem = new VirtualFileSystem.Builder()
            .Mount("/Lib", new InMemoryFileSource())
            .Build();
        fileSystem.CreateReadWrite("/Lib/a.txt").Dispose();
        fileSystem.CreateReadWrite("/Lib/b.txt").Dispose();

        var sut = ((IReadOnlyVirtualFileSystem)fileSystem).SpyOn();

        sut.OpenRead("Lib/a.txt").Dispose();

        await Assert.That(sut.OpenedFiles).IsEquivalentTo([new VirtualFilePath("/Lib/a.txt")]);
    }

    [Test]
    public async Task OpenedFiles_TryGetPhysicalPath()
    {
        var fileSystem = new VirtualFileSystem.Builder()
            .Mount("/Lib", new PhysicalFileSource("C:/Assets"))
            .Build();

        var sut = ((IReadOnlyVirtualFileSystem)fileSystem).SpyOn();

        sut.TryGetPhysicalPath("/Lib/a.blend", out _);

        await Assert.That(sut.OpenedFiles).IsEquivalentTo([new VirtualFilePath("/Lib/a.blend")]);
    }
}
