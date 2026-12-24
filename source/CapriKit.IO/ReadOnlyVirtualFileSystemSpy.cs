using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

/// <summary>
/// Track which files were opened for reading, or whose physical path was requested
/// so that they could be read by code that does not use the virtual file system.
/// </summary>
public class ReadOnlyVirtualFileSystemSpy(IReadOnlyVirtualFileSystem actual) : IReadOnlyVirtualFileSystem
{
    private readonly IReadOnlyVirtualFileSystem Actual = actual;
    private readonly HashSet<VirtualFilePath> OpenedFileSet = [];

    /// <summary>
    /// The absolute paths of all files that have been accessed
    /// </summary>
    public IReadOnlySet<VirtualFilePath> OpenedFiles => OpenedFileSet;

    public Stream OpenRead(VirtualFilePath file)
    {
        Record(file);
        return Actual.OpenRead(file);
    }

    public bool TryGetPhysicalPath(VirtualFilePath file, [NotNullWhen(true)] out FilePath? physicalPath)
    {
        Record(file);
        return Actual.TryGetPhysicalPath(file, out physicalPath);
    }

    public bool Exists(VirtualFilePath file) => Actual.Exists(file);

    public long SizeInBytes(VirtualFilePath file) => Actual.SizeInBytes(file);

    public DateTime LastWriteTime(VirtualFilePath file) => Actual.LastWriteTime(file);

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath directory) => Actual.List(directory);

    public IVirtualFileSystemWatcher Watch(VirtualDirectoryPath directory, bool includeSubDirectories = true) => Actual.Watch(directory, includeSubDirectories);

    public VirtualDirectoryPath GetAbsolutePath(VirtualDirectoryPath directory) => Actual.GetAbsolutePath(directory);

    public VirtualFilePath GetAbsolutePath(VirtualFilePath file) => Actual.GetAbsolutePath(file);

    public bool TryGetVirtualPath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? virtualPath) => Actual.TryGetVirtualPath(physicalPath, out virtualPath);

    protected void Record(VirtualFilePath file)
    {
        OpenedFileSet.Add(Actual.GetAbsolutePath(file));
    }
}
