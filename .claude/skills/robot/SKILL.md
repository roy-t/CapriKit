---
name: robot
description: Run a DirectX 11 test scene from CapriKit.Tests.Tool unattended ("robot" mode) and read back its CPU/GPU timings, pipeline statistics, memory and allocation data (Results.json) and screenshots of the back buffer and depth buffer (PNG). Use it as a measurement and feedback loop when optimizing the performance of a scene, technique or the engine code it uses, when validating that a rendering technique produces the correct image, or when a change to CapriKit.DirectX11, CapriKit.AssetPipeline or the shaders in CapriKit.AssetLibrary needs to be verified on the GPU. Can also guide creating a new test scene when no existing scene exercises the code in question.
argument-hint: "[TestClass]"
allowed-tools: PowerShell(*CapriKit.Tests.Tool.exe*)
---

# CapriKit.Tests.Tool robot

`CapriKit.Tests.Tool` is a Win32 + DirectX 11 application with test scenes (classes implementing `ITestScreen` in `source/CapriKit.Tests.Tool/Tests`). Without a command it starts an interactive ImGui menu for a person. The `robot` command runs one scene without interaction, measures it and writes the results to disk, so you can use it to observe what the code actually does on the GPU instead of guessing.

## Build and run

Always run from the repository root in PowerShell. The executable is in `.build\bin\CapriKit.Tests.Tool-<Configuration>`.

```powershell
dotnet build source\CapriKit.Tests.Tool -c Release   # or -c Debug, see below
$bin = "$PWD\.build\bin\CapriKit.Tests.Tool-Release"
& "$bin\CapriKit.Tests.Tool.exe" robot RenderModelTest `
    --content-output "$bin\Assets" `
    --results-directory "$PWD\.build\robot\baseline" 2>&1 | Select-Object -Last 20
```

- A window (1024x1024) opens for the duration of the run, about warm-up + 10 seconds. Do not interact with it: the model scenes use a mouse-controlled camera and closing the window aborts the run.
- The console log is very verbose in Debug (every D3D object creation is logged), only look at the tail or search it for `Error`/`Exception`.
- **Release** for performance measurements. **Debug** for correctness: it enables the D3D11 debug layer, which turns every warning (invalid state, wrong bindings, leaks) into an exception. Debug timings are not representative.
- `.build` is git-ignored, so `.build\robot\<label>` is a good place for results. Use one directory per experiment (`baseline`, `after-change`, ...) so you can compare runs.
- `CapriKit.Tests.Tool.exe robot --help` lists the parameters.
- Source assets need no parameter: every asset library is mounted at its generated `MountPoint` (for example `/CapriKit.AssetLibrary`) from its `SourceDirectory` in `source\`, or from the copy in `<bin>\Assets\<library>` when that directory does not exist. Asset ids in the log therefore look like `/CapriKit.AssetLibrary/Shaders/ModelShader.hlsl`.

## Parameters

| Parameter | Required | Default | Meaning |
|---|---|---|---|
| `<TEST_CLASS>` | yes | | Class name of the scene, e.g. `ShaderTest`. |
| `--content-output <PATH>` | yes | | Where compiled assets are cached, use `<bin>\Assets`. |
| `--rebuild-assets` | no | off | Rebuild all assets, even if their cached builds are up-to-date. Use after changing a transcoder or the tools it uses. |
| `--warmup <DURATION>` | no | `00:00:05` | Time the scene runs before measuring, format `hh:mm:ss[.fffffff]`. A bare number means days. |
| `--results-directory <PATH>` | no | `AutomatedTestResults` | Output folder, created if missing. Relative paths resolve against the working directory. |
| `--renderdoc` | no | off | Load RenderDoc for frame captures. Only useful for a person, ignore it. |

## Available scenes

Look for available test scenes in the Tests folder. They are also registered in `source/CapriKit.Tests.Tool/Console/Services.cs` with `AddTest`.

## What a run does

1. Loads the scene's asset bundle (compiling assets if the cache is stale), then resolves the scene.
2. Renders frames with a fixed `elapsed` of 1/60 s, so animation is deterministic and independent of the frame rate. VSync is on. Scenes render with 8x MSAA into a float (`R16G16B16A16_Float`) target, and every frame ends with a post-process pass into a float display target (the scene's `PostProcess` effect, or a plain average of the samples) followed by a display pass that copies it to the back buffer. The robot always outputs SDR, even on an HDR monitor, so `ToneMappingTest` (Reinhard by default) renders as on an SDR display.
3. After `--warmup`, collects a CPU and a GPU sample every frame until both rolling windows are full (`PerformanceDataCollector.Capacity`, currently 512 frames).
4. Takes an exact allocation measurement over the whole measurement, writes `Results.json`, reads back the last rendered frame to `BackBuffer.png`, runs one extra post-process pass with the depth-visualization effect over the same frame for `DepthBuffer.png` and exits. The last frame is never presented.

The camera of the model scenes starts at distance 5 on the +Z axis, looking at the origin.

## Output

Each run **overwrites** the files in the results directory. If the window was closed early the run exits with code 0 without writing anything, so always check that `Timestamp` in `Results.json` is from your run.

### Results.json

All timing values are in milliseconds and summarize all `Frames` of the measurement.

| Field | Meaning |
|---|---|
| `TestClass`, `Timestamp`, `WarmUp` | Which scene ran, when, and how long it warmed up. |
| `Frames` | Number of frames the timing statistics are based on. |
| `CpuMilliseconds.<section>` | `Median`, `P99` (exceeded by 1% of the frames) and `Noise` (interquartile range p75 - p25) of the CPU time spent recording the frame. Excludes `Present`. |
| `GpuMilliseconds.<section>` | Same statistics for GPU time, measured with timestamp queries. Approximate, the GPU overlaps work at section boundaries. |
| `Pipeline.<section>` | D3D11 pipeline statistics of the last measured frame: vertices, primitives, and invocations per shader stage. `PixelShaderInvocations` includes pixels later rejected by the depth test, so it is a good overdraw indicator. |
| `CpuMemory` | Process memory as of the last frame. `PrivateMemorySize`, GC generation sizes, `Collections` and pause times are **since process start** (including asset loading and warm-up). `AllocatedBytesPerFrame` and `MainThreadAllocatedBytes` cover only the last frame. |
| `GpuMemory` | Local GPU memory used by the process and the budget before the OS starts swapping, in bytes. |
| `BytesAllocatedPerFrame` | Average managed allocations per frame over the last second or less. |
| `AllocatedBytes` | **Exact** managed allocations by all threads during the measurement. The best number to judge allocations, should be (close to) 0 for a steady-state render loop. Covers a few frames more than `Frames`. |

Sections: the robot profiles `Setup` (clearing and binding the scene targets), `Scene` (the test's `Render`) `PostProcess` (the full-screen post-process pass) and `Display` (the copy to the back buffer). Both full-screen passes run width × height pixel-shader invocations. To profile parts of a scene separately, the profilers in `Robot.cs` would need extra sections and the scene would need to call `EndSection`; that is a code change to discuss with the user first.

### BackBuffer.png

The final color image, sRGB, opaque, 1024x1024. Read it with the Read tool to inspect it.
### DepthBuffer.png

RGBA visualization of the reverse-Z depth buffer, averaged over the MSAA samples: black is cleared/far, geometry runs from white at the near plane (0.01) to grey (about 99/255) at a distance of 10 or more. The range is fixed, so shades can be compared between runs. Scenes that do not use a depth state (like `ShaderTest`) produce a black image.

## Failures

- Exit code `-1` and an `Error: ...` line: an exception, e.g. `No keyed service for type` for an unknown `<TEST_CLASS>`, a failed asset compilation, or (in Debug) a D3D11 debug layer warning. Search the log for the message.
- The log repeats "Loading asset bundle ... x/y" without progress: an asset of the scene's bundle cannot be loaded, check the asset ids in its bundle factory.

## Using the robot as a feedback loop

Prefer measurements over reasoning about performance or correctness. Tell the user which runs you did and show the relevant numbers or images.

### Optimizing a scene, technique or engine code
1. Build Release and record a baseline in its own results directory. Run it 2-3 times: if the medians differ by more than their `Noise`, the machine is not stable enough and small differences are meaningless.
2. Make one change at a time, rebuild, run into a new directory.
3. Compare `Median` and `P99` of CPU and GPU, `Pipeline` counts and `AllocatedBytes`. Only report an improvement when the difference is clearly larger than `Noise` and repeatable.
4. Check `BackBuffer.png` after every change: a faster scene that renders something different is not an optimization.

Interpretation hints: CPU time much larger than GPU time means the frame is CPU bound (draw call overhead, state changes, uploads, allocations); the reverse means GPU bound (look at `PixelShaderInvocations` for overdraw, vertex counts, shader cost). Time spent waiting in `Present` is not included in either.

### Validating the correctness of a technique
1. Build Debug so the debug layer validates every API call.
2. Run the scene, the run must exit 0 and produce fresh results.
3. Inspect `BackBuffer.png` and `DepthBuffer.png` and compare them to what the technique should produce. Use `Pipeline` statistics as sanity checks (e.g. expected vertex count, a triangle covering half of a 512x512 area gives 131072 pixel shader invocations).
4. For subtle differences, compare images from two runs pixel by pixel with a small script instead of relying on visual inspection.

### General performance work
Use `AllocatedBytes` and `CpuMemory.Collections` to find managed allocations in the render loop, `GpuMemory` for resource leaks or growth, and the CPU/GPU timings as a regression check after refactoring code in CapriKit.DirectX11 or related libraries.

## Creating a new test scene

When no scene exercises the code you need to measure or validate, add one. This is a code change, so keep it small, tell the user and follow the code guidelines in `CLAUDE.md`.

1. Add a class in `source/CapriKit.Tests.Tool/Tests` that implements `ITestScreen` (`Title`, `Render(DeviceContext, float elapsed)`, `Dispose`). Use `ShaderTest` as the example for a scene with its own geometry and `RenderModelTest` / `AModelTest` for a model with a camera. Dependencies (`Device`, `SwapChain`, `TurnTableCamera`, ...) are constructor-injected.
2. If the scene needs assets, define a bundle record and a static `CreateBundleFactory()` that requests them with `AssetBundleBuilder`, and inject the bundle with `[FromKeyedServices(nameof(YourTest))]`.
3. New assets go in `source/CapriKit.AssetLibrary/Assets`. Its generators create strongly typed handles: shaders become classes such as `ModelShader` with `Path`, `Vs`, `Ps`, constant buffer structs and input element descriptions; other files get handles in `CapriKit.AssetHandles` (e.g. `CapriKit.AssetHandles.Models.Parts.blend`).
4. Register the scene in `Services.Build` with `services.AddTest<YourTest>()` or `services.AddTest<YourTest, YourBundle>(YourTest.CreateBundleFactory())`. The `<TEST_CLASS>` argument is the class name.
5. Draw ImGui only in the optional `DrawGui` member, never in `Render`: only the interactive mode calls `DrawGui`, the robot has no ImGui context. See `ToneMappingTest`. Keep the scene deterministic: derive animation from the `elapsed` parameter, not from wall-clock time or input.
6. To change how the scene is resolved to the back buffer (e.g. tone mapping), return an `IPostProcess` from the optional `PostProcess` member. Its pixel shader must follow the binding contract documented on `IPostProcess`.
7. Run it in Debug first to validate, then in Release to measure.
