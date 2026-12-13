# CapriKit
_Roy Triesscheijn's collection of code libraries_

![Unit tests](https://github.com/roy-t/CapriKit/actions/workflows/unit-tests.yml/badge.svg)

- [GitHub](https://github.com/roy-t/)
- [Blog](https://roy-t.nl)
- [Mastodon](https://mastodon.social/@roytries) (rarely used)
- [LinkedIn](https://www.linkedin.com/in/roy-triesscheijn/)

> [!NOTE]
> After cloning this repository, clone the required submodules using:
> ```pwsh
> git submodule update --init --recursive
> ```
> And build the native basisu code once using:
> ```pwsh
> & .\source\CapriKit.SuperCompressed\basis_universal\build.ps1
> ```



## Goal

I have been writing code since 2003. I started in Visual Basic 6 and I switched to C#  in 2007. Since then I have written an incredible amount of code. But, most of that code was barely tested and sits in forgotten repositories.

With CapriKit I try to organize what I write in a more reusable set of libraries with better documentation and test coverage. For myself, and maybe for others. Most of the code is focussed on game engine development as that is my favorite hobby.

I greatly enjoy the craft of programming but I make some use of AI tools for chores, maintenance and prototyping, for more information see: [Responsible use of AI](RESPONSIBLE_USE_OF_AI.md).

## Packages
Each library is published as a separate NuGet package. All packages share one version number, always reference CapriKit packages with the same version, for example:

```xml
<PackageVersion Include="CapriKit.DirectX11" Version="$(CapriKitVersion)" />
<PackageVersion Include="CapriKit.Generators.HLSL" Version="$(CapriKitVersion)" />
```

The source generators are separate packages that are not a dependency of any library:
- `CapriKit.Generators.HLSL` generates structs, input element descriptions and entry point information for HLSL shaders, use it with `CapriKit.DirectX11`.
- `CapriKit.Generators.AssetHandles` generates constants with the relative path to asset files, use it with `CapriKit.AssetPipeline`.

Packages are published by the `Publish` workflow after the `Unit Tests` workflow succeeds on `main` and the deployment to the `production` environment is approved. Versions that already exist on NuGet are skipped.

## How to Build, Run, Test and Lint
In general you can use the standard .net commands. For example, when using PowerShell. 

```pwsh
# build the solution
dotnet build
```

```pwsh
# run all tests or a single test
dotnet test     
dotnet test --treenode-filter /Assembly/Namespace/Class/Method
```
for example, to run all tests in the `LightweightChannelTests` test class
```
dotnet test --treenode-filter "/*/CapriKit.Tests.Concurrency.Primitives/LightweightChannelTests/*"
```

```pwsh
# formatting according to .editorconfig
dotnet format   # format code
```

```pwsh
# running an individual project
dotnet run --project <the project>
```

For native C and C++ libraries (like the `basis_universal` submodule) I use `cmake` and PowerShell based build scripts.

> [!WARNING]
> These examples assume you are using `PowerShell`. When using Git Bash the `/` characters are silently converted to `\`, making the commands fail. Use powershell or set `MSYS_NO_PATHCONV=1` to work around this problem.

> [!NOTE]
> This project uses non-standard output directories. See the `.build` directory in the root of this repository. This keeps all source code in the `source` folder clean.

There is a command line utility called `CapriKit.Meta` that assist in publishing in a consistent way. It also contains utilities to run benchmarks and to compare if those results significantly differ from previous versions. Build the project in `DEBUG` mode and run it from `.build\bin\CapriKit.Meta-Debug\CapriKit.Meta.exe`.
