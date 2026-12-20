using CapriKit.IO;
using CapriKit.IO.VFS2;

namespace CapriKit.Tests.IO.VFS2;

internal class IFileSourceTests
{
    private VirtualDirectoryPath Directory = null!;
    private VirtualFilePath File = null!;

    [Before(Test)]
    public void TestSetup()
    {
        var id = Path.GetRandomFileName();
        Directory = new VirtualDirectoryPath($"{nameof(IFileSourceTests)}.{id}");
        File = Directory.Append(new VirtualFilePath("file.tmp"));
    }

    [After(Test)]
    public void TestTeardown()
    {
        var info = new DirectoryInfo(Path.Combine(Path.GetTempPath(), Directory.ToString()));
        if (info.Exists)
        {
            info.Delete(true);
        }
    }

    public static class FileSourceDataSource
    {
        public static IEnumerable<Func<IFileSource>> Generator()
        {
            yield return () => new InMemoryFileSource();
            yield return () => new PhysicalFileSource(Path.GetTempPath());
        }
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task CreateReadWrite(IFileSource sut)
    {
        WriteText(sut.CreateReadWrite(File), "Hello World");

        await Assert.That(ReadText(sut.OpenRead(File))).IsEqualTo("Hello World");
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task AppendWrite(IFileSource sut)
    {
        WriteText(sut.CreateReadWrite(File), "Hello");
        WriteText(sut.AppendWrite(File), "World");

        await Assert.That(ReadText(sut.OpenRead(File))).IsEqualTo("HelloWorld");
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task AppendWrite_ThrowsIfFileDoesNotExist(IFileSource sut)
    {
        await Assert.That(() => sut.AppendWrite(File)).Throws<FileNotFoundException>();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task Delete(IFileSource sut)
    {
        WriteText(sut.CreateReadWrite(File), string.Empty);
        sut.Delete(File);

        await Assert.That(sut.Exists(File)).IsFalse();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task Exists(IFileSource sut)
    {
        await Assert.That(sut.Exists(File)).IsFalse();

        WriteText(sut.CreateReadWrite(File), string.Empty);

        await Assert.That(sut.Exists(File)).IsTrue();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task SizeInBytes(IFileSource sut)
    {
        WriteText(sut.CreateReadWrite(File), "Hello World");

        await Assert.That(sut.SizeInBytes(File)).IsEqualTo(11);
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task SizeInBytes_ThrowsIfFileDoesNotExist(IFileSource sut)
    {
        await Assert.That(() => sut.SizeInBytes(File)).Throws<FileNotFoundException>();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task LastWriteTime(IFileSource sut)
    {
        var before = DateTime.Now.Subtract(TimeSpan.FromMilliseconds(50));

        WriteText(sut.CreateReadWrite(File), "Hello World");

        await Assert.That(before).IsLessThanOrEqualTo(sut.LastWriteTime(File));
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task LastWriteTime_ThrowsIfFileDoesNotExist(IFileSource sut)
    {
        await Assert.That(() => sut.LastWriteTime(File)).Throws<FileNotFoundException>();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task OpenRead_ThrowsIfFileDoesNotExist(IFileSource sut)
    {
        await Assert.That(() => sut.OpenRead(File)).Throws<FileNotFoundException>();
    }

    [Test]
    [MethodDataSource(typeof(FileSourceDataSource), nameof(FileSourceDataSource.Generator))]
    public async Task List(IFileSource sut)
    {
        var nested = Directory.Append(new VirtualFilePath("Nested/other.tmp"));
        WriteText(sut.CreateReadWrite(File), string.Empty);
        WriteText(sut.CreateReadWrite(nested), string.Empty);

        var files = sut.List(Directory);

        await Assert.That(files.Count).IsEqualTo(1);
        await Assert.That(files[0]).IsEqualTo(File);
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
