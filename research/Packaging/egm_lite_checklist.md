# EGM-Lite checklist: packaging

Publish every library in this repository as its own NuGet package, from a GitHub Action.
Decisions are in [egm_lite_alternatives.md](egm_lite_alternatives.md):

- All packages share one version ([version.txt](../../version.txt)), option A.
- Project references become minimum-version (`>=`) dependencies.
- After a successful "Unit Tests" run on `main`, the workflow waits for approval through the
  `production` environment (G3).
- The push uses nuget.org trusted publishing.

## Review baseline

- Branch `feature/packaging`, starting commit `5fd771884063a5131346507d6012f50a9ac441e8`.
- Changes already in the working tree when work started, not part of this task:
  `source/CapriKit.Meta/Versions/BumpCommand.cs` (1 line, the user's own change), and
  `research/Packaging/` (these EGM files).

## Setup outside the repository (done by the user)

- [x] nuget.org trusted publishing policy: owner `roy-t`, repository `caprikit`, workflow
  `publish.yml`, environment `production`, scope "push new packages and package versions",
  glob `CapriKit.*`.
- [x] GitHub environment `production` with the user as required reviewer.
- [x] Secret `NUGET_USER` (nuget.org profile name) on the `production` environment.
- [x] Review fix [3]: the `production` environment only allows deployments from `main`
  (Deployment branches and tags). Without it, a manual run on a branch could change
  `publish.yml` and publish that branch's code after one approval.

## Review fixes (diff review 1)

- [x] [1] [DotNetManager.cs](../../source/CapriKit.Build/DotNetManager.cs#L42-L43): remove
  `--include-symbols` and `--include-source` from `Pack`. On the command line,
  `--include-symbols` overrides `IncludeSymbols=false` of the generators, so
  `CapriKit.Meta release` failed with NU5017 (reproduced). The build props now decide on
  symbols.
- [x] [2] [publish.yml](../../.github/workflows/publish.yml): add
  `concurrency: { group: publish, cancel-in-progress: false }` to the `push` job, so a newer
  run cancels an older run that is still pending, and a running push is never interrupted.
- [x] [4] [publish.yml:5](../../.github/workflows/publish.yml#L5): correct the comment. A
  manual run uses the file and code of the selected branch; only `workflow_run` always uses
  the file on `main`.
- [x] Verification: the solution builds; `dotnet pack` with the flags `DotNetManager.Pack`
  passes now (`--no-restore --no-build --configuration Release`) succeeds for the generators.
  Result: Release build has 0 errors; pack exit code 0 with 16 `.nupkg` and 13 `.snupkg`;
  `dotnet format --verify-no-changes` is clean for CapriKit.Build. The YAML was not linted
  locally (no YAML tool available); GitHub validates it on push.

## Changes

- [x] [CapriKit.Tests.Tool.csproj](../../source/CapriKit.Tests.Tool/CapriKit.Tests.Tool.csproj):
  add `<IsPackable>False</IsPackable>`. It is an application, and today `dotnet pack` packs
  it, so it would be published. Meta, Benchmarks and Tests already have this setting.
- [x] [CapriKit.Mathematics.csproj](../../source/CapriKit.Mathematics/CapriKit.Mathematics.csproj):
  remove `PrivateAssets=all` from `MathNet.Numerics`, and remove the
  `CopyLocalLockFileAssemblies` workaround. Today the package has no dependencies, yet the
  public `StudentTTest` calls `StudentT.CDF`
  ([StudentTTest.cs:113](../../source/CapriKit.Mathematics/StudentTTest.cs#L113)), so
  package users get a `FileNotFoundException`.
- [x] [CapriKit.AssetLibrary.csproj](../../source/CapriKit.AssetLibrary/CapriKit.AssetLibrary.csproj):
  pack the 13 asset files (the current `AdditionalFiles` under `Assets\`) as
  `contentFiles/any/any/Assets/...` with `PackageCopyToOutput=true`. A consumer then gets
  the same `Assets\...` layout in its output folder that the repository gets through
  `CopyToOutputDirectory`. Today the package contains only the dll, so the generated
  handles point to files that do not exist.
- [x] [Generators.Build.props](../../Generators.Build.props): add
  `<DevelopmentDependency>true</DevelopmentDependency>`. NuGet then adds
  `PrivateAssets=all` when a generator package is installed, so the generator does not
  become a dependency of the consumer's own package.
- [x] [README.md](../../README.md): add a short "Packages" section. It says that all
  CapriKit packages share one version and should be referenced with the same version, and
  which generator packages go with which library (`Generators.HLSL` and
  `Generators.AssetHandles` with DirectX11, AssetPipeline and AssetLibrary).
- [x] [Directory.Build.props](../../Directory.Build.props): add `IncludeSymbols=true` and
  `SymbolPackageFormat=snupkg`, and set `IncludeSymbols=false` in
  [Generators.Build.props](../../Generators.Build.props). Added during exec: on the command
  line, `--include-symbols` is a global property, and it fails for the generators with
  NU5017 because their symbol package would be empty (`IncludeBuildOutput=false`). The
  user chose this option over dropping symbol packages.
- [x] New `.github/workflows/publish.yml`, named "Publish":
  - **Triggers.** `workflow_run` on "Unit Tests" (`types: [completed]`,
    `branches: [main]`), plus `workflow_dispatch` (pack only, never push).
    `permissions: contents: read`.
  - **Job `pack`** (`windows-latest`).
    - Runs only for `workflow_dispatch`, or when the run that triggered it has
      `conclusion == 'success'` and `event == 'push'`. That filter skips pull request test
      runs.
    - Checks out `github.event.workflow_run.head_sha` (falling back to `github.sha`), with
      submodules recursive.
    - Then: `setup-dotnet` with `global.json`, `build.ps1` for basisu, and
      `dotnet pack CapriKit.slnx -c Release -o artifacts` (the build files turn on symbol
      packages).
    - Uploads `artifacts` as a workflow artifact.
  - **Job `push`** (`ubuntu-latest`).
    - `needs: pack`, `if: github.event_name == 'workflow_run'`,
      `environment: production`, `permissions: id-token: write`.
    - Downloads the artifact.
    - Gets a temporary key with `NuGet/login@v1` (`user: ${{ secrets.NUGET_USER }}`).
    - Pushes with
      `dotnet nuget push "*.nupkg" --source https://api.nuget.org/v3/index.json --api-key ${{ steps.login.outputs.NUGET_API_KEY }} --skip-duplicate`.
      `--skip-duplicate` skips versions that are already published.

## Verification

- [x] `dotnet build` and `dotnet test` on the solution pass. No C# logic changes, so no new
  unit tests are needed.
- [x] `dotnet pack CapriKit.slnx -c Release -o <scratchpad>` and inspect each nuspec:
  - no `CapriKit.Tests.Tool` package;
  - `CapriKit.Mathematics` depends on `MathNet.Numerics 5.0.0`;
  - `CapriKit.AssetLibrary` contains the 13 files under `contentFiles/any/any/Assets/` and
    a `<contentFiles>` entry with `copyToOutput="true"`;
  - all three `CapriKit.Generators.*` have `<developmentDependency>true</developmentDependency>`.
- [x] Consumer test in the scratchpad: a new `net11.0-windows` console project with a
  `nuget.config` whose only local source is the pack folder, and with `NUGET_PACKAGES` set
  to a scratchpad folder, so the user's global cache does not get `0.1.0-alpha` copies.
  - It references `CapriKit.AssetLibrary` and `CapriKit.Mathematics` `0.1.0-alpha`.
  - After `dotnet build`, the output contains `Assets\...` (13 files) and
    `MathNet.Numerics.dll`.
  - Result: passed. `StudentTTest` runs (p = 0.0734) and 13 asset files are in the output.
    Package source mapping took `CapriKit.*` only from the pack folder; third-party
    dependencies came from nuget.org.
- Pack result: 16 `.nupkg` files and 13 `.snupkg` files (none for the generators), exit
  code 0, no warnings.
- [ ] `[⏳ ACK]` After merging to `main` (user): start "Publish" through
  `workflow_dispatch`, download the artifact, and check the file list (16 `.nupkg` files plus
  `.snupkg` files). `workflow_run` and `workflow_dispatch` only work from the default branch,
  so this cannot be tested on `feature/packaging`.
- [ ] `[⏳ ACK]` First real publish (user): a push to `main`, then "Unit Tests" passes, then
  approve `production`, then check the packages on nuget.org. Fallback if the trusted
  publishing key fails: push once with a temporary API key and look into the cause.

## Unverified Blind-Spot Risks

- `[⚠️ UNVERIFIED]` Whether one temporary trusted publishing key works for several
  `dotnet nuget push` calls in one job. The docs only say it is valid for 1 hour; the first
  real publish shows it.
- `[⚠️ UNVERIFIED]` Whether `dotnet nuget push "*.nupkg"` also pushes the `.snupkg` files
  next to them with the same key. The dry-run artifact and the first publish show it.
- Verified: SDK pack honors `Pack`/`PackagePath`/`PackageCopyToOutput` metadata on
  `AdditionalFiles` items, the AssetLibrary package contains all 13 files with
  `copyToOutput="true"`.
- `[⚠️ UNVERIFIED]` Whether a job waiting for environment approval counts as pending for
  `concurrency`, so that a newer run cancels it. `[⏳ ACK]` test after merging: push twice
  to `main` in quick succession; only the newest Publish run may remain waiting.
- `[⏳ ACK]` Required reviewers on an environment are free only for public repositories;
  CapriKit is assumed to be public. The user has already configured the environment.
- `[⏳ ACK]` The generators are built against Roslyn 5.9.0. An older Visual Studio compiler
  may skip them with CS9057; the .NET 11 SDK has a new enough compiler.

## Accepted CONTEST rationales

- Diff review 1, [5]: the "Setup .NET" step in the `push` job stays. Without it the job
  depends on the `ubuntu-latest` image shipping a .NET SDK. `actions/setup-dotnet` is
  GitHub's own action and adds no meaningful risk next to the id-token.
- Diff review 1, part of [2]: `--skip-duplicate` stays. `dotnet nuget push` logs every
  skipped package, so a publish that pushed nothing is visible in the job log.

## Pre-review exclusions (agreed during critique)

- Separate versions per package, a metapackage or an MSBuild SDK as BOM: rejected, the
  shared version is kept (Q1).
- Exact dependency versions (`[x]`): minimum versions are acceptable before 1.0.0 (Q4).
- `ReleaseCommand` in CapriKit.Meta stays unchanged, a known duplicate of the workflow
  (Q7b). (`DotNetManager.Pack` is changed after all, see review fix [1].)
- The bug in `BumpCommand` where build metadata is only applied when `Prerelease` is set is
  out of scope.
- `CapriKit.Build` and `CapriKit.AssetLibrary` are published packages; Meta, Benchmarks,
  Tests and Tests.Tool are not.
- Two copies of `CapriKit.Generators.Shared.dll` (in HLSL and AssetHandles) are acceptable:
  with one shared version they are identical, and the same setup already works in the
  repository.

---

### 🔍 Assumption Lifecycle Legend:

- `[⚠️ UNVERIFIED]`: Siloed external contract. Requires indisputable evidence to verify.
- `[⏳ ACK]`: Acknowledged assumption. Factual evidence unavailable; risk accepted and
  opaque-box empirical test strictly scheduled.
