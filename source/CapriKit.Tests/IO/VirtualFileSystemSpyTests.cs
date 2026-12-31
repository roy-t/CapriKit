using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class VirtualFileSystemSpyTests
{
    [Test]
    public async Task OpenedFiles()
    {
        var fileSystem = new VirtualFileSystem.Builder()
            .Mount("/Lib", new InMemoryFileSource())
            .Build();
        fileSystem.CreateReadWrite("/Lib/a.txt").Dispose();
        fileSystem.CreateReadWrite("/Lib/b.txt").Dispose();

        var sut = fileSystem.SpyOn();

        sut.OpenRead("/Lib/a.txt").Dispose();
        sut.CreateReadWrite("/Lib/c.txt").Dispose();

        await Assert.That(sut.OpenedFiles).IsEquivalentTo([new VirtualFilePath("/Lib/a.txt"), new VirtualFilePath("/Lib/c.txt")]);
    }
}
