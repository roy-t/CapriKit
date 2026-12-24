using CapriKit.IO.Watchers;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

public sealed class PhysicalFileSource : IFileSource
{
    private readonly ILogger? Logger;

    /// <summary>
    /// Creates a file source for the files in <paramref name="root"/>, a relative root is relative to the current directory.
    /// Errors of the watchers created by <see cref="Watch"/>, such as a lost connection or too many changes at once, are logged to <paramref name="logger"/>.
    /// </summary>
    public PhysicalFileSource(DirectoryPath root, ILogger? logger = null)
    {
        Root = root.IsAbsolute ? root : root.ToAbsolute(Environment.CurrentDirectory);
        Logger = logger;
    }

    public DirectoryPath Root { get; }

    public bool Exists(VirtualFilePath relativePath)
    {
        return File.Exists(GetPhysicalPath(relativePath));
    }

    public long SizeInBytes(VirtualFilePath relativePath)
    {
        return FindOrThrow(relativePath).Length;
    }

    public DateTime LastWriteTime(VirtualFilePath relativePath)
    {
        return FindOrThrow(relativePath).LastWriteTime;
    }

    public Stream OpenRead(VirtualFilePath relativePath)
    {
        var file = FindOrThrow(relativePath);
        var options = new FileStreamOptions()
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous
        };
        return new FileStream(file.FullName, options);
    }

    public Stream CreateReadWrite(VirtualFilePath relativePath)
    {
        var file = GetPhysicalPath(relativePath);
        Directory.CreateDirectory(file.Directory);
        var options = new FileStreamOptions()
        {
            Mode = FileMode.Create,
            Access = FileAccess.ReadWrite,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous
        };
        return new FileStream(file, options);
    }

    public Stream AppendWrite(VirtualFilePath relativePath)
    {
        var file = FindOrThrow(relativePath);
        var options = new FileStreamOptions()
        {
            Mode = FileMode.Append,
            Access = FileAccess.Write,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous
        };
        return new FileStream(file.FullName, options);
    }

    public void Delete(VirtualFilePath relativePath)
    {
        var file = GetPhysicalPath(relativePath);
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory)
    {
        var files = new List<VirtualFilePath>();
        foreach (var file in Directory.GetFiles(GetPhysicalPath(relativeDirectory)))
        {
            if (TryGetRelativePath(new FilePath(file), out var relativePath))
            {
                files.Add(relativePath);
            }
        }

        return files;
    }

    public IVirtualFileSystemWatcher Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories)
    {
        return new PhysicalFileSourceWatcher(this, GetPhysicalPath(relativeDirectory), includeSubDirectories);
    }

    public bool TryGetPhysicalPath(VirtualFilePath relativePath, [NotNullWhen(true)] out FilePath? physicalPath)
    {
        if (!relativePath.IsAbsolute)
        {
            var path = Root.Append(new FilePath(relativePath.ToString()));
            if (path.StartsWith(Root))
            {
                physicalPath = path;
                return true;
            }
        }

        physicalPath = null;
        return false;
    }

    public bool TryGetPhysicalDirectory(VirtualDirectoryPath relativeDirectory, [NotNullWhen(true)] out DirectoryPath? physicalDirectory)
    {
        if (!relativeDirectory.IsAbsolute)
        {
            var path = Root.Append([new DirectoryPath(relativeDirectory.ToString())]);
            if (path.StartsWith(Root))
            {
                physicalDirectory = path;
                return true;
            }
        }

        physicalDirectory = null;
        return false;
    }

    public bool TryGetRelativePath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? relativePath)
    {
        if (physicalPath.IsAbsolute && physicalPath.StartsWith(Root))
        {
            var relative = physicalPath.GetPathRelativeTo(Root).ToString();
            if (IOUtilities.IsValidFilePath(relative, PathKind.Virtual))
            {
                relativePath = new VirtualFilePath(relative);
                return true;
            }
        }

        relativePath = null;
        return false;
    }

    private FilePath GetPhysicalPath(VirtualFilePath relativePath)
    {
        if (TryGetPhysicalPath(relativePath, out var physicalPath))
        {
            return physicalPath;
        }

        throw new ForbiddenPathException(relativePath.ToString(), Root);
    }

    private DirectoryPath GetPhysicalPath(VirtualDirectoryPath relativeDirectory)
    {
        if (TryGetPhysicalDirectory(relativeDirectory, out var physicalDirectory))
        {
            return physicalDirectory;
        }

        throw new ForbiddenPathException(relativeDirectory.ToString(), Root);
    }

    private FileInfo FindOrThrow(VirtualFilePath relativePath)
    {
        var file = new FileInfo(GetPhysicalPath(relativePath));
        if (file.Exists)
        {
            return file;
        }

        throw new FileNotFoundException(null, file.FullName);
    }

    private sealed class PhysicalFileSourceWatcher : IVirtualFileSystemWatcher
    {
        private readonly PhysicalFileSource Source;
        private readonly FileSystemWatcher Watcher;

        public PhysicalFileSourceWatcher(PhysicalFileSource source, DirectoryPath directory, bool includeSubDirectories)
        {
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException($"Directory not found: {directory}");
            }

            Source = source;
            Watcher = new FileSystemWatcher(directory)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
                IncludeSubdirectories = includeSubDirectories,
            };

            Watcher.Created += (_, e) => Raise(e.FullPath, FileSystemChangeKind.Created);
            Watcher.Changed += (_, e) => Raise(e.FullPath, FileSystemChangeKind.Changed);
            Watcher.Deleted += (_, e) => Raise(e.FullPath, FileSystemChangeKind.Deleted);
            Watcher.Renamed += (_, e) => Raise(e.FullPath, FileSystemChangeKind.Renamed);
            Watcher.Error += (_, e) => source.Logger?.LogError(e.GetException(), "Watcher for directory {Directory} failed, changes might have been missed", directory);
            Watcher.EnableRaisingEvents = true;
        }

        public event VirtualFileSystemEventHandler? OnFileChanged;

        public void Stop()
        {
            Watcher.Dispose();
        }

        private void Raise(string fullPath, FileSystemChangeKind kind)
        {
            if (Source.TryGetRelativePath(new FilePath(fullPath), out var relativePath))
            {
                OnFileChanged?.Invoke(this, new VirtualFileSystemEvent(relativePath, kind));
            }
        }
    }
}
