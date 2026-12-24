using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

public interface IVirtualFileSystem : IReadOnlyVirtualFileSystem
{
    /// <summary>
    /// Creates a new file if it does not exist, including the entire directory structure. If the file does exists it is overwritten.
    /// </summary>
    Stream CreateReadWrite(VirtualFilePath file);

    /// <summary>
    /// Opens an existing file for writing data to the end of the file. Throws an exception if the file does not exist.
    /// </summary>
    Stream AppendWrite(VirtualFilePath file);

    /// <summary>
    /// Deletes an existing file. Nothing happens if the file does not exist.
    /// </summary>
    void Delete(VirtualFilePath file);
}

public interface IReadOnlyVirtualFileSystem
{
    /// <summary>
    /// Opens an existing file for reading. Throws an exception if the file does not exist.
    /// </summary>
    Stream OpenRead(VirtualFilePath file);

    /// <summary>
    /// Returns true if the file exists, false otherwise.
    /// </summary>
    bool Exists(VirtualFilePath file);

    /// <summary>
    /// Returns the file size in bytes. Throws an exception if the file does not exist.
    /// </summary>
    long SizeInBytes(VirtualFilePath file);

    /// <summary>
    /// Returns when the file was last changed, in local time. Throws an exception if the file does not exist.
    /// </summary>
    DateTime LastWriteTime(VirtualFilePath file);

    /// <summary>
    /// Lists all files in the given directory. Throws an exception if the directory does not exist.
    /// </summary>
    IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath directory);

    /// <summary>
    /// Watches for changes in the given subdirectory.
    /// </summary>
    IVirtualFileSystemWatcher Watch(VirtualDirectoryPath directory, bool includeSubDirectories = true);

    /// <summary>
    /// Determines the absolute path of the given relative path, relative paths are relative to the root of the file system.
    /// </summary>
    VirtualDirectoryPath GetAbsolutePath(VirtualDirectoryPath directory);

    /// <summary>
    /// Determines the absolute path of the given relative path, relative paths are relative to the root of the file system.
    /// </summary>
    VirtualFilePath GetAbsolutePath(VirtualFilePath file);

    bool TryGetPhysicalPath(VirtualFilePath file, [NotNullWhen(true)] out FilePath? physicalPath);

    bool TryGetVirtualPath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? virtualPath);
}
