# TODO: assets from multiple projects in CapriKit.Tests.Tool

The old `ScopedFileSystem` has been replaced by the mount based `VirtualFileSystem` (see `source/CapriKit.IO/README.md`). For now `CapriKit.Tests.Tool` mounts the single `--content-input` directory (`CapriKit.AssetLibrary/Assets`) at `/`, which keeps the generated asset handles working unchanged. This file describes how to move to one mount per asset library, for example to add `CapriKit.DirectX11.PBR`, and which code changes that still needs.

## Target configuration

Every asset library gets its own virtual directory named after the project. The build cache gets a file system of its own.

```csharp
// Console/Services.cs
var input = new VirtualFileSystem.Builder()
    .Mount("/CapriKit.AssetLibrary", new PhysicalFileSource(FindAssetSource("CapriKit.AssetLibrary")))
    .Mount("/CapriKit.DirectX11.PBR", new PhysicalFileSource(FindAssetSource("CapriKit.DirectX11.PBR")))
    .Build();

var output = new VirtualFileSystem.Builder()
    .Mount(VirtualDirectoryPath.Root, new PhysicalFileSource(settings.ContentOutput))
    .Build();

services.AddAssetPipeline(input, output);
```

<!-- I like this idea, for clarity it is better to map output to /Output instead of root.  -->

- **Loading:** an `AssetId` such as `/CapriKit.DirectX11.PBR/Shaders/Pbr.hlsl` resolves to the PBR mount. Its build ends up in the output file system at the same virtual path plus `.cka`, so the cache mirrors the virtual layout and the libraries cannot overwrite each other's builds.
- **Hot reloading:** `HotReloadManager` watches `/` of the input file system. That one watcher covers every mount, through one `FileSystemWatcher` per physical directory. Events and recorded dependencies are both absolute virtual paths, so a change in either library's source directory finds the assets that depend on it. No extra configuration is needed.
- **Physical paths:** transcoders that need a file on disk, such as the Blender transcoder, call `TryGetPhysicalPath`. This works for every `PhysicalFileSource` mount and also records the file as a dependency.
- **Shader includes:** a relative `#include` resolves against the including file. An absolute include such as `#include "/CapriKit.AssetLibrary/Shaders/Includes/Gamma.hlsl"` reaches into another library at runtime. The HLSL generator does not understand this yet, see below.

<!-- I think the current HLSL generator doesn't understand absolute paths anyways (they won't work on other PC's) so that's not something we need to fix -->

### Finding the source directories (`FindAssetSource`)

Hot reloading only helps if the mounts point at the source directories in the repository, not at the copies in `bin`. Options:

1. **Command line:** replace `--content-input <PATH>` with a repeatable `--mount <VIRTUAL>=<PATH>` option (Spectre.Console supports array options). This is explicit, but `launchSettings.json` and the robot skill (`.claude/skills/robot/SKILL.md`) need one argument per library.
2. **Assembly metadata (recommended):** every asset library records its own source directory at build time:
   ```xml
   <ItemGroup>
     <AssemblyMetadata Include="CapriKit.AssetSourceDirectory" Value="$(MSBuildProjectDirectory)\Assets" />
   </ItemGroup>
   ```
   The tool reads it with `Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()`. If that directory does not exist, for example in a shipped build or on another machine, it falls back to the copied assets in `AppContext.BaseDirectory`, and hot reloading becomes a no-op. Only `--content-output` stays on the command line.

 <!-- I really like this idea of every assembly recording its own source directory like this, let's go with that! -->

## Code changes that are still needed (out of scope for the VFS migration)

1. **Work out how the two path generators fit the mount model.** Both `CapriKit.Generators.AssetHandles` (constants per asset file) and `CapriKit.Generators.HLSL` (the `Path` constant on every generated shader class) generate asset paths, and both were designed around one content root per project. Questions to answer before changing them:
   - Should a library know its own mount point at compile time, or should the application decide where a library is mounted? If the application decides, the generated paths have to stay relative and be combined with the mount point when an `AssetId` is created.   <!-- A library can not hard code its own mount point at compile time, however I like the idea of point 2 that the generators have a setting for the mount point, let's do that.  -->
   - Should both generators share one configuration, or one source of truth for the content root and mount point? Today each has its own JSON file with its own `contentRoot`. <!-- No, I want them to work individually from each other -->  
   - Should the generated handles be `VirtualFilePath`s (as `static readonly` fields) instead of `const string`s? <!-- yes move to virtual paths -->
   - Is it still useful that both generators emit a path for the same `.hlsl` file, or should one of them own it? <!-- Not a real problem, the user can configure which handles they want to emit, leave this as is -->

   Items 2 and 3 below are the concrete changes that follow from the current design.
2. **Generators emit virtual paths with a mount prefix.** `CapriKit.Generators.AssetHandles` and the `Path` constants that `CapriKit.Generators.HLSL` generates are relative to the library's `contentRoot`, for example `Shaders\BasicShader.hlsl`. `AssetId` resolves relative paths against `/`, so they only work while a library is mounted at `/`. Add a `mountPoint` setting, such as `"mountPoint": "/CapriKit.AssetLibrary"`, to both generator configurations and emit `/CapriKit.AssetLibrary/Shaders/BasicShader.hlsl`. <!-- YES! add the mountPoint setting and a generated utility property/constant that makes it easy to actually mounts the content at that mount point. -->
3. **HLSL generator and absolute includes.** `CapriKit.Generators.HLSL`'s `IncludeResolver` only resolves local includes against the `AdditionalFiles` of its own project. An absolute include that points into another library will be reported as missing, and its types will not be generated. <!-- That is OK, shaders from different sources (different assetlibrary like projects) are not allowed to depend on each other -->
4. **Copied assets collide in `bin`.** `CopyToOutputDirectory` copies every library's `Assets\**` to `bin\Assets\**`, and the NuGet `contentFiles` use `%(RelativeDir)`. Two libraries with the same relative file, such as `Shaders\Includes\Common.hlsl`, overwrite each other. Copy to `Assets\<ProjectName>\%(RecursiveDir)` instead, with `Link` or `LinkBase` and a matching `PackagePath`, so the copied layout matches the virtual layout. <!-- Good idea, let's try that, but review this thorougly because I want this to work both here in the .sln, but also when things are nuget packages -->
5. **Keep the build cache apart from the copied assets.** `--content-output` is `$(TargetDir)Assets`, the same directory the source assets are copied to. When a shipped build mounts that directory as input, the input and output overlap: hot reloading then sees every `.cka` write, though it ignores them because they are not dependencies. Use for example `$(TargetDir)Cache`. <!-- Good idea, make it so! -->
6. **Set up `CapriKit.DirectX11.PBR` as an asset library:** an `Assets` folder, `AdditionalFiles`, the generator configuration files and the analyzer references, as in `CapriKit.AssetLibrary.csproj`. <!-- Good idea, let's add a placeholder .text file and configure this library similarly, including the generatoring settings -->
7. **`FileSystemWatcher` errors are ignored.** When its buffer overflows the `Error` event fires and changes are lost silently. `PhysicalFileSource` should at least log this. `HotReloadManager` could treat it as "everything is stale". <!-- For now just pass the logger interface to a virtual file system and log the error, do not trigger the HotReloadManager -->
8. **Blender dependencies are incomplete.** Only the `.blend` file itself is recorded. Linked libraries and external textures that Blender loads by itself do not trigger a rebuild. <!-- Keep as todo, but not relevant right now -->
9. **`InMemoryFileSource` is not thread-safe.** It uses a plain `Dictionary`, and all readers share one stream per file. `AssetManager` encodes on the thread pool, so tests that write while a build is running could fail randomly. Use a lock or a `ConcurrentDictionary`, and hand out a new `MemoryStream` per `OpenRead`. <!-- Make this thread safe focussing on making the code as dumb as possible, I don't care about speed, the InMemoryFileSource is mostly there for unit tests and even then it is unlikely that it is accessed from multiple threads. So if just adding a ConcurrentDictionary will solve it that is great, but I'm also fine with a lock around each method or something simpler -->
10. **Input without mounts.** `AssetManager` throws `DirectoryNotFoundException` when the input file system has no mounts, because it watches `/`. <!-- This is fine -->
11. **XML documentation** for the new public members of `CapriKit.IO`: `VirtualFileSystem`, `IFileSource`, the file sources, `ScopedTo` and `FileRotator`. <!-- Let's wait with documentation for now, keep as todo item -->
