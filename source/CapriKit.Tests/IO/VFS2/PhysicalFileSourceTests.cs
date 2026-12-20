using CapriKit.IO;
using CapriKit.IO.VFS2;
using CapriKit.IO.Watchers;
using CapriKit.Tests.TestUtilities;

namespace CapriKit.Tests.IO.VFS2;

internal class PhysicalFileSourceTests
{
    private readonly PhysicalFileSource Source = new("C:/Assets");

    [Test]
    public async Task TryGetPhysicalPath()
    {
        var found = Source.TryGetPhysicalPath(new VirtualFilePath("Shaders/a.hlsl"), out var physicalPath);

        await Assert.That(found).IsTrue();
        await Assert.That(physicalPath).IsEqualTo(new FilePath("C:/Assets/Shaders/a.hlsl"));
    }

    [Test]
    public async Task TryGetPhysicalPath_OutsideRoot()
    {
        await Assert.That(Source.TryGetPhysicalPath(new VirtualFilePath("../Secrets/a.txt"), out _)).IsFalse();
    }

    [Test]
    public async Task TryGetPhysicalDirectory()
    {
        await Assert.That(Source.TryGetPhysicalDirectory(VirtualDirectoryPath.Empty, out var root)).IsTrue();
        await Assert.That(root).IsEqualTo(new DirectoryPath("C:/Assets"));

        await Assert.That(Source.TryGetPhysicalDirectory(new VirtualDirectoryPath("Shaders"), out var shaders)).IsTrue();
        await Assert.That(shaders).IsEqualTo(new DirectoryPath("C:/Assets/Shaders"));
    }

    [Test]
    public async Task TryGetPhysicalDirectory_OutsideRoot()
    {
        await Assert.That(Source.TryGetPhysicalDirectory(new VirtualDirectoryPath("../Secrets"), out _)).IsFalse();
    }

    [Test]
    public async Task TryGetRelativePath()
    {
        var found = Source.TryGetRelativePath(new FilePath("C:/Assets/Shaders/a.hlsl"), out var relativePath);

        await Assert.That(found).IsTrue();
        await Assert.That(relativePath).IsEqualTo(new VirtualFilePath("Shaders/a.hlsl"));
    }

    [Test]
    public async Task TryGetRelativePath_OutsideRoot()
    {
        await Assert.That(Source.TryGetRelativePath(new FilePath("C:/Assets2/a.hlsl"), out _)).IsFalse();
    }

    [Test]
    public async Task OpenRead_OutsideRoot()
    {
        await Assert.That(() => Source.OpenRead(new VirtualFilePath("../Secrets/a.txt"))).Throws<ForbiddenPathException>();
    }

    [Test]
    public async Task Watch()
    {
        var root = FileSystemUtilities.CreateTemporaryDirectory();
        try
        {
            var sut = new PhysicalFileSource(root);
            var file = new VirtualFilePath("sut.tmp");
            var created = new TaskCompletionSource<VirtualFileSystemEvent2>(TaskCreationOptions.RunContinuationsAsynchronously);

            var watcher = sut.Watch(VirtualDirectoryPath.Empty, false);
            watcher.OnFileChanged += (_, e) =>
            {
                if (e.Kind == FileSystemChangeKind.Created) { created.TrySetResult(e); }
            };

            using (sut.CreateReadWrite(file)) { }
            var @event = await created.Task.WaitAsync(TimeSpan.FromSeconds(10));
            watcher.Stop();

            await Assert.That(@event.File).IsEqualTo(file);
        }
        finally
        {
            new DirectoryInfo(root).Delete(true);
        }
    }
}
