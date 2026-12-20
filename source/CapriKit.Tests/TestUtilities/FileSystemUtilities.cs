using CapriKit.IO;

namespace CapriKit.Tests.TestUtilities;

internal static class FileSystemUtilities
{
    public static DirectoryPath CreateTemporaryDirectory()
    {
        var id = Path.GetRandomFileName();
        var path = Path.Combine(Path.GetTempPath(), $"CapriKit.Tests.{id}");
        var directory = new DirectoryPath(path);
        Directory.CreateDirectory(directory);

        return directory;
    }

    public static (VirtualFileSystem Input, VirtualFileSystem Output) CreateInMemoryAssetFileSystems()
    {
        var fileSystem = new VirtualFileSystem.Builder()
            .Mount("/Content", new InMemoryFileSource())
            .Mount("/Build", new InMemoryFileSource())
            .Build();
        return (fileSystem.ScopedTo("/Content"), fileSystem.ScopedTo("/Build"));
    }
}
