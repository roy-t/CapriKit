namespace CapriKit.IO.VFS2;

internal sealed class AggregateFileSystemWatcher : IVirtualFileSystemWatcher2
{
    private readonly List<(IVirtualFileSystemWatcher2 Watcher, VirtualFileSystemEventHandler2 Handler)> Watchers = [];

    public AggregateFileSystemWatcher(IEnumerable<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher2 Watcher)> watchers)
    {
        foreach (var (mountPoint, watcher) in watchers)
        {
            VirtualFileSystemEventHandler2 handler = (_, e) => OnFileChanged?.Invoke(this, e with { File = mountPoint.Append(e.File) });
            watcher.OnFileChanged += handler;
            Watchers.Add((watcher, handler));
        }
    }

    public event VirtualFileSystemEventHandler2? OnFileChanged;

    public void Stop()
    {
        foreach (var (watcher, handler) in Watchers)
        {
            watcher.OnFileChanged -= handler;
            watcher.Stop();
        }
    }
}
