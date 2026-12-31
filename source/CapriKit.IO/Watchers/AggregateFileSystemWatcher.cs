namespace CapriKit.IO.Watchers;

internal sealed class AggregateFileSystemWatcher : IVirtualFileSystemWatcher
{
    private readonly List<(IVirtualFileSystemWatcher Watcher, VirtualFileSystemEventHandler Handler)> Watchers = [];

    public AggregateFileSystemWatcher(IEnumerable<(VirtualDirectoryPath MountPoint, IVirtualFileSystemWatcher Watcher)> watchers)
    {
        foreach (var (mountPoint, watcher) in watchers)
        {
            VirtualFileSystemEventHandler handler = (_, e) => OnFileChanged?.Invoke(this, e with { File = mountPoint.Append(e.File) });
            watcher.OnFileChanged += handler;
            Watchers.Add((watcher, handler));
        }
    }

    public event VirtualFileSystemEventHandler? OnFileChanged;

    public void Stop()
    {
        foreach (var (watcher, handler) in Watchers)
        {
            watcher.OnFileChanged -= handler;
            watcher.Stop();
        }
    }
}
