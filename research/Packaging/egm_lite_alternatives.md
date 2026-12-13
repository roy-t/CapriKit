# Packaging: versioning alternatives

> **BLUF:** Keep one shared version for all packages (A). The shared number already does
> what a Maven BOM does: "use the same CapriKit version everywhere". NuGet has no native
> BOM. The closest equivalent is an MSBuild SDK package (C), which costs the most tooling.
> Move to C only if lockstep releases become a real burden.

---

## Alternatives Considered

Facts that hold for every option (verified with `dotnet pack CapriKit.slnx -c Release`):

- `dotnet pack` turns each `ProjectReference` into a package dependency with a minimum
  version (`>= the referenced project's version at pack time`). For example,
  `CapriKit.AssetPipeline.DirectX11` depends on `CapriKit.DirectX11 >= 0.1.0-alpha`.
- `ProjectReference`s to generators (`OutputItemType="Analyzer"`,
  `ReferenceOutputAssembly="false"`) do not become dependencies. Generators stay opt-in
  packages.
- Package `build/*.props` files are imported only after restore. A normal package therefore
  cannot supply versions for other packages the way a Maven BOM import does.

### A. Lockstep versioning (current `version.txt`) — recommended

All packages share one version, and each release publishes every package.

- Users pin once, for example `<CapriKitVersion>` in their `Directory.Packages.props`.
  Related packages without a dependency (for example `CapriKit.Generators.HLSL` next to
  `CapriKit.DirectX11`) are compatible when they have the same number.
- Vortice (3.8.3 for both packages in `Directory.Packages.props`) and
  `Microsoft.Extensions.*` (11.0.0) work this way.
- Needs no new tooling.
- Cost: packages that did not change get a new version anyway. A breaking change in one
  package bumps the major version of all of them.

### B. Independent versions and a metapackage (`CapriKit.All`)

Each project has its own version. A metapackage depends on exact versions (`[x.y.z]`) of
all packages.

- It is not a BOM. Referencing it adds every package as a dependency (Direct3D, Win32, the
  native basisu DLL) for a user who only wants `CapriKit.Collections`.
- Needs per-project version files, per-project bumps, and a way to detect which projects
  changed since the last release.

### C. Independent versions and an MSBuild SDK as the BOM (`CapriKit.Sdk`)

An SDK package (`<Sdk Name="CapriKit.Sdk" Version="..." />`) is resolved before
evaluation, so its props can add `PackageVersion` items for all CapriKit packages.

- This is the closest equivalent to a Maven BOM.
- `[⚠️ UNVERIFIED]` How it interacts with Central Package Management: a duplicate
  `PackageVersion` (NU1506) when the user overrides a version, and IDE support.
- Needs the same tooling as B, plus an SDK package that must be regenerated on every
  release.

### D. Independent versions and a documented compatibility table

Each README or the root README lists the package versions that were tested together, or
a ready-to-copy `Directory.Packages.props` snippet.

- Needs little tooling, but someone has to keep the table up to date by hand, and it is
  easy to forget.

### Publish workflow: how to require passing unit tests

> **BLUF:** Use G1. It reuses `unit-tests.yml` as a job in the publish workflow, which
> guarantees that the exact commit being published passed its tests, without querying
> GitHub. The cost is running the tests a second time.

#### G1. Reusable workflow — recommended

Add `workflow_call` to the triggers of `unit-tests.yml`. The publish workflow
(`workflow_dispatch`) runs it as a job with `uses: ./.github/workflows/unit-tests.yml`, and
the pack/push job declares `needs:` on that job.

- No API calls and no extra permissions are needed.
- It tests the same commit it publishes.
- Cost: the tests and the native basisu build run again (several minutes of CI time).

#### G2. Check for an earlier successful run

The first step of the publish workflow runs
`gh run list --workflow unit-tests.yml --commit $GITHUB_SHA --status success` and fails
when that returns nothing.

- This is the most literal reading of "after Unit Tests succeeded". The tests do not run
  twice.
- Needs `actions: read` permission and a small shell script. It fails if it is triggered
  while the test run is still in progress.

#### G3. Run automatically after the tests, then wait for approval

The workflow is triggered by `workflow_run` on "Unit Tests". Its job targets a GitHub
environment that requires a reviewer to approve it.

- Publishing still needs a manual click, but every push to `main` creates a pending
  deployment that has to be approved or rejected.
