using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

/// <summary>
/// A file source that keeps all files in memory, intended for tests. All methods are thread-safe, but a file
/// can only be written by one stream at a time, and a stream opened for reading sees the file as it was when the
/// last writer disposed its stream.
/// </summary>
public sealed class InMemoryFileSource : IFileSource
{
    private record InMemoryFile(InMemoryFileStream Stream, DateTime LastWriteTime);
    private readonly Lock Gate = new();
    private readonly Dictionary<VirtualFilePath, InMemoryFile> Files = [];
    private readonly List<InMemoryFileSourceWatcher> Watchers = [];

    public bool Exists(VirtualFilePath relativePath)
    {
        lock (Gate)
        {
            return Files.ContainsKey(Canonicalize(relativePath));
        }
    }

    public long SizeInBytes(VirtualFilePath relativePath)
    {
        lock (Gate)
        {
            return FindOrThrow(relativePath).Stream.Length;
        }
    }

    public DateTime LastWriteTime(VirtualFilePath relativePath)
    {
        lock (Gate)
        {
            return FindOrThrow(relativePath).LastWriteTime;
        }
    }

    public Stream OpenRead(VirtualFilePath relativePath)
    {
        lock (Gate)
        {
            return new MemoryStream(FindOrThrow(relativePath).Stream.ToArray(), writable: false);
        }
    }

    public Stream CreateReadWrite(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        InMemoryFileStream stream;
        FileSystemChangeKind kind;
        lock (Gate)
        {
            if (Files.TryGetValue(file, out var existing))
            {
                Files[file] = existing with { LastWriteTime = DateTime.Now };
                stream = existing.Stream;
                stream.SetLength(0);
                stream.Position = 0;
                kind = FileSystemChangeKind.Changed;
            }
            else
            {
                stream = new InMemoryFileStream();
                Files.Add(file, new InMemoryFile(stream, DateTime.Now));
                kind = FileSystemChangeKind.Created;
            }
        }

        RaiseChange(file, kind);
        return stream;
    }

    public Stream AppendWrite(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        InMemoryFileStream stream;
        lock (Gate)
        {
            var existing = FindOrThrow(file);
            Files[file] = existing with { LastWriteTime = DateTime.Now };
            stream = existing.Stream;
            stream.Position = stream.Length;
        }

        RaiseChange(file, FileSystemChangeKind.Changed);
        return stream;
    }

    public void Delete(VirtualFilePath relativePath)
    {
        var file = Canonicalize(relativePath);
        bool removed;
        lock (Gate)
        {
            removed = Files.Remove(file);
        }

        if (removed)
        {
            RaiseChange(file, FileSystemChangeKind.Deleted);
        }
    }

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory)
    {
        var directory = Canonicalize(relativeDirectory);
        lock (Gate)
        {
            return [.. Files.Keys.Where(file => file.Directory.Equals(directory))];
        }
    }

    public IVirtualFileSystemWatcher Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories)
    {
        var watcher = new InMemoryFileSourceWatcher(this, Canonicalize(relativeDirectory), includeSubDirectories);
        lock (Gate)
        {
            Watchers.Add(watcher);
        }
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

    private void RemoveWatcher(InMemoryFileSourceWatcher watcher)
    {
        lock (Gate)
        {
            Watchers.Remove(watcher);
        }
    }

    private void RaiseChange(VirtualFilePath file, FileSystemChangeKind kind)
    {
        InMemoryFileSourceWatcher[] watchers;
        lock (Gate)
        {
            watchers = [.. Watchers];
        }

        var @event = new VirtualFileSystemEvent(file, kind);
        foreach (var watcher in watchers)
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
        : IVirtualFileSystemWatcher
    {
        public event VirtualFileSystemEventHandler? OnFileChanged;

        public void Stop()
        {
            owner.RemoveWatcher(this);
        }

        internal void Notify(object sender, VirtualFileSystemEvent @event)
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
