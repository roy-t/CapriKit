# VFS follow-up: execution checklist

Goal: every asset library gets its own mount point in `CapriKit.Tests.Tool`, and hot reload keeps working. The decisions behind this list are in [egm_lite_alternatives.md](egm_lite_alternatives.md#decisions-2026-12-24).

## Assembly metadata (the contract)

Every project with content declares its content in its csproj. The generators read these items, and so can any other code.

| Item | Required | Meaning |
|---|---|---|
| `CapriKit.AssetSourceDirectory` | yes, for both generators | Absolute folder that holds the content. The generators compute handle paths and generated namespaces relative to it; it replaces the JSON `contentRoot`. |
| `CapriKit.AssetMountPoint` | no | Absolute virtual directory where the application mounts the content, such as `/CapriKit.AssetLibrary`. |

- **Not defined means not generated.** Without a mount point, handles stay relative paths and no `MountPoint` constant is generated.
- **Shared values.** Both generators read the same items, so they always agree on the source directory and the mount point.

## Change targets

### Shared generator code

- [ ] [ConfigUtils.cs](../../source/CapriKit.Generators.Shared/ConfigUtils.cs), or a new `AssetMetadata.cs` next to it.
  - Add `record AssetMetadata(string? SourceDirectory, string? MountPoint)`.
  - Add a provider that reads it through `context.CompilationProvider.Select(...)` from the `AssemblyMetadataAttribute`s of `Compilation.Assembly`.
  - The record's value equality keeps the incremental pipeline from regenerating on every edit.
  - Trim a trailing `/` from the mount point.
- [ ] [Reporters.cs](../../source/CapriKit.Generators.Shared/Reporters.cs): two new error diagnostics.
  - `CapriKit.AssetSourceDirectory` is missing.
  - `CapriKit.AssetMountPoint` does not start with `/`.
- [ ] [ConfigTypeGenerator.cs](../../source/CapriKit.Generators.Shared/ConfigTypeGenerator.cs): combine the configuration provider with the metadata provider, and change the hook to `GenerateConfigType(T config, AssetMetadata metadata)`.
  - When the source directory is missing, generate nothing.
  - Only the main generator reports the error, so it isn't reported twice.

### `CapriKit.Generators.AssetHandles`

- [ ] [GeneratorConfiguration.cs](../../source/CapriKit.Generators.AssetHandles/GeneratorConfiguration.cs): remove `ContentRoot` and `AbsoluteContentRoot`. The JSON keeps `targetNamespace` and `includedExtensions`.
- [ ] [AssetHandleGenerator.cs](../../source/CapriKit.Generators.AssetHandles/AssetHandleGenerator.cs): changes to the generated handles.
  - Read the metadata and report the new errors.
  - Compute relative paths from `SourceDirectory`.
  - Emit `public static readonly global::CapriKit.IO.VirtualFilePath <ext> = new("<path>")`. The path uses `/` and starts with `MountPoint + "/"` when a mount point is defined.
  - Namespaces stay based on the relative directory.
  - Handle comment: `Path to <relative path>`, because there is no `contentRoot` name anymore.
- [ ] [ConfigTypeGenerator.cs](../../source/CapriKit.Generators.AssetHandles/ConfigTypeGenerator.cs): `public static class AssetHandlesConfiguration` in `targetNamespace`.
  - Members: `TargetNamespace`, `SourceDirectory`, `IncludedExtensions`, and `MountPoint` only when defined.
  - `ContentRoot` is removed.

### `CapriKit.Generators.HLSL`

- [ ] [GeneratorConfiguration.cs](../../source/CapriKit.Generators.HLSL/GeneratorConfiguration.cs): remove `ContentRoot` and `AbsoluteContentRoot`. The JSON keeps only `targetNamespace`.
- [ ] [ShaderTypeGenerator.cs](../../source/CapriKit.Generators.HLSL/ShaderTypeGenerator.cs): read the metadata, report the errors, and use `SourceDirectory` as the base for relative paths and hint names.
- [ ] [ShaderClassBuilder.cs:36](../../source/CapriKit.Generators.HLSL/Builder/ShaderClassBuilder.cs#L36) and [ShaderClassBuilder.cs:86-97](../../source/CapriKit.Generators.HLSL/Builder/ShaderClassBuilder.cs#L86-L97): use the source directory for namespaces.
  - Change the `Path` field to `public static readonly global::CapriKit.IO.VirtualFilePath Path`, prefixed like the handles.
  - Entry point names stay `const string`.
- [ ] [ConfigTypeGenerator.cs](../../source/CapriKit.Generators.HLSL/ConfigTypeGenerator.cs): rename `Configuration` to `public static class ShaderConfiguration` in `targetNamespace` instead of `CapriKit.Generators.HLSL`.
  - Members: `TargetNamespace`, `SourceDirectory`, and `MountPoint` only when defined.

### Projects with content

- [ ] [CapriKit.AssetLibrary.csproj](../../source/CapriKit.AssetLibrary/CapriKit.AssetLibrary.csproj): metadata and copy layout.
  - Add `AssemblyMetadata` for `CapriKit.AssetSourceDirectory` = `$(MSBuildProjectDirectory)\Assets` and `CapriKit.AssetMountPoint` = `/$(MSBuildProjectName)`.
  - **Copy layout:** extend the existing `AdditionalFiles Update="Assets\**"` with a `Link` to `Assets\$(MSBuildProjectName)\<path relative to Assets>`. Fall back to `TargetPath` if `Link` is not honored; see the risks below.
  - Set `PackagePath` to `contentFiles\any\any\Assets\$(MSBuildProjectName)\<path relative to Assets>`.
  - Keep the explicit item list. A wildcard include would also pick up `Parts.blend1`, `Parts.stl` and the reference images.
- [ ] [CapriKit.AssetLibrary JSON files](../../source/CapriKit.AssetLibrary/CapriKit.Generators.AssetHandles.json): remove `contentRoot` from both configurations.
- [ ] [CapriKit.Geometry.csproj](../../source/CapriKit.Geometry/CapriKit.Geometry.csproj): add `CapriKit.AssetSourceDirectory` = `$(MSBuildProjectDirectory)\Blender`, without a mount point. Remove `contentRoot` from [its JSON](../../source/CapriKit.Geometry/CapriKit.Generators.AssetHandles.json). The copy of `Blender/export_ckt.py` stays as it is.
- [ ] [CapriKit.DirectX11.PBR.csproj](../../source/CapriKit.DirectX11.PBR/CapriKit.DirectX11.PBR.csproj): set it up as an asset library, the same way as AssetLibrary.
  - Analyzer references to both generators.
  - New file `Assets/Shaders/Placeholder.hlsl`, a comment and an empty function, added as `AdditionalFiles`.
  - Both JSON configurations: `targetNamespace` `CapriKit.DirectX11.PBR.AssetHandles` for handles and `CapriKit.DirectX11.PBR` for shaders, with `includedExtensions` `[".hlsl"]`.
  - Metadata, copy layout and packing as in AssetLibrary.

### `CapriKit.IO`

- [ ] [PhysicalFileSource.cs](../../source/CapriKit.IO/PhysicalFileSource.cs): logger for watcher errors.
  - Add a constructor parameter `ILogger? logger = null`. `Microsoft.Extensions.Logging.Abstractions` is part of the .NET 11 shared framework, so no package reference is needed.
  - The private watcher handles `FileSystemWatcher.Error` and logs the root directory and the exception.
- [ ] [InMemoryFileSource.cs](../../source/CapriKit.IO/InMemoryFileSource.cs): the simplest thread-safe version.
  - One lock around every method.
  - `OpenRead` returns a new read-only `MemoryStream` over a copy of the bytes.
  - `RaiseChange` runs after the lock has been released.
  - `CreateReadWrite` and `AppendWrite` still hand out the shared stream. Two simultaneous writers to the same file remain unsupported.

### Consumers

- [ ] [CKTModelTranscoder.cs:46](../../source/CapriKit.AssetPipeline.DirectX11/Models/CKTModelTranscoder.cs#L46): `ExportCkt.py.ToString()`. Geometry has no mount point, so the handle stays relative.
- [ ] [Services.cs](../../source/CapriKit.Tests.Tool/Console/Services.cs): mount `CapriKit.AssetHandles.AssetHandlesConfiguration` and the PBR configuration at their `MountPoint`.
  - The folder comes from a private `FindAssetSource(sourceDirectory, mountPoint)`: `SourceDirectory` if it exists, otherwise `AppContext.BaseDirectory/Assets/<mount point without />`.
  - The output stays a separate file system at `/` over `--content-output`.
- [ ] [CapriKit.Tests.Tool.csproj](../../source/CapriKit.Tests.Tool/CapriKit.Tests.Tool.csproj): project reference to `CapriKit.DirectX11.PBR`.
- [ ] [InteractiveCommand.cs](../../source/CapriKit.Tests.Tool/Console/InteractiveCommand.cs): remove `--content-input`.
- [ ] [launchSettings.json](../../source/CapriKit.Tests.Tool/Properties/launchSettings.json): remove `--content-input` from all three profiles.
- [ ] [SKILL.md](../../.claude/skills/robot/SKILL.md): remove `--content-input` from the command and the parameter table. Explain that sources come from the assembly metadata.

### Tests

These follow [the test guidelines](../../source/CapriKit.Tests/README.md).

- [ ] [SourceGeneratorAssertion.cs](../../source/CapriKit.Tests/TestUtilities/SourceGeneratorAssertion.cs): no change to the harness itself.
  - Generator tests add two sources through `WithSources`: an `[assembly: AssemblyMetadata(...)]` file, and a stub `namespace CapriKit.IO { public sealed class VirtualFilePath(string path); }`.
  - The harness compiles against `Net100` and cannot reference the net11 `CapriKit.IO`.
- [ ] [AssetHandleGeneratorTests.cs](../../source/CapriKit.Tests/Generators.AssetHandles/AssetHandleGeneratorTests.cs):
  - update `Execute` for `static readonly VirtualFilePath`;
  - add `Execute_WithMountPoint`, which expects the prefixed path;
  - add `Execute_MissingSourceDirectory`, which expects the error and no output.
- [ ] [ShaderTypeGeneratorTests.cs](../../source/CapriKit.Tests/Generators.HLSL/ShaderTypeGeneratorTests.cs): metadata instead of `contentRoot` in all cases, the new `Path` field, and one test with a mount point.
- [ ] [ConfigTypeGeneratorTests.cs](../../source/CapriKit.Tests/Generators.HLSL/ConfigTypeGeneratorTests.cs): expect `ShaderConfiguration` in the target namespace, with `SourceDirectory`. Add one test for `MountPoint`.
- [ ] [CKTModelParserTests.cs:11](../../source/CapriKit.Tests/Geometry/CKTModelParserTests.cs#L11) and line 41: mount `AssetHandlesConfiguration.MountPoint` over `AppContext.BaseDirectory/Assets/CapriKit.AssetLibrary` and read the handle through `OpenRead`. `Path.Combine` with a path starting with `/` would silently drop the base directory.
- [ ] [InMemoryFileSourceTests.cs](../../source/CapriKit.Tests/IO/InMemoryFileSourceTests.cs): add `OpenRead_IndependentReaders`. Reading the first stream does not move the second.

### Documentation

- [ ] [AssetHandles README](../../source/CapriKit.Generators.AssetHandles/README.md) and [HLSL README](../../source/CapriKit.Generators.HLSL/README.md):
  - `CapriKit.AssetSourceDirectory` is required, and a missing item is a build error;
  - `CapriKit.AssetMountPoint` is optional, and what is generated when it is missing;
  - the JSON fields that remain;
  - the members of the generated configuration class;
  - handles are `VirtualFilePath`s, so the project needs `CapriKit.IO`.
- [ ] [TODO.md](../../TODO.md): keep only the open items, Blender dependencies and XML documentation. Remove the parts this list implements, including the sentence about includes into another library.

## Verification

- [ ] `dotnet build CapriKit.slnx` gives 0 warnings and 0 errors. The full `dotnet test --project source/CapriKit.Tests/CapriKit.Tests.csproj` passes.
- [ ] `[⏳ ACK]` The generators see the csproj metadata. The handles in Tests.Tool start with `/CapriKit.AssetLibrary/`, which the robot log in the next item shows.
- [ ] Robot `RenderModelTest` (Debug) with a fresh `--content-output`: the log shows "Build and loaded" for `/CapriKit.AssetLibrary/...`, and the screenshot shows the container. Run it a second time to get "Loaded up-to-date".
- [ ] `[⏳ ACK]` Hot reload with the new mounts: start the robot with `--warmup 00:00:30` in the background, add a comment line to `ModelShader.hlsl` after about 10 seconds, then remove it again. The log must show `Detected change in file: /CapriKit.AssetLibrary/Shaders/ModelShader.hlsl` and "Hot-swapped".
- [ ] `[⚠️ UNVERIFIED]` Copy layout for project references: `.build/bin/CapriKit.Tests.Tool-Debug/Assets/CapriKit.AssetLibrary/` contains the 13 assets, and `Assets/CapriKit.DirectX11.PBR/Shaders/Placeholder.hlsl` exists.
- [ ] `[⚠️ UNVERIFIED]` Copy layout for NuGet: repeat the [Packaging consumer test](../Packaging/egm_lite_checklist.md#L113-L119) with `CapriKit.AssetLibrary` and `CapriKit.DirectX11.PBR` packed into the scratchpad.
  - The consumer's output contains `Assets/CapriKit.AssetLibrary/**` (13 files) and `Assets/CapriKit.DirectX11.PBR/Shaders/Placeholder.hlsl`.
  - The nupkg places them under `contentFiles/any/any/Assets/<project>/`.

## Unverified blind-spot risks

- `[⚠️ UNVERIFIED]` Whether `Link` is honored for `AdditionalFiles` with `CopyToOutputDirectory`, both in the project's own output and in the output of projects that reference it. If not, set `TargetPath` explicitly. The verification item above decides.
- `[⚠️ UNVERIFIED]` Whether `PackageCopyToOutput` keeps the deeper `contentFiles` path in the consumer's output. The NuGet test decides.
- `[⏳ ACK]` Whether `Compilation.Assembly.GetAttributes()` in the generator returns the SDK-generated `AssemblyMetadataAttribute`s. They are in a compiled `AssemblyInfo.cs` (seen in `.build/obj/CapriKit.AssetLibrary-Debug`); the build proves it.
- The `SourceDirectory` constant contains the build machine's absolute path. On another machine or in a shipped build it does not exist, and `FindAssetSource` falls back to the copied assets. That is accepted and intended.
- Existing caches hold builds under the old relative paths. They are rebuilt under `/CapriKit.AssetLibrary/...` and the old `.cka` files stay behind. Accepted: delete the cache by hand if you want it clean.

## Exclusions agreed before review

- Output under `/Output` and a separate `Cache` folder: rejected (A3). Builds stay next to the copied assets, and the watcher may see `.cka` writes.
- Absolute or cross-library `#include`s in the HLSL generator: libraries' shaders may not depend on each other.
- Watcher errors marking assets as stale in `HotReloadManager`: only logging (C2).
- No error event on `IVirtualFileSystemWatcher` and no logger on `VirtualFileSystem` (C1).
- Making the Blender script a VFS dependency (mounting Geometry): not done.
- `AssetManager` throwing when the input file system has no mounts: accepted.
- The `FileSystemWatcher.Error` path in `PhysicalFileSource` gets no unit test, because a buffer overflow cannot be triggered deterministically.
- XML documentation for the new public `CapriKit.IO` members and Blender's linked dependencies: stay in `TODO.md`.

---

### 🔍 Assumption Lifecycle Legend:

- `[⚠️ UNVERIFIED]`: Siloed external contract. Requires indisputable evidence to verify.
- `[⏳ ACK]`: Acknowledged assumption. Factual evidence unavailable; risk accepted and opaque-box empirical test strictly scheduled.
