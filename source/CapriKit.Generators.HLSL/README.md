# CapriKit.Generators.HLSL

A source generator that analyzes HLSL shader files and generates structs, input element descriptions and information on entrypoints to make it easier to use HLSL shaders from C#. See the official HLSL documentation on [MSDN](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-appendix) for information on the grammar and the [HLSL Specification Working Draft](https://microsoft.github.io/hlsl-specs/specs/1-Intro.html)

## Usage

Describe your content in your `.csproj` with the same assembly metadata items as `CapriKit.Generators.AssetHandles`:

```
<ItemGroup>
    <AssemblyMetadata Include="CapriKit.AssetSourceDirectory" Value="$(MSBuildProjectDirectory)\Assets" />
    <AssemblyMetadata Include="CapriKit.AssetMountPoint" Value="/$(MSBuildProjectName)" />
</ItemGroup>
```

- `CapriKit.AssetSourceDirectory` (required): the absolute path of the directory that contains your shaders. Namespaces and shader paths are relative to this directory.
- `CapriKit.AssetMountPoint` (optional): the absolute virtual directory, starting with `/`, where the application mounts your shaders. When it is defined, the `Path` of a shader is an absolute virtual path that starts with the mount point. When it is not defined, `Path` is relative to the source directory and the configuration class has no `MountPoint` member.

Create the configuration file `CapriKit.Generators.HLSL.json` with the namespace to generate the types in and add it, together with your shaders, to your `.csproj`:

```
{
  "targetNamespace": "CapriKit.AssetLibrary"
}
```

```
<ItemGroup>
    <AdditionalFiles Include="CapriKit.Generators.HLSL.json" />
    <AdditionalFiles Include="Assets\Shaders\BasicShader.hlsl" CopyToOutputDirectory="Always"/>
</ItemGroup>
```

Every shader becomes a class, `Assets\Shaders\BasicShader.hlsl` becomes `CapriKit.AssetLibrary.Shaders.BasicShader`. Its `Path` field is a `CapriKit.IO.VirtualFilePath`, so the project needs a reference to `CapriKit.IO`. The generator also generates the class `ShaderConfiguration` in the target namespace with the constants `TargetNamespace`, `SourceDirectory` and `MountPoint` (only when it is defined).

Shaders can only include shaders of the same project. Diagnostics `CGS407`, `CGS408` and `CGS409` are described in the README of `CapriKit.Generators.AssetHandles`.

## Implementation Details & Quirks

- HLSL defines every unmatched single character as an operator. For example `-4.0f` matches as `<operator><floating-point-number>`. The tokenizer follows this rule, but it means that you need to be mindful in parsers when trying to match number literals.
- The parser recognizes function with specific preceding pragmas as entry points and marks them so that the generator can generate properties and documenatation for them.
  - `#pragma VertexShader`
  - `#pragma PixelShader`
  - `#pragma ComputeShader`
- Similarly, structs preceded by `#pragma Input` are recognized and marked as vertex shader inputs and the generator generates input element descriptions for them.
- Since structs need explict layouts to follow all HLSL layout rules and to be able to generate the correct offsets in input element descriptions the generator has to parse all files and will regenerate everything if only one file changes.
