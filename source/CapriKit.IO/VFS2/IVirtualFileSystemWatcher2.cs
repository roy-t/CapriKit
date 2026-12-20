using CapriKit.IO.Watchers;

namespace CapriKit.IO.VFS2;

public record VirtualFileSystemEvent2(VirtualFilePath File, FileSystemChangeKind Kind);

public delegate void VirtualFileSystemEventHandler2(object sender, VirtualFileSystemEvent2 e);

public interface IVirtualFileSystemWatcher2
{
    public event VirtualFileSystemEventHandler2? OnFileChanged;

    public void Stop();
}
