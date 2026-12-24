using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

public interface IReadOnlyFileSource
{
    bool Exists(VirtualFilePath relativePath);
    long SizeInBytes(VirtualFilePath relativePath);
    DateTime LastWriteTime(VirtualFilePath relativePath);
    Stream OpenRead(VirtualFilePath relativePath);
    IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory);
    IVirtualFileSystemWatcher Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories);
    bool TryGetPhysicalPath(VirtualFilePath relativePath, [NotNullWhen(true)] out FilePath? physicalPath);
    bool TryGetPhysicalDirectory(VirtualDirectoryPath relativeDirectory, [NotNullWhen(true)] out DirectoryPath? physicalDirectory);
    bool TryGetRelativePath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? relativePath);
}

public interface IFileSource : IReadOnlyFileSource
{
    Stream CreateReadWrite(VirtualFilePath relativePath);
    Stream AppendWrite(VirtualFilePath relativePath);
    void Delete(VirtualFilePath relativePath);
}
