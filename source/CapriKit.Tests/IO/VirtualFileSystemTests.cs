using CapriKit.IO;
using CapriKit.IO.Watchers;
using CapriKit.Tests.TestUtilities;

namespace CapriKit.Tests.IO;

internal class VirtualFileSystemTests
{
    [Test]
    public async Task Mount_DuplicateMountPoint()
    {
        var builder = new VirtualFileSystem.Builder().Mount("/Lib", new InMemoryFileSource());

        await Assert.That(() => builder.Mount("/lib/", new InMemoryFileSource())).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Mount_NestedMountPoint()
    {
        var builder = new VirtualFileSystem.Builder().Mount("/Lib", new InMemoryFileSource());

        await Assert.That(() => builder.Mount("/Lib/Generated", new InMemoryFileSource())).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Mount_ParentMountPoint()
    {
        var builder = new VirtualFileSystem.Builder().Mount("/Lib/Generated", new InMemoryFileSource());

        await Assert.That(() => builder.Mount("/Lib", new InMemoryFileSource())).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Mount_OverlappingPhysicalDirectory()
    {
        var builder = new VirtualFileSystem.Builder().Mount("/Lib", new PhysicalFileSource("C:/Assets"));

        await Assert.That(() => builder.Mount("/Shaders", new PhysicalFileSource("C:/Assets/Shaders"))).Throws<InvalidOperationException>();
        await Assert.That(() => builder.Mount("/Root", new PhysicalFileSource("C:/"))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Mount_RelativeMountPoint()
    {
        var builder = new VirtualFileSystem.Builder();

        await Assert.That(() => builder.Mount("Lib", new InMemoryFileSource())).Throws<ArgumentException>();
    }

    [Test]
    public async Task OpenRead()
    {
        var (sut, a, b) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), "A");
        WriteText(b.CreateReadWrite("file.txt"), "B");

        await Assert.That(ReadText(sut.OpenRead("/A/file.txt"))).IsEqualTo("A");
        await Assert.That(ReadText(sut.OpenRead("/B/file.txt"))).IsEqualTo("B");
    }

    [Test]
    public async Task OpenRead_NoMount()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(() => sut.OpenRead("/C/file.txt")).Throws<FileNotFoundException>();
    }

    [Test]
    public async Task Exists()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), string.Empty);

        await Assert.That(sut.Exists("/A/file.txt")).IsTrue();
        await Assert.That(sut.Exists("A/file.txt")).IsTrue();
        await Assert.That(sut.Exists("/B/file.txt")).IsFalse();
        await Assert.That(sut.Exists("/C/file.txt")).IsFalse();
    }

    [Test]
    public async Task CreateReadWrite()
    {
        var (sut, a, _) = CreateWithTwoMounts();

        WriteText(sut.CreateReadWrite("/A/file.txt"), "Hello");

        await Assert.That(ReadText(a.OpenRead("file.txt"))).IsEqualTo("Hello");
    }

    [Test]
    public async Task AppendWrite()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        WriteText(sut.CreateReadWrite("/A/file.txt"), "Hello");
        WriteText(sut.AppendWrite("/A/file.txt"), "World");

        await Assert.That(ReadText(sut.OpenRead("/A/file.txt"))).IsEqualTo("HelloWorld");
    }

    [Test]
    public async Task Delete()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), string.Empty);

        sut.Delete("/A/file.txt");

        await Assert.That(a.Exists("file.txt")).IsFalse();
    }

    [Test]
    public async Task SizeInBytes()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), "Hello");

        await Assert.That(sut.SizeInBytes("/A/file.txt")).IsEqualTo(5);
    }

    [Test]
    public async Task LastWriteTime()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), "Hello");

        await Assert.That(sut.LastWriteTime("/A/file.txt")).IsEqualTo(a.LastWriteTime("file.txt"));
    }

    [Test]
    public async Task List()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("Shaders/file.txt"), string.Empty);

        var files = sut.List("/A/Shaders");

        await Assert.That(files.Count).IsEqualTo(1);
        await Assert.That(files[0]).IsEqualTo(new VirtualFilePath("/A/Shaders/file.txt"));
    }

    [Test]
    public async Task List_ParentOfMountPoint()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(sut.List(VirtualDirectoryPath.Root).Count).IsEqualTo(0);
    }

    [Test]
    public async Task List_NoMount()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(() => sut.List("/C")).Throws<DirectoryNotFoundException>();
    }

    [Test]
    public async Task Watch()
    {
        var (sut, a, b) = CreateWithTwoMounts();
        var events = new List<VirtualFileSystemEvent>();
        var watcher = sut.Watch(VirtualDirectoryPath.Root);
        watcher.OnFileChanged += (_, e) => events.Add(e);

        WriteText(a.CreateReadWrite("file.txt"), string.Empty);
        WriteText(b.CreateReadWrite("file.txt"), string.Empty);
        watcher.Stop();

        await Assert.That(events.Count).IsEqualTo(2);
        await Assert.That(events[0].File).IsEqualTo(new VirtualFilePath("/A/file.txt"));
        await Assert.That(events[1].File).IsEqualTo(new VirtualFilePath("/B/file.txt"));
    }

    [Test]
    public async Task Watch_PhysicalSources()
    {
        var rootA = FileSystemUtilities.CreateTemporaryDirectory();
        var rootB = FileSystemUtilities.CreateTemporaryDirectory();
        try
        {
            var sut = new VirtualFileSystem.Builder()
                .Mount("/A", new PhysicalFileSource(rootA))
                .Mount("/B", new PhysicalFileSource(rootB))
                .Build();
            var fileA = new VirtualFilePath("/A/file.tmp");
            var fileB = new VirtualFilePath("/B/file.tmp");
            var createdA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var createdB = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var watcher = sut.Watch(VirtualDirectoryPath.Root);
            watcher.OnFileChanged += (_, e) =>
            {
                if (e.File == fileA) { createdA.TrySetResult(); }
                if (e.File == fileB) { createdB.TrySetResult(); }
            };

            using (sut.CreateReadWrite(fileA)) { }
            using (sut.CreateReadWrite(fileB)) { }
            await Task.WhenAll(createdA.Task, createdB.Task).WaitAsync(TimeSpan.FromSeconds(10));
            watcher.Stop();

            await Assert.That(createdA.Task.IsCompleted && createdB.Task.IsCompleted).IsTrue();
        }
        finally
        {
            new DirectoryInfo(rootA).Delete(true);
            new DirectoryInfo(rootB).Delete(true);
        }
    }

    [Test]
    public async Task Watch_ParentOfMountPointWithoutSubDirectories()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        var events = new List<VirtualFileSystemEvent>();
        var watcher = sut.Watch(VirtualDirectoryPath.Root, false);
        watcher.OnFileChanged += (_, e) => events.Add(e);

        WriteText(a.CreateReadWrite("file.txt"), string.Empty);
        watcher.Stop();

        await Assert.That(events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Watch_NoMount()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(() => sut.Watch("/C")).Throws<DirectoryNotFoundException>();
    }

    [Test]
    public async Task GetAbsolutePath()
    {
        var sut = new VirtualFileSystem.Builder().Build();

        await Assert.That(sut.GetAbsolutePath(new VirtualFilePath("Lib/file.txt"))).IsEqualTo(new VirtualFilePath("/Lib/file.txt"));
        await Assert.That(sut.GetAbsolutePath(new VirtualDirectoryPath("Lib"))).IsEqualTo(new VirtualDirectoryPath("/Lib"));
    }

    [Test]
    public async Task TryGetPhysicalPath()
    {
        var sut = new VirtualFileSystem.Builder()
            .Mount("/Lib", new PhysicalFileSource("C:/Assets"))
            .Build();

        var found = sut.TryGetPhysicalPath("/Lib/Shaders/a.hlsl", out var physicalPath);

        await Assert.That(found).IsTrue();
        await Assert.That(physicalPath).IsEqualTo(new FilePath("C:/Assets/Shaders/a.hlsl"));
    }

    [Test]
    public async Task TryGetPhysicalPath_InMemory()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(sut.TryGetPhysicalPath("/A/file.txt", out _)).IsFalse();
    }

    [Test]
    public async Task TryGetVirtualPath()
    {
        var sut = new VirtualFileSystem.Builder()
            .Mount("/Lib", new PhysicalFileSource("C:/Assets"))
            .Mount("/Other", new PhysicalFileSource("C:/Other"))
            .Build();

        var found = sut.TryGetVirtualPath("C:/Other/Shaders/a.hlsl", out var virtualPath);

        await Assert.That(found).IsTrue();
        await Assert.That(virtualPath).IsEqualTo(new VirtualFilePath("/Other/Shaders/a.hlsl"));
    }

    [Test]
    public async Task TryGetVirtualPath_NoMount()
    {
        var sut = new VirtualFileSystem.Builder()
            .Mount("/Lib", new PhysicalFileSource("C:/Assets"))
            .Build();

        await Assert.That(sut.TryGetVirtualPath("C:/Other/a.hlsl", out _)).IsFalse();
    }

    [Test]
    public async Task ScopedTo()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("Shaders/file.txt"), "A");

        var scoped = sut.ScopedTo("/A/Shaders");

        await Assert.That(ReadText(scoped.OpenRead("/file.txt"))).IsEqualTo("A");
        await Assert.That(scoped.Exists("/A/Shaders/file.txt")).IsFalse();
    }

    [Test]
    public async Task ScopedTo_MountPoint()
    {
        var (sut, a, _) = CreateWithTwoMounts();
        WriteText(a.CreateReadWrite("file.txt"), "A");

        var scoped = sut.ScopedTo("/A");

        await Assert.That(ReadText(scoped.OpenRead("file.txt"))).IsEqualTo("A");
    }

    [Test]
    public async Task ScopedTo_ParentOfMountPoints()
    {
        var a = new InMemoryFileSource();
        var b = new InMemoryFileSource();
        var sut = new VirtualFileSystem.Builder()
            .Mount("/Libs/A", a)
            .Mount("/Libs/B", b)
            .Build();
        WriteText(a.CreateReadWrite("file.txt"), "A");
        WriteText(b.CreateReadWrite("file.txt"), "B");

        var scoped = sut.ScopedTo("/Libs");

        await Assert.That(ReadText(scoped.OpenRead("/A/file.txt"))).IsEqualTo("A");
        await Assert.That(ReadText(scoped.OpenRead("/B/file.txt"))).IsEqualTo("B");
    }

    [Test]
    public async Task ScopedTo_NoMount()
    {
        var (sut, _, _) = CreateWithTwoMounts();

        await Assert.That(() => sut.ScopedTo("/C")).Throws<DirectoryNotFoundException>();
    }

    private static (VirtualFileSystem Sut, InMemoryFileSource A, InMemoryFileSource B) CreateWithTwoMounts()
    {
        var a = new InMemoryFileSource();
        var b = new InMemoryFileSource();
        var sut = new VirtualFileSystem.Builder()
            .Mount("/A", a)
            .Mount("/B", b)
            .Build();
        return (sut, a, b);
    }

    private static void WriteText(Stream stream, string text)
    {
        using var writer = new StreamWriter(stream);
        writer.Write(text);
    }

    private static string ReadText(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
