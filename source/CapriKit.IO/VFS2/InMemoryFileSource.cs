using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO.VFS2;

public sealed class InMemoryFileSource : IFileSource
{
    private record InMemoryFile(InMemoryFileStream Stream, DateTime LastWriteTime);
    private readonly Dictionary<VirtualFilePath, InMemoryFile> Files = [];
    private readonly List<InMemoryFileSourceWatcher> Watchers = [];

    public bool Exists(VirtualFilePath relativePath)
    {
        return Files.ContainsKey(Canonicalize(relativePath));
    }

    public long SizeInBytes(VirtualFilePath relativePath)
    {
        return FindOrThrow(relativePath).Stream.Length;
    }

    public DateTime LastWriteTime(VirtualFilePath relativePath)
    {
        return FindOrThrow(relativePath).LastWriteTime;
    }

    public Stream OpenRead(VirtualFilePath relativePath)
    {
        var stream = FindOrThrow(relativePath).Stream;
        stream.Position = 0;
        return stream;
    }

    public Stream CreateReadWrite(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        if (Files.TryGetValue(file, out var existing))
        {
            Files[file] = existing with { LastWriteTime = DateTime.Now };
            existing.Stream.SetLength(0);
            existing.Stream.Position = 0;
            RaiseChange(file, FileSystemChangeKind.Changed);
            return existing.Stream;
        }

        var stream = new InMemoryFileStream();
        Files.Add(file, new InMemoryFile(stream, DateTime.Now));
        RaiseChange(file, FileSystemChangeKind.Created);
        return stream;
    }

    public Stream AppendWrite(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        var existing = FindOrThrow(file);
        Files[file] = existing with { LastWriteTime = DateTime.Now };
        existing.Stream.Position = existing.Stream.Length;
        RaiseChange(file, FileSystemChangeKind.Changed);
        return existing.Stream;
    }

    public void Delete(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        if (Files.Remove(file))
        {
            RaiseChange(file, FileSystemChangeKind.Deleted);
        }
    }

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory)
    {
        var directory = Canonicalize(relativeDirectory);
        return [.. Files.Keys.Where(file => file.Directory.Equals(directory))];
    }

    public IVirtualFileSystemWatcher2 Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories)
    {
        var watcher = new InMemoryFileSourceWatcher(this, Canonicalize(relativeDirectory), includeSubDirectories);
        Watchers.Add(watcher);
        return watcher;
    }

    public bool TryGetPhysicalPath(VirtualFilePath relativePath, [NotNullWhen(true)] out FilePath? physicalPath)
    {
        physicalPath = null;
        return false;
    }

    public bool TryGetPhysicalDirectory(VirtualDirectoryPath relativeDirectory, [NotNullWhen(true)] out DirectoryPath? physicalDirectory)
    {
        physicalDirectory = null;
        return false;
    }

    public bool TryGetRelativePath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? relativePath)
    {
        relativePath = null;
        return false;
    }

    private static VirtualFilePath Canonicalize(VirtualFilePath relativePath)
    {
        return VirtualDirectoryPath.Root.Append(relativePath).GetPathRelativeTo(VirtualDirectoryPath.Root);
    }

    private static VirtualDirectoryPath Canonicalize(VirtualDirectoryPath relativeDirectory)
    {
        return VirtualDirectoryPath.Root.Append([relativeDirectory]).GetPathRelativeTo(VirtualDirectoryPath.Root);
    }

    private InMemoryFile FindOrThrow(VirtualFilePath relativePath)
    {
        if (Files.TryGetValue(Canonicalize(relativePath), out var file))
        {
            return file;
        }

        throw new FileNotFoundException(null, relativePath.ToString());
    }

    private void RaiseChange(VirtualFilePath file, FileSystemChangeKind kind)
    {
        var @event = new VirtualFileSystemEvent2(file, kind);
        foreach (var watcher in Watchers.ToArray())
        {
            watcher.Notify(this, @event);
        }
    }

    private sealed class InMemoryFileStream : MemoryStream
    {
        // Prevent disposing of the actual stream, just rewind it
        protected override void Dispose(bool disposing)
        {
            Position = 0;
        }
    }

    private sealed class InMemoryFileSourceWatcher(InMemoryFileSource owner, VirtualDirectoryPath directory, bool includeSubDirectories)
        : IVirtualFileSystemWatcher2
    {
        public event VirtualFileSystemEventHandler2? OnFileChanged;

        public void Stop()
        {
            owner.Watchers.Remove(this);
        }

        internal void Notify(object sender, VirtualFileSystemEvent2 @event)
        {
            var fileDirectory = @event.File.Directory;
            var matches = includeSubDirectories
                ? fileDirectory.StartsWith(directory)
                : fileDirectory.Equals(directory);

            if (matches)
            {
                OnFileChanged?.Invoke(sender, @event);
            }
        }
    }
}
