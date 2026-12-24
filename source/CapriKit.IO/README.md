# CapriKit.IO

Classes for working with files and directories. The `FilePath` and `DirectoryPath` classes make the intentions of APIs working with files and directories clear and reduces the need for repeated checks on the validity of the path.

The `VirtualFileSystem` gives files a fixed place in a virtual directory tree, independent of where they are stored. Mount one `IFileSource` (a `PhysicalFileSource` for a directory on disk, an `InMemoryFileSource` for tests) per virtual directory, for example:

```
var fileSystem = new VirtualFileSystem.Builder()
    .Mount("/CapriKit.AssetLibrary", new PhysicalFileSource("../CapriKit.AssetLibrary/Assets"))
    .Mount("/CapriKit.DirectX11.PBR", new PhysicalFileSource("../CapriKit.DirectX11.PBR/Assets"))
    .Build();
```

Virtual paths (`VirtualFilePath` and `VirtualDirectoryPath`) always use `/` and ignore case. Relative virtual paths are relative to the root `/`. Mount points, and the physical directories behind them, may not overlap. `Watch` reports changes as virtual paths, also when the watched directory spans several mounts. Use `TryGetPhysicalPath` when a file has to be handed to something that only understands files on disk, and `ScopedTo` to get a file system whose root is one of the virtual directories.
