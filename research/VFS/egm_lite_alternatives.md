# VFS follow-up: alternatives considered

> **BLUF:** Three of your TODO decisions can be built in more than one way.
> - **Output under `/Output`:** use one file system for input and output, and give `AssetManager` the output directory (A1).
> - **Source directory:** let both generators emit it next to the mount point (B2) instead of an `AssemblyMetadata` line in every csproj (B1).
> - **Watcher errors:** log them where they happen, in `PhysicalFileSource` (C2), rather than in `VirtualFileSystem` (C1).
>
> B2 and C2 differ from what you wrote in the TODO comments, so they need your decision.

---

## Decisions (2026-12-24)

- **A3:** keep the output at `/` of a separate output file system, written next to the copied assets. The cost is that the watcher may see `.cka` writes; that is accepted.
- **B1, read by the generators:** an `AssemblyMetadata` item in the csproj is the only place the source directory is declared. The generators read it from the compilation.
- **C2:** only `PhysicalFileSource` gets a logger.
- **Mount point and source directory are assembly metadata.** They are declared in the csproj, and generators and any other code read them from there.
  - `CapriKit.AssetSourceDirectory` is **required** for both generators. It replaces the JSON `contentRoot`, and a missing item is a generator error.
  - `CapriKit.AssetMountPoint` is optional. When it is missing, no `MountPoint` constant is generated (no empty string) and handles stay relative paths.
- The JSON configuration only holds settings specific to one generator: `targetNamespace` and, for AssetHandles, `includedExtensions`.
- The HLSL generator's `Configuration` class is renamed to `ShaderConfiguration`. Both configuration classes become public and move to the target namespace.

## Alternatives Considered

### A. Mapping the build output to `/Output`

Today `AssetManager` gets two file systems. A build is written to `id.Path + ".cka"` in the output file system, for example `/CapriKit.AssetLibrary/Shaders/X.hlsl.cka` ([AssetUtilities.cs](../../source/CapriKit.AssetPipeline/AssetUtilities.cs)). If the output file system only mounts `/Output`, that path no longer resolves to a mount, and every build fails with `FileNotFoundException`. So `/Output` needs a pipeline change.

| Option | What changes | Trade-off |
|---|---|---|
| **A1. One file system, output directory parameter (recommended)** | `AssetManager(logger, IVirtualFileSystem fileSystem, VirtualDirectoryPath outputDirectory, transcoders)`. A build goes to `outputDirectory + id.Path + ".cka"`. `HotReloadManager` watches `/` and skips events under the output directory. | One namespace for the whole game: `/CapriKit.AssetLibrary/...` is input and `/Output/...` is output. The builder already rejects overlapping physical roots, so the cache can never end up inside a source directory (TODO item 5 is then enforced, not just a convention). Costs one extra `FileSystemWatcher` for the output directory, whose events are thrown away. Input is no longer typed read-only. |
| A2. Two file systems, output mounted at `/Output` | Keep both parameters and add an output-root prefix in `ToEncodedFilePath`. | Smallest diff, but the output file system then contains nothing except `/Output`, so the prefix only adds a level of indirection. The clarity you are after only shows up if input and output are in the same tree. |
| A3. Keep output at `/` (status quo) | Nothing. | You rejected this for clarity. |

### B. Where an asset library records its source directory

You chose for every assembly to record its own source directory. There are two ways to do that.

| Option | How | Trade-off |
|---|---|---|
| B1. `AssemblyMetadata` in each csproj (your choice) | `<AssemblyMetadata Include="CapriKit.AssetSourceDirectory" Value="$(MSBuildProjectDirectory)\Assets" />`, read back through reflection with a string key. | A manual line in every asset library, which has to be kept in sync with the generator's `contentRoot` by hand. Reading it needs a type from the library as an anchor. |
| **B2. The generators emit it (recommended)** | The generator already computes `AbsoluteContentRoot` ([AssetHandleGenerator.cs:76-82](../../source/CapriKit.Generators.AssetHandles/AssetHandleGenerator.cs#L76-L82)). It emits `SourceDirectory` next to `MountPoint` in the public generated configuration class. | No csproj boilerplate. It can't drift from `contentRoot`, it is typed, and it is the "generated utility to mount the content" you asked for. Both generators emit it, so a library that uses both has it twice; it is the same value as long as both configurations use the same `contentRoot`. The absolute path of the build machine ends up in the assembly, but B1 does exactly the same. |

Both need the same runtime rule: use the source directory if it exists (development, hot reload), otherwise use the copied assets in `AppContext.BaseDirectory`.

### C. Logging `FileSystemWatcher` errors

| Option | How | Trade-off |
|---|---|---|
| C1. Logger on `VirtualFileSystem` (your wording) | `VirtualFileSystem.Builder` takes an `ILogger`. `IVirtualFileSystemWatcher` gets an error event, which `AggregateFileSystemWatcher` and `SubdirectoryWatcher` forward, and `VirtualFileSystem.Watch` subscribes to it to log. | Changes a public interface and three watcher implementations. The in-memory watcher never raises the event. |
| **C2. Logger on `PhysicalFileSource` (recommended)** | `new PhysicalFileSource(root, logger)`, with the logger optional. Its private watcher handles `FileSystemWatcher.Error` and logs it. | The error is logged where it happens, and there is no interface change. The caller already constructs the source when mounting it, so passing a logger costs nothing. |
