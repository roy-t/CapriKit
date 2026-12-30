# Builds caprikit_basisu.dll from the basis_universal submodule.
# Requires CMake and the Visual Studio C++ toolchain.
# Output: <repo>\.build\bin\caprikit_basisu\caprikit_basisu.dll
#
# Rerun this script after updating the basis_universal submodule.
param(
    [ValidateSet('Release', 'Debug')]
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$buildDir = Join-Path $repoRoot '.build\native\caprikit_basisu'
$outDir = Join-Path $repoRoot '.build\bin\caprikit_basisu'

# Find CMake: PATH first, then the default install location.
$cmake = (Get-Command cmake -ErrorAction SilentlyContinue)?.Source ?? 'C:\Program Files\CMake\bin\cmake.exe'
if (-not (Test-Path $cmake)) {
    throw "CMake not found on PATH or at '$cmake'. Install CMake first."
}

& $cmake -S $PSScriptRoot -B $buildDir -A x64
if ($LASTEXITCODE -ne 0) { throw 'CMake configure failed.' }

& $cmake --build $buildDir --config $Configuration
if ($LASTEXITCODE -ne 0) { throw 'CMake build failed.' }

New-Item -ItemType Directory -Force $outDir | Out-Null
Copy-Item (Join-Path $buildDir "$Configuration\caprikit_basisu.dll") $outDir -Force
Write-Host "caprikit_basisu.dll -> $outDir"
