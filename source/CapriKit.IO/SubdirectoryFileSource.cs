using CapriKit.IO.Watchers;
using System.Diagnostics.CodeAnalysis;

namespace CapriKit.IO;

internal sealed class SubdirectoryFileSource : IFileSource
{
    private readonly IFileSource Inner;
    private readonly VirtualDirectoryPath Subdirectory;
    private readonly VirtualDirectoryPath AbsoluteSubdirectory;

    public SubdirectoryFileSource(IFileSource inner, VirtualDirectoryPath subdirectory)
    {
        if (subdirectory.IsAbsolute) { throw new ArgumentException("Is not a relative virtual path", nameof(subdirectory)); }

        Inner = inner;
        AbsoluteSubdirectory = VirtualDirectoryPath.Root.Append([subdirectory]);
        Subdirectory = AbsoluteSubdirectory.GetPathRelativeTo(VirtualDirectoryPath.Root);
    }

    public bool Exists(VirtualFilePath relativePath) => Inner.Exists(ToInner(relativePath));

    public long SizeInBytes(VirtualFilePath relativePath) => Inner.SizeInBytes(ToInner(relativePath));

    public DateTime LastWriteTime(VirtualFilePath relativePath) => Inner.LastWriteTime(ToInner(relativePath));

    public Stream OpenRead(VirtualFilePath relativePath) => Inner.OpenRead(ToInner(relativePath));

    public Stream CreateReadWrite(VirtualFilePath relativePath) => Inner.CreateReadWrite(ToInner(relativePath));

    public Stream AppendWrite(VirtualFilePath relativePath) => Inner.AppendWrite(ToInner(relativePath));

    public void Delete(VirtualFilePath relativePath) => Inner.Delete(ToInner(relativePath));

    public IReadOnlyList<VirtualFilePath> List(VirtualDirectoryPath relativeDirectory)
    {
        return [.. Inner.List(ToInner(relativeDirectory)).Select(file => file.GetPathRelativeTo(Subdirectory))];
    }

    public IVirtualFileSystemWatcher Watch(VirtualDirectoryPath relativeDirectory, bool includeSubDirectories)
    {
        return new SubdirectoryWatcher(this, Inner.Watch(ToInner(relativeDirectory), includeSubDirectories));
    }

    public bool TryGetPhysicalPath(VirtualFilePath relativePath, [NotNullWhen(true)] out FilePath? physicalPath)
    {
        return Inner.TryGetPhysicalPath(ToInner(relativePath), out physicalPath);
    }

    public bool TryGetPhysicalDirectory(VirtualDirectoryPath relativeDirectory, [NotNullWhen(true)] out DirectoryPath? physicalDirectory)
    {
        return Inner.TryGetPhysicalDirectory(ToInner(relativeDirectory), out physicalDirectory);
    }

    public bool TryGetRelativePath(FilePath physicalPath, [NotNullWhen(true)] out VirtualFilePath? relativePath)
    {
        if (Inner.TryGetRelativePath(physicalPath, out var innerPath))
        {
            return TryFromInner(innerPath, out relativePath);
        }

        relativePath = null;
        return false;
    }

    private bool TryFromInner(VirtualFilePath innerPath, [NotNullWhen(true)] out VirtualFilePath? relativePath)
    {
        if (innerPath.StartsWith(Subdirectory))
        {
            relativePath = innerPath.GetPathRelativeTo(Subdirectory);
            return true;
        }

        relativePath = null;
        return false;
    }

    private VirtualFilePath ToInner(VirtualFilePath relativePath)
    {
        var path = AbsoluteSubdirectory.Append(relativePath);
        if (!path.StartsWith(AbsoluteSubdirectory))
        {
            throw new ForbiddenPathException(relativePath.ToString(), Subdirectory.ToString());
        }

        return path.GetPathRelativeTo(VirtualDirectoryPath.Root);
    }

    private VirtualDirectoryPath ToInner(VirtualDirectoryPath relativeDirectory)
    {
        var path = AbsoluteSubdirectory.Append([relativeDirectory]);
        if (!path.StartsWith(AbsoluteSubdirectory))
        {
            throw new ForbiddenPathException(relativeDirectory.ToString(), Subdirectory.ToString());
        }

        return path.GetPathRelativeTo(VirtualDirectoryPath.Root);
    }

    private sealed class SubdirectoryWatcher : IVirtualFileSystemWatcher
    {
        private readonly SubdirectoryFileSource Source;
        private readonly IVirtualFileSystemWatcher Inner;

        public SubdirectoryWatcher(SubdirectoryFileSource source, IVirtualFileSystemWatcher inner)
        {
            Source = source;
            Inner = inner;
            Inner.OnFileChanged += OnInnerFileChanged;
        }

        public event VirtualFileSystemEventHandler? OnFileChanged;

        public void Stop()
        {
            Inner.OnFileChanged -= OnInnerFileChanged;
            Inner.Stop();
        }

        private void OnInnerFileChanged(object sender, VirtualFileSystemEvent e)
        {
            if (Source.TryFromInner(e.File, out var relativePath))
            {
                OnFileChanged?.Invoke(this, e with { File = relativePath });
            }
        }
    }
}
