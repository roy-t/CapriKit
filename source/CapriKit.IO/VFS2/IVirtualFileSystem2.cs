using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO.VFS2;

public interface IReadOnlyFileSource
{
    bool Exists(VirtualFilePath relativePath);
    long SizeInBytes(VirtualFilePath relativePath);
    DateTime LastWriteTime(VirtualFilePath relativePath);
    Stream OpenRead(VirtualFilePath relativePath);
    IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory);
    IVirtualFileSystemWatcher2 Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories);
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

public interface IVirtualFileSystem2 : IReadOnlyVirtualFileSystem2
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

public interface IReadOnlyVirtualFileSystem2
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
    IVirtualFileSystemWatcher2 Watch(VirtualDirectoryPath directory, bool includeSubDirectories = true);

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

public sealed class VirtualFileSystem : IVirtualFileSystem2
{
    private sealed record MountPoint(VirtualDirectoryPath Point, IFileSource Source);

    private readonly ImmutableArray<MountPoint> Mounts;

    private VirtualFileSystem(ImmutableArray<MountPoint> mounts)
    {
        Mounts = mounts;
    }

    public sealed class Builder
    {
        private readonly List<MountPoint> Mounts = [];

        public Builder Mount(VirtualDirectoryPath mountPoint, IFileSource fileSource)
        {
            if (!mountPoint.IsAbsolute) { throw new ArgumentException("Is not an absolute virtual path", nameof(mountPoint)); }

            var overlapping = Mounts.FirstOrDefault(m => m.Point.StartsWith(mountPoint) || mountPoint.StartsWith(m.Point));
            if (overlapping != null)
            {
                throw new InvalidOperationException($"Mount point {mountPoint} overlaps with mount point {overlapping.Point}");
            }

            if (fileSource.TryGetPhysicalDirectory(VirtualDirectoryPath.Empty, out var root))
            {
                foreach (var mount in Mounts)
                {
                    if (mount.Source.TryGetPhysicalDirectory(VirtualDirectoryPath.Empty, out var otherRoot)
                        && (root.StartsWith(otherRoot) || otherRoot.StartsWith(root)))
                    {
                        throw new InvalidOperationException($"Physical directory {root} of mount point {mountPoint} overlaps with physical directory {otherRoot} of mount point {mount.Point}");
                    }
                }
            }

            Mounts.Add(new MountPoint(mountPoint, fileSource));
            return this;
        }

        public VirtualFileSystem Build()
        {
            return new VirtualFileSystem([.. Mounts]);
        }
    }

    public Stream OpenRead(VirtualFilePath file)
    {
        var (mount, relativePath) = ResolveOrThrow(file);
        return mount.Source.OpenRead(relativePath);
    }

    public bool Exists(VirtualFilePath file)
    {
        return TryResolve(file, out var mount, out var relativePath) && mount.Source.Exists(relativePath);
    }

    public long SizeInBytes(VirtualFilePath file)
    {
        var (mount, relativePath) = ResolveOrThrow(file);
        return mount.Source.SizeInBytes(relativePath);
    }

    public DateTime LastWriteTime(VirtualFilePath file)
    {
        var (mount, relativePath) = ResolveOrThrow(file);
        return mount.Source.LastWriteTime(relativePath);
    }

    public Stream CreateReadWrite(VirtualFilePath file)
    {
        var (mount, relativePath) = ResolveOrThrow(file);
        return mount.Source.CreateReadWrite(relativePath);
    }

    public Stream AppendWrite(VirtualFilePath file)
    {
        var (mount, relativePath) = ResolveOrThrow(file);
        return mount.Source.AppendWrite(relativePath);
    }

    public void Delete(VirtualFilePath file)
    {
        if (TryResolve(file, out var mount, out var relativePath))
        {
            mount.Source.Delete(relativePath);
        }
    }

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath directory)
    {
        if (TryResolve(directory, out var mount, out var relativeDirectory))
        {
            return [.. mount.Source.List(relativeDirectory).Select(file => mount.Point.Append(file))];
        }

        if (GetMountsBelow(directory).Length > 0)
        {
            return [];
        }

        throw new DirectoryNotFoundException($"No file source is mounted for {GetAbsolutePath(directory)}");
    }

    public IVirtualFileSystemWatcher2 Watch(VirtualDirectoryPath directory, bool includeSubDirectories = true)
    {
        if (TryResolve(directory, out var mount, out var relativeDirectory))
        {
            return new AggregateFileSystemWatcher([(mount.Point, mount.Source.Watch(relativeDirectory, includeSubDirectories))]);
        }

        var mountsBelow = GetMountsBelow(directory);
        if (mountsBelow.Length == 0)
        {
            throw new DirectoryNotFoundException($"No file source is mounted for {GetAbsolutePath(directory)}");
        }

        if (!includeSubDirectories)
        {
            return new AggregateFileSystemWatcher([]);
        }

        return new AggregateFileSystemWatcher(WatchAll(mountsBelow));
    }

    private static List<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher2 Watcher)> WatchAll(MountPoint[] mounts)
    {
        var watchers = new List<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher2 Watcher)>();
        try
        {
            foreach (var mount in mounts)
            {
                watchers.Add((mount.Point, mount.Source.Watch(VirtualDirectoryPath.Empty, true)));
            }
        }
        catch
        {
            foreach (var (_, watcher) in watchers)
            {
                watcher.Stop();
            }
            throw;
        }

        return watchers;
    }

    public VirtualDirectoryPath GetAbsolutePath(VirtualDirectoryPath directory)
    {
        return directory.IsAbsolute ? directory : directory.ToAbsolute(VirtualDirectoryPath.Root);
    }

    public VirtualFilePath GetAbsolutePath(VirtualFilePath file)
    {
        return file.IsAbsolute ? file : file.ToAbsolute(VirtualDirectoryPath.Root);
    }

    public bool TryGetPhysicalPath(VirtualFilePath file, [NotNullWhen(true)] out FilePath? physicalPath)
    {
        if (TryResolve(file, out var mount, out var relativePath))
        {
            return mount.Source.TryGetPhysicalPath(relativePath, out physicalPath);
        }

        physicalPath = null;
        return false;
    }

    public bool TryGetVirtualPath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? virtualPath)
    {
        foreach (var mount in Mounts)
        {
            if (mount.Source.TryGetRelativePath(physicalPath, out var relativePath))
            {
                virtualPath = mount.Point.Append(relativePath);
                return true;
            }
        }

        virtualPath = null;
        return false;
    }

    private (MountPoint Mount, VirtualFilePath RelativePath) ResolveOrThrow(VirtualFilePath file)
    {
        if (TryResolve(file, out var mount, out var relativePath))
        {
            return (mount, relativePath);
        }

        var absolute = GetAbsolutePath(file);
        throw new FileNotFoundException($"No file source is mounted for {absolute}", absolute.ToString());
    }

    private bool TryResolve(VirtualFilePath file, [NotNullWhen(true)] out MountPoint? mount, [NotNullWhen(true)] out VirtualFilePath? relativePath)
    {
        var absolute = GetAbsolutePath(file);
        foreach (var candidate in Mounts)
        {
            if (absolute.StartsWith(candidate.Point))
            {
                mount = candidate;
                relativePath = absolute.GetPathRelativeTo(candidate.Point);
                return true;
            }
        }

        mount = null;
        relativePath = null;
        return false;
    }

    private bool TryResolve(VirtualDirectoryPath directory, [NotNullWhen(true)] out MountPoint? mount, [NotNullWhen(true)] out VirtualDirectoryPath? relativeDirectory)
    {
        var absolute = GetAbsolutePath(directory);
        foreach (var candidate in Mounts)
        {
            if (absolute.StartsWith(candidate.Point))
            {
                mount = candidate;
                relativeDirectory = absolute.GetPathRelativeTo(candidate.Point);
                return true;
            }
        }

        mount = null;
        relativeDirectory = null;
        return false;
    }

    private MountPoint[] GetMountsBelow(VirtualDirectoryPath directory)
    {
        var absolute = GetAbsolutePath(directory);
        return [.. Mounts.Where(m => m.Point.StartsWith(absolute))];
    }
}
