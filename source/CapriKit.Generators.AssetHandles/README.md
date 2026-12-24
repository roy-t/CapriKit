# CapriKit.Generators.AssetHandles

A source generator that generates a `VirtualFilePath` handle for each of your included assets, so that you can load them from a `CapriKit.IO.VirtualFileSystem` without typing paths. The project that uses the generator needs a reference to `CapriKit.IO`.

## Usage

Describe your content in your `.csproj` with these assembly metadata items:

```
<ItemGroup>
    <AssemblyMetadata Include="CapriKit.AssetSourceDirectory" Value="$(MSBuildProjectDirectory)\Assets" />
    <AssemblyMetadata Include="CapriKit.AssetMountPoint" Value="/$(MSBuildProjectName)" />
</ItemGroup>
```

- `CapriKit.AssetSourceDirectory` (required): the absolute path of the directory that contains your assets. Handles and namespaces are relative to this directory.
- `CapriKit.AssetMountPoint` (optional): the absolute virtual directory, starting with `/`, where the application mounts your assets. When it is defined, handles are absolute virtual paths that start with the mount point. When it is not defined, handles are paths relative to the source directory and the configuration class has no `MountPoint` member.

Create the configuration file `CapriKit.Generators.AssetHandles.json` that specifies:
- The namespace to generate the files in
- The extensions of file types that you want to generate handles for

```
{
  "targetNamespace": "CapriKit.AssetLibrary",
  "includedExtensions": [".blend", ".hlsl"]
}
```

Add the configuration file to your `.csproj`:
```
<ItemGroup>
    <AdditionalFiles Include="CapriKit.Generators.AssetHandles.json" />
</ItemGroup>
```

Add the assets to your `.csproj` file:
```
<ItemGroup>
    <AdditionalFiles Include="Assets\Shaders\BasicShader.hlsl" CopyToOutputDirectory="Always"/>
    ...
</ItemGroup>
```

In this example the handle of `BasicShader.hlsl` is the field `CapriKit.AssetLibrary.Shaders.BasicShader.hlsl` and its value is `/CapriKit.AssetLibrary/Shaders/BasicShader.hlsl` (or `Shaders/BasicShader.hlsl` without a mount point).

The generator also generates the class `AssetHandlesConfiguration` in the target namespace with the constants `TargetNamespace`, `SourceDirectory`, `MountPoint` (only when it is defined) and the list `IncludedExtensions`. Use them to mount your assets:

```
var fileSystem = new VirtualFileSystem.Builder()
    .Mount(AssetHandlesConfiguration.MountPoint, new PhysicalFileSource(AssetHandlesConfiguration.SourceDirectory))
    .Build();
```

`SourceDirectory` is the directory on the machine that built the project. Use the copied assets in the output directory when it does not exist, for example on another machine.

## Diagnostics

- `CGS405`/`CGS406`: the configuration file is missing or malformed.
- `CGS407`: `CapriKit.AssetSourceDirectory` is missing or not an absolute path, nothing is generated.
- `CGS408`: `CapriKit.AssetMountPoint` does not start with `/` or contains invalid characters, nothing is generated.
- `CGS409`: an asset is not in the source directory, it is skipped.
