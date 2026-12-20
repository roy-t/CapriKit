using CapriKit.IO;
using CapriKit.IO.VFS2;

namespace CapriKit.Tests.IO.VFS2;

internal class AggregateFileSystemWatcherTests
{
    [Test]
    public async Task OnFileChanged()
    {
        var a = new InMemoryFileSource();
        var b = new InMemoryFileSource();
        var events = new List<VirtualFileSystemEvent2>();
        var sut = new AggregateFileSystemWatcher(
        [
            (new VirtualDirectoryPath("/A"), a.Watch(VirtualDirectoryPath.Empty, true)),
            (new VirtualDirectoryPath("/B"), b.Watch(VirtualDirectoryPath.Empty, true)),
        ]);
        sut.OnFileChanged += (_, e) => events.Add(e);

        using (a.CreateReadWrite(new VirtualFilePath("a.txt"))) { }
        using (b.CreateReadWrite(new VirtualFilePath("b.txt"))) { }

        await Assert.That(events.Count).IsEqualTo(2);
        await Assert.That(events[0].File).IsEqualTo(new VirtualFilePath("/A/a.txt"));
        await Assert.That(events[1].File).IsEqualTo(new VirtualFilePath("/B/b.txt"));
    }

    [Test]
    public async Task Stop()
    {
        var a = new InMemoryFileSource();
        var events = new List<VirtualFileSystemEvent2>();
        var sut = new AggregateFileSystemWatcher([(new VirtualDirectoryPath("/A"), a.Watch(VirtualDirectoryPath.Empty, true))]);
        sut.OnFileChanged += (_, e) => events.Add(e);

        sut.Stop();
        using (a.CreateReadWrite(new VirtualFilePath("a.txt"))) { }

        await Assert.That(events.Count).IsEqualTo(0);
    }
}
