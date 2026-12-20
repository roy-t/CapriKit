using CapriKit.IO.Watchers;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

public sealed class VirtualFileSystem : IVirtualFileSystem
{
    private sealed record MountPoint(VirtualDirectoryPath Point, IFileSource Source);

    private readonly ImmutableArray<MountPoint> Mounts;

    private VirtualFileSystem(ImmutableArray<MountPoint> mounts)
    {
        Mounts = mounts;
    }

    public static VirtualFileSystem Empty { get; } = new([]);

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

    public VirtualFileSystem ScopedTo(VirtualDirectoryPath directory)
    {
        var builder = new Builder();
        if (TryResolve(directory, out var mount, out var relativeDirectory))
        {
            var source = relativeDirectory.Equals(VirtualDirectoryPath.Empty)
                ? mount.Source
                : new SubdirectoryFileSource(mount.Source, relativeDirectory);
            builder.Mount(VirtualDirectoryPath.Root, source);
            return builder.Build();
        }

        var mountsBelow = GetMountsBelow(directory);
        if (mountsBelow.Length == 0)
        {
            throw new DirectoryNotFoundException($"No file source is mounted for {GetAbsolutePath(directory)}");
        }

        var absolute = GetAbsolutePath(directory);
        foreach (var mountBelow in mountsBelow)
        {
            builder.Mount(VirtualDirectoryPath.Root.Append([mountBelow.Point.GetPathRelativeTo(absolute)]), mountBelow.Source);
        }

        return builder.Build();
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

    public IVirtualFileSystemWatcher Watch(VirtualDirectoryPath directory, bool includeSubDirectories = true)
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

    private static List<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher Watcher)> WatchAll(MountPoint[] mounts)
    {
        var watchers = new List<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher Watcher)>();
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
