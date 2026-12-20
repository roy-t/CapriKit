using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO.VFS2;

public sealed class PhysicalFileSource : IFileSource
{
    public PhysicalFileSource(DirectoryPath root)
    {
        Root = root.IsAbsolute ? root : root.ToAbsolute(Environment.CurrentDirectory);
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

    public IVirtualFileSystemWatcher2 Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories)
    {
        var listener = new FileSystemEventListener(GetPhysicalPath(relativeDirectory), includeSubDirectories);
        return new PhysicalFileSourceWatcher(this, listener);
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

    private sealed class PhysicalFileSourceWatcher : IVirtualFileSystemWatcher2
    {
        private readonly PhysicalFileSource Source;
        private readonly FileSystemEventListener Listener;

        public PhysicalFileSourceWatcher(PhysicalFileSource source, FileSystemEventListener listener)
        {
            Source = source;
            Listener = listener;
            Listener.OnFileChanged += OnPhysicalFileChanged;
        }

        public event VirtualFileSystemEventHandler2? OnFileChanged;

        public void Stop()
        {
            Listener.OnFileChanged -= OnPhysicalFileChanged;
            Listener.Stop();
        }

        private void OnPhysicalFileChanged(object sender, VirtualFileSystemEvent e)
        {
            if (Source.TryGetRelativePath(e.File, out var relativePath))
            {
                OnFileChanged?.Invoke(this, new VirtualFileSystemEvent2(relativePath, e.Kind));
            }
        }
    }
}
