# MSAA Render Target and Post-Process Pipeline for CapriKit.Tests.Tool

*   **Author:** Roy Triesscheijn
*   **Status:** Proposed
*   **Date:** 2026-12-09

--------------------------------------------------------------------------------

## Overview

CapriKit.Tests.Tool is the demo and test application for the CapriKit DirectX 11 engine. It runs test scenes interactively (`GameLoop`) and unattended for measurements (`Robot`). Today every scene draws straight into the window's back buffer.

This design puts a fixed step between the scene and the screen:

1. The scene draws into an off-screen image with 8 samples per pixel (8x MSAA) and 16-bit float color, plus a matching 8-sample depth buffer.
2. A full-screen post-process pass reads all color and depth samples and writes one final color per pixel to the back buffer.
3. ImGui draws on top.

A post-process effect is a small `IPostProcess` object that wraps a complete pixel shader. The default effect averages the samples and changes nothing else, so scenes look the way they do today apart from smoother edges. It is the only effect written as an inline C# string, so it is available on the very first frame. Every other effect, such as tone mapping, is a regular shader asset in CapriKit.AssetLibrary that a test screen can supply. The reusable parts live in CapriKit.DirectX11, next to the existing ImGui code. A thin `FrameRenderer` in the tool makes `GameLoop` and `Robot` run the same frame.

## The Problem

The test scenes are the main way to see and measure what the engine does, but they show an incomplete picture:

*   **Jagged edges.** There is no anti-aliasing. Every triangle edge aliases, which makes screenshots hard to judge and hides whether a technique's own output is clean.
*   **No place for whole-image effects.** Tone mapping, exposure, debug visualizations (such as showing depth) and other effects that work on the finished image have nowhere to run. Each would have to be bolted onto a scene's own shaders.
*   **No headroom for lighting values above 1.** The back buffer stores 8 bits per channel. Any value above 1.0 is clipped before an effect could map it back into range.
*   **Two copies of the frame setup.** `GameLoop.cs:73-77` and `Robot.cs:74-77` each create their own depth buffer, clear, bind the back buffer and set the viewport. Any change to how a frame is set up has to be made twice, and the robot can drift from what the interactive tool shows. The robot's measurements are only useful if they measure the pipeline you look at.
*   **The robot's depth image depends on CPU readback.** `DepthStencilBuffer.ReadDepth` copies a single-sample depth texture to the CPU. That stops working as soon as depth has multiple samples.

The proposed solution renders every scene into an 8x MSAA float target and always finishes the frame with one post-process pass. Both loops share one class that owns this frame setup. The robot gets its depth image by running the post-process pass a second time, with a depth-visualization effect, over the measured frame and reading the back buffer, the same way it already reads color.

## Goals

*   Every test scene renders with 8x MSAA, in both `GameLoop` and `Robot`.
*   Every frame ends with exactly one post-process pass that writes to the back buffer. No hardware resolve (`ResolveSubresource`) is used.
*   With the default effect, `BackBuffer.png` from a robot run differs from today's only along triangle edges.
*   A test screen can replace the default effect with its own `IPostProcess`, without touching `GameLoop`, `Robot` or `FrameRenderer`.
*   Every post-process effect is a complete pixel shader that follows one documented binding contract: scene color at t0 and scene depth at t1, both as `Texture2DMS`.
*   Only the default effect is an inline C# string, compiled at startup like `ImGuiEffect`. Every other effect is a regular shader asset in CapriKit.AssetLibrary.
*   Both routes are proven in this change. The default effect, which only averages, is a C# string. A tone-mapping effect is an AssetLibrary shader with two curves, applied to each sample before averaging: Reinhard and Krzysztof Narkowicz's ACES approximation. Only a new `ToneMappingTest` screen uses it, and it switches curves through an ImGui window. All existing tests keep the default effect.
*   Post-process shaders can read scene depth. A depth-visualization effect, also an AssetLibrary shader, is the first one that does.
*   `GameLoop` and `Robot` share one frame setup (targets, clearing, resizing, post-process) and use the same profiler sections: Setup, Scene and PostProcess, plus Gui in `GameLoop`.
*   ImGui colors are unchanged, because ImGui draws after the post-process pass.
*   The robot still writes `Results.json`, `BackBuffer.png` and `DepthBuffer.png`.
*   Debug builds raise no Direct3D debug-layer warnings during a frame. Today any warning throws (`InfoQueueSubscription.cs:44-54`).
*   The new CapriKit.DirectX11 code has happy-path tests in `CapriKit.Tests`.

## Non-Goals

*   Fallback for devices that do not support 8x MSAA for `R16G16B16A16_Float` or `D32_Float`. They throw at startup.
*   Choosing the highest supported sample count per machine.
*   Effects that read neighboring pixels, such as blur or bloom, or chains of more than one effect.
*   A shared HLSL include for the post-process sample loop or bindings. Each effect declares its own inputs and writes its own loop.
*   Effects other than the default written as inline C# strings.
*   Reworking the split between `IScene` and `ITestScreen`, or running the robot through a scene. This is a separate, later work item.
*   ImGui in robot runs.
*   Comparing new `Results.json` timings with baselines recorded before this change.
*   Unit tests for `FrameRenderer`, which lives inside the tool executable.
*   CPU readback of the MSAA depth buffer.

## Open Questions

*   **Pixel-shader-only asset files (unverified)**: The post-process assets contain only a `#pragma PixelShader` function and a `cbuffer`, and use `Texture2DMS`. They have no vertex shader and no `#pragma Input` struct. It is not yet confirmed that the HLSL generator and `PixelShaderTranscoder` accept such a file. Step 1 of the implementation is a spike that confirms this. If it fails, the generator or transcoder fix becomes part of this change, and the plan must be revised before step 2.

Resolved during drafting:
*   **`IScene` hook**: `IScene` gets the same default member as `ITestScreen`, and `MainScene` passes on the current test's effect.
*   **Sample count in `Results.json`**: Not recorded. Old and new reports differ by their section names.
*   **Depth image range**: Fixed constants in `Robot`: near = 0.01 (the near plane of `AModelTest.cs:58` and `TextureTest.cs:124`) and maximum distance = 10.
*   **Bundle for the depth-visualization effect**: A bundle keyed `Robot`, which `Robot` waits for like a test bundle.
*   **Test screen for tone mapping**: A new `ToneMappingTest` screen that draws colors above 1.0.
*   **Default path** (reconsidered 2026-12-09): stays the inline averaging shader. A hardware resolve and copy cannot gamma-encode a float target; see Alternative P.
*   **Tone-mapping curves** (2026-12-09): one AssetLibrary shader supports Off, Reinhard and ACES, selected through a constant buffer. The `IPostProcess` class that holds the selection lives in the tool. `ToneMappingTest` picks the curve through an ImGui window. `RenderInstancedModelTest` and all other existing tests keep the default effect.
*   **ImGui in robot mode** (2026-12-09): the robot has no ImGui context, so `ToneMappingTest` draws its window only when `ImGui.GetCurrentContext()` is not null. The robot runs it with ACES.
*   **Depth visualization** (2026-12-09): kept, with its shader in CapriKit.AssetLibrary.

## Critical User Journeys (CUJs)

### CUJ 1: Look at a test scene interactively

*   **Given**: The tool runs in interactive mode on a GPU that supports 8x MSAA for `R16G16B16A16_Float` and `D32_Float`.
*   **When**: The loading screen finishes and a test scene is shown.
*   **Then**: The scene has smooth triangle edges, its colors match what it showed before this change, and the ImGui menu and panels look unchanged. The performance panel lists Setup, Scene, PostProcess and Gui sections.

### CUJ 2: Measure a test with the robot

*   **Given**: A robot run for one test class.
*   **When**: The robot finishes its warm-up and measurement.
*   **Then**: `Results.json` contains the Setup, Scene and PostProcess sections. `BackBuffer.png` shows the scene with smooth edges. `DepthBuffer.png` shows a grey depth image: black where nothing was drawn, lighter for closer geometry. In a Debug build the run raises no debug-layer exceptions.

### CUJ 3: Give a test its own post-process effect

*   **Given**: A pixel shader asset in CapriKit.AssetLibrary that follows the post-process binding contract, loaded through the test's own bundle.
*   **When**: The test screen returns an `IPostProcess` that wraps the shader.
*   **Then**: The pass runs that effect instead of the default for this test only, in both interactive mode and robot runs. Editing the shader file hot-reloads it like any other shader asset.

### CUJ 4: Resize the window

*   **Given**: The tool runs in interactive mode.
*   **When**: The user resizes, maximizes or restores the window.
*   **Then**: The scene targets are recreated at the new size before the next frame, the old ones are disposed first, and nothing is recreated while the window is minimized.

### CUJ 5: Compare tone-mapping curves

*   **Given**: The tool runs in interactive mode with `ToneMappingTest` selected.
*   **When**: The user picks Off, Reinhard or ACES in the test's ImGui window.
*   **Then**: The next frame uses the chosen curve. With Off, the bright bands clip to white or full color. With Reinhard and ACES, they roll off smoothly, each with its own contrast and saturation.

## Technical Plan (Architecture)

### Frame flow

```text
           FrameRenderer.BeginScene                    FrameRenderer.EndScene
          ┌────────────────────────┐               ┌──────────────────────────────┐
 frame ──►│ resize check           │    scene      │ PostProcessPass.Apply        │    ImGui     Present
          │ clear color + depth    │──► draws ────►│  t0 = scene color (8x MS)    │──► (GameLoop ──► / readback
          │ bind MSAA color+depth  │    into MSAA  │  t1 = scene depth (8x MS)    │    only)       (Robot)
          │ viewport + scissor     │    targets    │  effect.PixelShader          │
          └────────────────────────┘               │  draw 3 vertices → back buffer│
                                                   │  unbind t0, t1               │
                                                   └──────────────────────────────┘
   Profiler sections:   Setup                  Scene                PostProcess          Gui
```

Each frame has three owners:
*   **`FrameRenderer`** (tool) owns the scene targets and the order of the frame.
*   **The scene or test screen** only draws into whatever is bound.
*   **`PostProcessPass`** (CapriKit.DirectX11) owns every binding and state change of the post-process step.

ImGui draws after the pass, into the back buffer the pass left bound.

### Components in CapriKit.DirectX11

**`RenderTarget`** (exists). An MSAA color texture with a render target view and a shader view. Only its debug names change: the views currently take their name from the texture (`RenderTarget.cs:32,35`).

**`DepthStencilBuffer`** (changed). It already has a `sampleCount` parameter and a support check on `D32_Float`. The texture becomes `R32_Typeless` with the `DepthStencil | ShaderResource` bind flags. It gets an explicit depth view (`D32_Float`) and shader view (`R32_Float`), each using the multisampled view dimension when `sampleCount > 1`. It implements `IShaderResourceView`. `ReadDepth` is deleted: it cannot read a multisampled texture, and its only caller (`Robot.cs:102`) goes away.

**`IPostProcess`** (new). The contract for a post-process effect:

```csharp
// Illustrative API, not final code
public interface IPostProcess
{
    IPixelShader PixelShader { get; }
    void SetConstants(DeviceContext context); // bind constant buffers at b0 and up; empty for most effects
}
```

The XML documentation of `IPostProcess` states the binding contract every effect pixel shader must follow:
*   **Inputs:** `Texture2DMS<float4> SceneColor : register(t0)` and `Texture2DMS<float> SceneDepth : register(t1)`.
*   **Shader signature:** `float4 PS(float4 position : SV_POSITION) : SV_Target`. Use `int2(position.xy)` with `Load(pixel, sampleIndex)`.
*   **MSAA aware:** every effect, including the default, reads the `Texture2DMS` inputs and handles all samples of each pixel. It reads the sample count with `GetDimensions` and never hard-codes it.
*   **Depth:** reverse-Z, where 0 means far or cleared.
*   **Colors:** scene color is linear. The output is linear and is gamma-encoded when written to the back buffer.
*   **Free slots:** constant buffers from b0. No samplers are bound.
*   **Ownership:** the pass binds and unbinds all inputs. An effect never touches t0, t1 or the render target.

**`PostProcessPass`** (new). Constructed once with the `Device`. In its constructor it compiles two inline HLSL strings, the same way `ImGuiEffect` does (`ImGuiEffect.cs:14-16`):
*   a full-screen-triangle vertex shader that builds the triangle from `SV_VertexID`
*   the default pixel shader, which loads every color sample and returns their average

It exposes the default as `Default` (an `IPostProcess`). One method runs the pass:

```text
Apply(context, RenderTarget color, DepthStencilBuffer depth, IRenderTargetView output, Rectangle viewport, IPostProcess? effect)
  1. OM: bind output with no depth stencil
  2. RS: viewport and scissor = viewport
  3. SetupFullScreenTriangle(vs, CullNone, (effect ?? Default).PixelShader, BlendStates.Opaque, DepthStencilStates.None)
  4. PS: t0 = color, t1 = depth; effect.SetConstants(context)
  5. Draw(3)
  6. PS: unbind t0 and t1
```

Step 1 also removes the scene's depth buffer from the output stage, so reading depth in step 4 raises no hazard warning. Step 6 keeps the inputs from being bound as shader resources when the next frame binds them as render targets. Unbinding uses the existing null path in `PixelShaderContext.SetShaderResource` (`PixelShaderContext.cs:38-41`). The parameter becomes nullable (`IShaderResourceView?`) so callers do not need `null!`. `output` is any `IRenderTargetView`, so tests can render into a 1-sample `RenderTarget` instead of a swap chain.

### Components in CapriKit.AssetLibrary

Two new pixel-shader-only assets that follow the contract. Each file is also registered as `AdditionalFiles` in `CapriKit.AssetLibrary.csproj`, like the existing shaders.
*   **`Shaders/ToneMapShader.hlsl`**: loads each sample and applies the curve picked by a constant at b0 to it, then averages. The curves are:
    *   Off: the sample as is, which matches the default effect
    *   Reinhard: `c / (1 + c)`
    *   ACES: Narkowicz's fitted curve, `saturate(c * (2.51c + 0.03) / (c * (2.43c + 0.59) + 0.14))`

    Tone mapping each sample before averaging keeps bright edges anti-aliased.
*   **`Shaders/DepthVisualizationShader.hlsl`**: loads the depth samples and turns them into grey:
    *   converts each sample to view distance as `near / depth`
    *   maps the distance to grey using a fixed maximum distance, with closer geometry lighter
    *   outputs black for depth 0
    *   takes `near` and the maximum distance from a constant buffer at b0

### Components in CapriKit.Tests.Tool

**`FrameRenderer`** (new). Registered as a singleton. It holds:
*   a `SampleCount = 8` constant
*   the `SwapChain`
*   one `PostProcessPass`
*   the current `RenderTarget` (`R16G16B16A16_FLOAT`, 8x) and `DepthStencilBuffer` (8x)

Its methods:
*   **`BeginScene(context)`**:
    *   If the targets' size differs from `SwapChain.Width`/`Height` and the size is not zero, it disposes the old targets and creates new ones. This pulls the size from the swap chain, so neither loop needs resize code for the targets.
    *   It clears color to linear CornflowerBlue and depth to 0. This is the same as `SwapChain.Clear` today, which is deleted.
    *   It binds the targets and sets the viewport and scissor to `SwapChain.Viewport`.
*   **`EndScene(context, IPostProcess? effect)`**: calls `PostProcessPass.Apply` with the swap chain as output. The back buffer stays bound for ImGui.
*   **`Dispose`**: disposes the targets and the pass, never an effect.

**`ITestScreen`** (changed). Gains `IPostProcess? PostProcess => null;`. A test that wants its own effect overrides it and owns the effect's lifetime.

**`IScene`** (changed). Gains the same default member. `MainScene` returns the current test's `PostProcess`, `LoadingScene` and `DefaultScene` keep the default, and `GameLoop` passes `currentScene.PostProcess` to `EndScene`.

**`DepthVisualization`** (new, `IPostProcess`). Wraps the depth-visualization pixel shader asset and a constant buffer holding `near` and the maximum distance. `Robot` creates it with the fixed values near = 0.01 and maximum distance = 10. `SetConstants` writes and binds that buffer at b0.

**`PixelShaderPostProcess`** (new, CapriKit.DirectX11). An `IPostProcess` for any effect without constants. It wraps an `IPixelShader` and has an empty `SetConstants`. It does not own the shader. The default effect and the depth test effect in `PostProcessPassTests` use it.

**`ToneMapping`** (new, `IPostProcess`, tool only). Wraps the tone-mapping shader asset and a constant buffer holding the selected curve. `Method` is an enum with the values Off, Reinhard and Aces, and defaults to Aces. `SetConstants` writes and binds the buffer at b0.

**`ToneMappingTest`** (new test screen). Draws horizontal bands of colors whose linear values run from 0 to about 8, using `BasicShader`. It owns a `ToneMapping` effect around the shader from its own bundle and returns it as `PostProcess`. In `Render`, it draws a small ImGui window with one radio button per curve, but only when `ImGui.GetCurrentContext()` is not null. The robot never creates an ImGui context, so it always runs this test with ACES.

**`GameLoop`** (changed). Replaces its own depth buffer, `SwapChain.Clear`, back-buffer binding and viewport setup (`GameLoop.cs:73-77`) with `FrameRenderer.BeginScene`/`EndScene`. GPU sections become Setup, Scene, PostProcess and Gui. CPU sections become Setup, Scene, PostProcess, Gui and Present. `HandleResize` keeps resizing the swap chain and ImGui, but no longer recreates depth.

**`Robot`** (changed). Uses the same `FrameRenderer` and the sections Setup, Scene and PostProcess. After writing `Results.json` and `BackBuffer.png` it runs the post-process pass again with the `DepthVisualization` effect over the same scene targets, which still hold the measured frame. It does not render the scene again, so both images show the same frame. It reads the back buffer again with `SwapChain.ReadBackBuffer` and writes it as `DepthBuffer.png` (RGBA). `WriteDepth` is deleted.

### Asset bundles

The default effect needs no assets. Test effects come from the test's own bundle, which `Robot` already waits for and `LoadingScene` already includes, because every bundle registered through `AddBundle` is part of the `IEnumerable<AssetBundle>` that `LoadingScene` tracks.

The depth-visualization shader belongs to no test. It goes into a bundle registered with `services.AddBundle(nameof(Robot), ...)`, and `Robot` waits for it the same way it waits for the test bundle. Interactive mode also loads this bundle through the loading screen, but does not use it yet.

### Binding rules this design depends on

*   Scene targets are bound only between `BeginScene` and `EndScene`.
*   The back buffer is bound only by `PostProcessPass.Apply`. `OM.SetRenderTargetToBackBuffer` stays public, but nothing in the tool calls it any more.
*   Shader resources t0 and t1 are bound only inside `Apply`.
*   An `IPostProcess` sets only its own constant buffers.

## Alternatives Considered

### Alternative A: MSAA directly on the swap chain

*   **Pros**: No extra textures and no resolve step. The back buffer itself has 8 samples.
*   **Cons**: Not possible with the flip-model swap chain (`SwapEffect.FlipDiscard`, `SwapChain.cs:136`), which requires a sample count of 1. Going back to a blt-model swap chain would lose tearing support and FlipDiscard's presentation behavior.
*   **Reason for Rejection**: Rejected by author: flip-model swap chains cannot have more than one sample.

### Alternative B: Hardware resolve, then copy to the back buffer

*   **Pros**: Least code. `ResolveSubresource` into a single-sample sRGB texture, then `CopyResource` into the back buffer, needs no shaders.
*   **Cons**: Gives no place for post-processing. Tone mapping or any other effect would need a shader pass anyway.
*   **Reason for Rejection**: Rejected by author: every frame should go through a post-process shader.

### Alternative C: Hardware resolve into a single-sample texture that the effect samples

*   **Pros**: Effects stay simple. They sample a normal `Texture2D` and never deal with samples.
*   **Cons**: The average is taken before the effect runs. With tone mapping, one very bright sample dominates the average, so bright edges alias again. Depth cannot be resolved with `ResolveSubresource` at all.
*   **Reason for Rejection**: Rejected by author: per-sample tone mapping needs the samples, so effects read `Texture2DMS`.

### Alternative D: 8-bit `R8G8B8A8_UNorm_SRgb` scene target

*   **Pros**: Half the memory of `R16G16B16A16_Float` (about 32 instead of 64 bytes per pixel at 8x).
*   **Cons**: Colors are quantized twice, once into the scene target and once into the back buffer. Values above 1.0 are clipped, which removes the input tone mapping needs.
*   **Reason for Rejection**: Rejected by author: no headroom for tone mapping.

### Alternative E: Highest supported MSAA level per machine

*   **Pros**: Best edge quality each GPU can offer.
*   **Cons**: The sample count, and with it memory use and GPU time, changes per GPU and driver. Robot results from two machines stop being comparable. Gains above 4x are small.
*   **Reason for Rejection**: Rejected by author: a fixed 8x keeps robot results comparable.

### Alternative F: ImGui drawn into the scene target

*   **Pros**: No change to where ImGui draws.
*   **Cons**: Post-processing would also process the GUI, so tone mapping would change its colors. ImGui would also pay for 8x MSAA it does not need.
*   **Reason for Rejection**: Rejected by author: ImGui draws on the back buffer after the pass.

### Alternative G: Robot depth image through CPU readback of the MSAA depth buffer

*   **Pros**: Keeps today's min..max contrast stretch in `Robot.WriteDepth`.
*   **Cons**: A multisampled texture cannot be copied to a staging texture. It needs an extra shader pass into a single-sample target first, which is more than about 10 lines.
*   **Reason for Rejection**: Rejected by author: replaced by the depth-visualization effect, read back through the existing `SwapChain.ReadBackBuffer`.

### Alternative H: Default effect as an asset with a readiness gate

*   **Pros**: All post-process shaders live in one place and all get hot reload.
*   **Cons**: AssetLibrary shaders load asynchronously and `GameLoop` starts on `LoadingScene`, so the pass would have no shader on the first frames. Both loops would need a per-frame check that skips the pass until the asset is ready.
*   **Reason for Rejection**: Rejected by author: the default effect is an inline C# string compiled at startup, like `ImGuiEffect`.

### Alternative I: All effects as inline C# strings

*   **Pros**: No asset loading for any effect, and no bundle for the depth-visualization shader.
*   **Cons**: No hot reload, HLSL inside C# strings, and a second way of writing shaders next to the asset pipeline.
*   **Reason for Rejection**: Rejected by author: only the default is inline; every other effect is a regular AssetLibrary shader. This reverses a decision from the brainstorm (`concepts_brief.md`), where asset effects were rejected because of asynchronous loading. That reason does not hold for test effects, because a test's bundle has finished loading before the test renders (`Robot.cs:39-47`).

### Alternative J: Effects as one per-sample HLSL function with a shared entry point

*   **Pros**: Each effect is a few lines. The sample loop, the register bindings and the sample count live in one place.
*   **Cons**: The default effect (C# string, compiled through an `InMemoryFileSystem`) and asset effects (compiled by the asset pipeline from `Assets/Shaders/`) cannot see each other's source. The shared part must exist twice or needs wiring across projects. It also limits effects to per-sample work.
*   **Reason for Rejection**: Rejected by author: each effect is a complete pixel shader that follows a documented binding contract. This reverses the brainstorm's choice of a per-sample function.

### Alternative K: Shared `PostProcess.hlsl` include, copied into the default string

*   **Pros**: Asset effects reuse one include for bindings and the sample loop, with no build wiring.
*   **Cons**: Two copies of the contract. A change to a register or the sample handling in one copy does not show up as an error, only as wrong output.
*   **Reason for Rejection**: Rejected by author in favor of complete pixel shaders (Alternative J).

### Alternative L: One shared include served to both compilers

*   **Pros**: One source of truth for the contract.
*   **Cons**: Needs untested wiring across projects (linked or embedded file, or an extra file in the asset pipeline's file system). It may break hot reload of the include.
*   **Reason for Rejection**: Rejected by author in favor of complete pixel shaders (Alternative J).

### Alternative M: Override as a bare `IPixelShader`

*   **Pros**: Smallest API. A test returns a shader and nothing else.
*   **Cons**: No place to document the contract on the type a test author implements, and no way for an effect to bind its own constants, such as exposure or the depth-visualization range.
*   **Reason for Rejection**: Rejected by author: effects implement `IPostProcess`.

### Alternative N: Deferring the shader-readable depth buffer and the effect hook

*   **Pros**: Smaller first change. No current shader needs depth or values above 1.0.
*   **Cons**: The robot would lose `DepthBuffer.png`, and the tone-mapping route would stay unproven.
*   **Reason for Rejection**: Rejected by author: the depth-visualization effect needs depth now and is useful for debugging.

### Alternative O: Running the robot through `IScene` or the loading scene

*   **Pros**: One code path for scenes in both loops.
*   **Cons**: Pulls the rework of the `IScene` / `ITestScreen` split into this change.
*   **Reason for Rejection**: Rejected by author for now: that split is a separate, later work item. `FrameRenderer` and shared profiler sections are enough to make both loops run the same frame.

### Alternative P: Default path as a hardware resolve and copy (reconsidered 2026-12-09)

*   **Pros**: No default shader. The hardware does the averaging.
*   **Cons**:
    *   `ResolveSubresource` only accepts identical formats, so the float target can only be resolved into another float texture.
    *   `CopyResource` cannot copy float16 into the `R8G8B8A8_UNorm` back buffer, and it never applies sRGB encoding.
    *   Getting linear float onto the gamma-encoded back buffer therefore always takes a draw.
    *   A shader-free path only works with an `R8G8B8A8_UNorm_SRgb` scene target, so `FrameRenderer` would need two target formats, chosen per effect before the scene draws.
    *   A hybrid of hardware resolve plus a small copy shader still needs an inline shader and an extra texture.
*   **Reason for Rejection**: Rejected by author: the default stays the inline averaging shader.

### Alternative Q: ACES on `RenderInstancedModelTest`

*   **Pros**: Tone mapping shows on a real model scene instead of test bands.
*   **Cons**: Changes an existing test's baseline image. If its shader never outputs values above 1.0, ACES only changes contrast and saturation and proves nothing about HDR handling.
*   **Reason for Rejection**: Rejected by author: all existing tests keep the default effect, and `ToneMappingTest` lets the curves be compared.

### Alternative R: A separate GUI hook on `ITestScreen`

*   **Pros**: Keeps ImGui calls out of `Render`, so the robot can never reach them.
*   **Cons**: Adds another default member to `ITestScreen` and makes the `IScene` / `ITestScreen` split more awkward before its rework.
*   **Reason for Rejection**: Rejected by author: `ToneMappingTest` guards its window with `ImGui.GetCurrentContext()`.

### Alternative S: `ToneMappingTest` for interactive mode only

*   **Pros**: No guard code.
*   **Cons**: The tone-mapping shader is never checked by a Debug robot run.
*   **Reason for Rejection**: Rejected by author: the robot runs the test with ACES.

--------------------------------------------------------------------------------

## Non-Functional Requirements

*   **GPU memory**: 8x `R16G16B16A16_Float` color uses 64 bytes per pixel, and 8x `D32_Float` depth uses 32 bytes per pixel. That is about 96 MiB at the robot's 1024×1024, about 190 MiB at 1920×1080, and about 760 MiB at 4K. On resize, the old targets are disposed before the new ones are created, so the two sizes never exist at the same time.
*   **GPU time**: Every frame pays for 8x MSAA in the scene and one full-screen pass that loads 8 color samples per pixel, or 8 depth samples for the depth effect. The PostProcess section makes this cost visible in both loops. Robot results recorded before this change are not comparable.
*   **Rollback**: All changes are confined to CapriKit.DirectX11, CapriKit.AssetLibrary, the tool and the robot skill documentation. Reverting the change restores the old frame setup. The only persisted output that changes is `Results.json`, whose section names change.

--------------------------------------------------------------------------------

### Future Improvements

*   **Rework the `IScene` / `ITestScreen` split**: one scene concept for both loops would remove the `PostProcess` pass-through in `MainScene` and could let the robot run through the same scene code as `GameLoop`.
*   **Depth image range per test**: if fixed constants give unreadable depth images, move the near plane and maximum distance to the test screens.
*   **Effects that read neighboring pixels, or chains of effects**: blur, bloom or FXAA after tone mapping need a single-sample intermediate target or more than one pass.
*   **Interactive depth view**: the depth-visualization effect could become a menu option in `MainScene` for debugging.

--------------------------------------------------------------------------------

## Detailed Implementation Plan

Steps are ordered so the solution builds, and the tool starts, after each step. Paths are relative to the repository root. File entries are numbered File 1 to File 24 across all steps.

### Step 0: Baseline

On the unmodified code, run the robot in Release for `ShaderTest` and `RenderModelTest`, as described in `.claude/skills/robot/SKILL.md`. Copy their results directories aside. The image check in the Verification Plan compares against them.

### Step 1: Spike — pixel-shader-only asset files

Before any other change, confirm that a file with only a `cbuffer`, a `Texture2DMS` declaration and a `#pragma PixelShader` function works. Add `ToneMapShader.hlsl` (File 9) together with its csproj entry (File 11), then:
*   build `CapriKit.AssetLibrary`, and check that the generated `ToneMapShader` class has `Path`, `Ps`, a `Constants` struct with a `Method` field, and `ConstantsRegister`
*   in a throwaway test, compile the file's text with `ShaderCompiler.CompilePixelShader`, the same path `PixelShaderTranscoder.cs:15` uses, and check that it compiles without warnings

If the spike fails, stop and revise this plan.

### Step 2: CapriKit.DirectX11

Shaders must compile without warnings, because `ShaderCompiler` treats warnings as errors (`ShaderCompiler.cs:106-111`). Sample loops use a `uint` counter to match `GetDimensions`.

#### File 1. `source/CapriKit.DirectX11/RenderTarget.cs` (Modify)

*   **Type / Scope**: C# library class.
*   **Proposed Changes**:
    *   Name the render target view and shader view after the views themselves (`DebugName.For(RenderTargetView, ...)`, `DebugName.For(ShaderResourceView, ...)`) instead of after `Texture`, so the three objects are distinguishable in RenderDoc.
    *   Add `internal ID3D11Texture2D ID3D11Texture2D => Texture;`, so tests can read a 1-sample target back with `StagingBuffer2D`.

#### File 2. `source/CapriKit.DirectX11/DepthStencilBuffer.cs` (Modify)

*   **Type / Scope**: C# library class.
*   **Proposed Changes**:
    *   Create the texture as `R32_Typeless` with `BindFlags.DepthStencil | BindFlags.ShaderResource`. Keep the existing `sampleCount` parameter and the support check on `D32_Float`.
    *   Create the depth view with an explicit description: format `D32_Float`, dimension `Texture2DMultisampled` when `sampleCount > 1`, otherwise `Texture2D`.
    *   Create a shader view with an explicit description: format `R32_Float`, the matching multisampled or 2D dimension, and one mip level for the 2D case.
    *   Implement `IShaderResourceView` and give the shader view its own debug name.
    *   `Dispose` also disposes the shader view. In Debug, a leaked view throws through `ReportLiveObjects` when the device is disposed.
    *   `ReadDepth` stays until Step 6. Copying from `R32_Typeless` to its `R32_Float` staging texture stays within one format family, so it keeps working for the single-sample buffer the robot uses until then.

#### File 3. `source/CapriKit.DirectX11/PostProcessing/IPostProcess.cs` (Create)

*   **Type / Scope**: Public interface, namespace `CapriKit.DirectX11.PostProcessing`.
*   **Proposed Changes**:
    *   Members: `IPixelShader PixelShader { get; }` and `void SetConstants(DeviceContext context)`.
    *   The XML documentation states the binding contract from the Technical Plan: t0 color and t1 depth as `Texture2DMS`, the shader signature, reading the sample count with `GetDimensions`, reverse-Z depth, linear in and linear out, constant buffers from b0, no samplers, and that the pass owns all bindings.
    *   It also states that the creator of an effect owns and disposes it, and that the pass never disposes an effect.

#### File 4. `source/CapriKit.DirectX11/PostProcessing/PixelShaderPostProcess.cs` (Create)

*   **Type / Scope**: Public sealed class.
*   **Proposed Changes**:
    *   `PixelShaderPostProcess(IPixelShader pixelShader)` implements `IPostProcess`, with an empty `SetConstants`.
    *   It is not `IDisposable` and never disposes the shader. Asset shaders belong to their bundle, and the default shader belongs to `PostProcessPass`.

#### File 5. `source/CapriKit.DirectX11/PostProcessing/PostProcessPass.cs` (Create)

*   **Type / Scope**: Public sealed class, `IDisposable`.
*   **Proposed Changes**:
    *   The constructor `PostProcessPass(Device device)` compiles two inline HLSL strings with `ShaderCompiler.CompileVertexShader` / `CompilePixelShader`, using a new `InMemoryFileSystem`, as in `ImGuiEffect.cs:14-16`:
        *   a vertex shader that turns `SV_VertexID` 0..2 into one triangle covering the screen and outputs only `SV_POSITION`
        *   the default pixel shader, which reads `SceneColor` (t0) as `Texture2DMS<float4>`, gets the sample count with `GetDimensions`, sums `Load(int2(position.xy), i)` over all samples and returns the sum divided by the count
    *   `public IPostProcess Default { get; }` is a `PixelShaderPostProcess` around the default pixel shader.
    *   `public void Apply(DeviceContext context, RenderTarget color, DepthStencilBuffer depth, IRenderTargetView output, Rectangle viewport, IPostProcess? effect = null)` resolves `var active = effect ?? Default` and runs the six steps from the Technical Plan:
        1. `context.OM.SetRenderTarget(output)` with no depth.
        2. `context.RS.SetViewport(viewport)` and `context.RS.SetScissorRect(viewport)`.
        3. `context.SetupFullScreenTriangle(vs, RasterizerStates.CullNone, active.PixelShader, BlendStates.Opaque, DepthStencilStates.None)` (exists, `DeviceContextExtensions.cs:31`).
        4. `PS.SetShaderResource(0, color)`, `PS.SetShaderResource(1, depth)`, then `active.SetConstants(context)`.
        5. `context.Draw(3)`.
        6. `PS.SetShaderResource(0, null)` and `PS.SetShaderResource(1, null)`.
    *   `Dispose` disposes the vertex shader and the default pixel shader only.

#### File 6. `source/CapriKit.DirectX11/Contexts/PixelShaderContext.cs` (Modify)

*   **Type / Scope**: C# library class.
*   **Proposed Changes**: Change the `SetShaderResource` parameter to `IShaderResourceView?`. The existing null branch (`PixelShaderContext.cs:38-41`) already unbinds the slot, so callers no longer need `null!`.

#### File 7. `source/CapriKit.DirectX11/README.md` (Modify)

*   **Type / Scope**: Documentation.
*   **Proposed Changes**: Add a short "Post-processing" section:
    *   `PostProcessPass` draws a full-screen triangle from an MSAA `RenderTarget` and `DepthStencilBuffer` into any render target.
    *   Effects implement `IPostProcess`, and the binding contract is documented there.
    *   The pass owns all bindings and unbinds its inputs, because CapriKit throws on every debug-layer warning in Debug builds.

#### File 8. `source/CapriKit.Tests/DirectX11/PostProcessing/PostProcessPassTests.cs` (Create)

*   **Type / Scope**: TUnit tests in namespace `CapriKit.Tests.DirectX11.PostProcessing`, `[NotInParallel("DirectX")]`, windowless `Device` as in `StagingBuffer2DTests.cs`. Declares `private struct HalfColor { public Half R, G, B, A; }` for readback, because `StagingBuffer2D<T>` reads one `T` per pixel (`StagingBuffer2D.cs:32-42`).
*   **Proposed Changes**:
    *   **`Apply`**:
        *   Arrange: create an 8x `RenderTarget` (`R16G16B16A16_FLOAT`, 16×16) and clear it to (0.25, 0.5, 2.0, 1.0). Create an 8x `DepthStencilBuffer` and a 1-sample `R16G16B16A16_FLOAT` `RenderTarget` as output.
        *   Act: `Apply` with the default effect.
        *   Assert: `StagingBuffer2D<HalfColor>` reads back exactly (0.25, 0.5, 2.0, 1.0) for every pixel. All values are exact in half precision. This covers the MSAA float target, the inline shaders and the t0 binding. Averaging of different samples is covered by the robot image check.
    *   **`Apply_ReadsDepth`**:
        *   Arrange: an inline test effect, compiled with `ShaderCompiler` and wrapped in `PixelShaderPostProcess`, that writes the averaged depth sample to red. Clear depth to 0.5.
        *   Act: `Apply` with the test effect.
        *   Assert: red reads exactly 0.5 for every pixel.
        *   This covers the typeless depth texture, its shader view and the t1 binding.
    *   Both tests end with `device.LogMessages()`, so a debug-layer warning throws inside the test.

### Step 3: CapriKit.AssetLibrary

#### File 9. `source/CapriKit.AssetLibrary/Assets/Shaders/ToneMapShader.hlsl` (Create)

*   **Type / Scope**: HLSL pixel shader asset.
*   **Proposed Changes**:
    *   Declares `Texture2DMS<float4> SceneColor : register(t0)`, `cbuffer Constants : register(b0) { uint Method; float3 Padding; }` and one `#pragma PixelShader` function `PS(float4 position : SV_POSITION) : SV_Target`.
    *   For each sample, applies the curve to `rgb`:
        *   `Method` 0 (Off): the sample unchanged
        *   1 (Reinhard): `c / (1 + c)`
        *   2 (ACES): Narkowicz's fit with a 0.6 input exposure: `c *= 0.6; saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14))`. Linear 8 maps to about 0.98, so the brightest band does not clip.
    *   Averages the results and returns alpha 1.
    *   A comment cites Narkowicz, "ACES Filmic Tone Mapping Curve" (2016), including the 0.6 exposure, and points to `IPostProcess` for the binding contract.

#### File 10. `source/CapriKit.AssetLibrary/Assets/Shaders/DepthVisualizationShader.hlsl` (Create)

*   **Type / Scope**: HLSL pixel shader asset.
*   **Proposed Changes**:
    *   Declares `Texture2DMS<float> SceneDepth : register(t1)` and `cbuffer Constants : register(b0) { float Near; float MaxDistance; float2 Padding; }`.
    *   For each sample: depth 0 gives 0, which is the black background. Otherwise it computes `distance = Near / depth` and `grey = lerp(1.0, 0.125, saturate(distance / MaxDistance))`, so geometry at the near plane is white and geometry at or beyond `MaxDistance` is grey (about 99/255 after sRGB encoding).
    *   It averages over all samples and returns `float4(grey, grey, grey, 1)`.

#### File 11. `source/CapriKit.AssetLibrary/CapriKit.AssetLibrary.csproj` (Modify)

*   **Type / Scope**: Build configuration.
*   **Proposed Changes**: Add `AdditionalFiles` entries with `CopyToOutputDirectory="Always"` for `Assets\Shaders\ToneMapShader.hlsl` and `Assets\Shaders\DepthVisualizationShader.hlsl`, next to the existing shaders. The generator only sees files listed here (`ShaderTypeGenerator.cs:33-34`).

### Step 4: CapriKit.Tests.Tool — frame renderer and hooks

#### File 12. `source/CapriKit.Tests.Tool/FrameRenderer.cs` (Create)

*   **Type / Scope**: Internal sealed class, `IDisposable`, registered as a singleton.
*   **Proposed Changes**:
    *   Fields and constructor:
        *   `public const int SampleCount = 8;`
        *   The constructor `FrameRenderer(Device device, SwapChain swapChain)` creates a `PostProcessPass`, and creates the targets at the swap chain's size: `RenderTarget` with `TextureFormat.R16G16B16A16_FLOAT` and `SampleCount`, plus `DepthStencilBuffer` with `SampleCount`.
    *   `BeginScene(DeviceContext context)`:
        *   If the targets' size differs from `SwapChain.Width`/`Height` and both are above zero, dispose the old targets and create new ones.
        *   Clear color with `context.Clear(color, c.R, c.G, c.B, c.A)`, where `c = Colors.CornflowerBlue.ToLinear()`. Clear depth to 0 with `context.Clear(depth)`. That overload also sets the stencil flag (`DeviceContext.cs:94-97`). If the Debug run reports this as a warning on `D32_Float`, add a `DeviceContext.ClearDepth(IDepthStencilView, float)` that clears depth only.
        *   `context.OM.SetRenderTarget(color, depth)`, then set the viewport and scissor to `SwapChain.Viewport`.
    *   `EndScene(DeviceContext context, IPostProcess? effect)` calls `pass.Apply(context, color, depth, swapChain, swapChain.Viewport, effect)`.
    *   `Dispose` disposes the targets and the pass. The DI container disposes the `FrameRenderer`. It depends on `Device`, so the container disposes it before the device.

#### File 13. `source/CapriKit.Tests.Tool/Tests/Framework/ITestScreen.cs` (Modify)

*   **Type / Scope**: Internal interface.
*   **Proposed Changes**: Add `IPostProcess? PostProcess => null;`, with a one-line comment: null means the default effect, and the test owns any effect it returns.

#### File 14. `source/CapriKit.Tests.Tool/GameLoop.cs` (Modify)

*   **Type / Scope**: Interactive loop, plus `IScene` and `DefaultScene`, which are defined in this file.
*   **Proposed Changes**:
    *   `IScene` gains `IPostProcess? PostProcess => null;`.
    *   `GameLoop` injects `FrameRenderer` and drops the `depth` field, its creation, disposal and recreation in `HandleResize`.
    *   Profilers: `GpuProfiler(Device, "Setup", "Scene", "PostProcess", "Gui")` and `CpuProfiler("Setup", "Scene", "PostProcess", "Gui", "Present")`.
    *   Frame order:
        1. `FrameRenderer.BeginScene` replaces `SwapChain.Clear`, `SetRenderTargetToBackBuffer` and the viewport and scissor calls; end Setup.
        2. `currentScene.Update`; end Scene.
        3. `FrameRenderer.EndScene(context, currentScene.PostProcess)`; end PostProcess.
        4. `Gui.Render`; end Gui.
        5. `UnsetRenderTargets`, `EndFrame` and `Present` as today.

#### File 15. `source/CapriKit.Tests.Tool/MainScene.cs` (Modify)

*   **Type / Scope**: Internal class.
*   **Proposed Changes**: Implement `PostProcess` as the current test's `PostProcess` when `currentTestIndex` is in range, otherwise null.

#### File 16. `source/CapriKit.Tests.Tool/Console/Services.cs` (Modify)

*   **Type / Scope**: Dependency injection setup.
*   **Proposed Changes**: Add `services.AddSingleton<FrameRenderer>()`. `Services.Build` validates on build (`Services.cs:50-54`), so this must land in the same step as File 14.

### Step 5: CapriKit.Tests.Tool — robot, tone mapping and registration

#### File 17. `source/CapriKit.Tests.Tool/DepthVisualization.cs` (Create)

*   **Type / Scope**: Internal sealed class implementing `IPostProcess` and `IDisposable`.
*   **Proposed Changes**:
    *   The constructor `DepthVisualization(Device device, IPixelShader shader, float near, float maxDistance)` creates a `ConstantBuffer<DepthVisualizationShader.Constants>`.
    *   `SetConstants` writes `Near` and `MaxDistance` and binds the buffer with `PS.SetConstantBuffer(DepthVisualizationShader.ConstantsRegister, buffer)`.
    *   `Dispose` disposes the buffer only.

#### File 18. `source/CapriKit.Tests.Tool/Robot.cs` (Modify)

*   **Type / Scope**: Unattended measurement loop.
*   **Proposed Changes**:
    *   Add `internal sealed record RobotBundle(IPixelShader DepthVisualizationShader)` and a static `CreateBundleFactory()` that requests `DepthVisualizationShader.Ps`, following the `ShaderTest` pattern.
    *   Inject `FrameRenderer`. Wait for the bundle keyed `nameof(Robot)` with the same loop as the test bundle, then resolve `RobotBundle` keyed `nameof(Robot)`. A failed asset still counts as loaded, and resolving the bundle then throws `AssetLoadException`, so a broken shader fails the run instead of hanging it.
    *   Create `DepthVisualization(Device, bundle.DepthVisualizationShader, near: 0.01f, maxDistance: 10.0f)` with `using`.
    *   Delete the local `DepthStencilBuffer`.
    *   Profilers: `GpuProfiler(Device, "Setup", "Scene", "PostProcess")` and `CpuProfiler("Setup", "Scene", "PostProcess")`. Each frame:
        1. `BeginFrame` on both.
        2. `BeginScene`, then `EndSection(…, 0)` on both.
        3. `test.Render(context, 1.0f / 60.0f)`, then `EndSection(…, 1)` on both.
        4. `EndScene(context, test.PostProcess)` and `UnsetRenderTargets`. `EndFrame` closes PostProcess, as today.
    *   After writing `Results.json` and `BackBuffer.png` (unchanged), call `EndScene(context, depthVisualization)` again on the same targets, then `UnsetRenderTargets` and `Device.LogMessages()`. Write `SwapChain.ReadBackBuffer` to `DepthBuffer.png` with `WriteColor`.
    *   Delete `WriteDepth` and the call to `ReadDepth`.

#### File 19. `source/CapriKit.Tests.Tool/ToneMapping.cs` (Create)

*   **Type / Scope**: Internal sealed class implementing `IPostProcess` and `IDisposable`, plus an internal enum.
*   **Proposed Changes**:
    *   `internal enum ToneMapMethod : uint { Off = 0, Reinhard = 1, Aces = 2 }`, matching the shader's `Method` values. A comment links the two.
    *   The constructor `ToneMapping(Device device, IPixelShader shader)` creates a `ConstantBuffer<ToneMapShader.Constants>`.
    *   `public ToneMapMethod Method { get; set; } = ToneMapMethod.Aces;`
    *   `SetConstants` writes `Method` and binds the buffer with `PS.SetConstantBuffer(ToneMapShader.ConstantsRegister, buffer)`.
    *   `Dispose` disposes the buffer only.

#### File 20. `source/CapriKit.Tests.Tool/Tests/ToneMappingTest.cs` (Create)

*   **Type / Scope**: Internal test screen.
*   **Proposed Changes**:
    *   Bundle and effect:
        *   `ToneMappingTestBundle(IVertexShader VertexShader, IPixelShader PixelShader, IPixelShader ToneMapShader)` with a `CreateBundleFactory()` that requests `BasicShader.Vs`, `BasicShader.Ps` and `ToneMapShader.Ps`.
        *   The test creates and owns a `ToneMapping` around `ToneMapShader`, returns it as `PostProcess`, and disposes it in `Dispose`.
    *   ImGui:
        *   At the end of `Render`, if `ImGui.GetCurrentContext() != IntPtr.Zero`, draw a window "Tone Mapping" with three radio buttons (Off, Reinhard, ACES). `RadioButton` takes an `int` by `ref`, so copy `(int)ToneMapping.Method` into a local, pass that, and assign it back.
        *   A comment explains the guard: robot mode never creates an ImGui context.
    *   Geometry:
        *   Four horizontal bands (white, red, green, blue), each a quad of two triangles, drawn with an identity projection like `ShaderTest`.
        *   Each band's left vertices have color 0, and its right vertices have color `8^(1/2.2) ≈ 2.57` in the band's channels. `BasicShader`'s vertex shader applies `ToLinear`, so linear values run from 0 to about 8.
    *   Render state: `CullNone`, `DepthStencilStates.None`, `BlendStates.Opaque`.
    *   Title: "Tone Mapping".

#### File 21. `source/CapriKit.Tests.Tool/Console/Services.cs` (Modify)

*   **Type / Scope**: Dependency injection setup.
*   **Proposed Changes**:
    *   Add `services.AddBundle(nameof(Robot), Robot.CreateBundleFactory())`.
    *   Add `services.AddTest<ToneMappingTest, ToneMappingTestBundle>(ToneMappingTest.CreateBundleFactory())`.

#### File 22. `.claude/skills/robot/SKILL.md` (Modify)

*   **Type / Scope**: Agent skill documentation.
*   **Proposed Changes**:
    *   Lines 49-51 ("What a run does"): scenes render with 8x MSAA into a float target, and every frame ends with a post-process pass. `DepthBuffer.png` comes from one extra post-process pass over the measured frame, using the depth-visualization effect.
    *   Line 75 (sections): the robot profiles Setup, Scene and PostProcess. PostProcess holds the full-screen pass.
    *   Lines 80-82 (`DepthBuffer.png`): it is now an RGBA image. Black is cleared or far, and geometry runs from grey at 10 units or more to white at the near plane (0.01). Shades are comparable between runs. Scenes without depth still produce black.
    *   Line 104 (sanity check): Pipeline counts now include the PostProcess section, with width × height pixel-shader invocations for the pass.
    *   "Creating a new test scene": mention the optional `PostProcess` member and the binding contract on `IPostProcess`.
    *   Rule 5, "Do not use ImGui in a scene meant for the robot": add that a scene may draw ImGui only behind an `ImGui.GetCurrentContext()` check, as `ToneMappingTest` does, because robot mode has no ImGui context.

### Step 6: Remove obsolete APIs

After Step 5 nothing calls these.

#### File 23. `source/CapriKit.DirectX11/DepthStencilBuffer.cs` (Modify)

*   **Type / Scope**: C# library class.
*   **Proposed Changes**: Delete `ReadDepth`, the `Device` field that only it read, and the usings that become unused.

#### File 24. `source/CapriKit.DirectX11/SwapChain.cs` (Modify)

*   **Type / Scope**: C# library class.
*   **Proposed Changes**: Delete `Clear(DeviceContext, IDepthStencilView, float)` and the usings that become unused.

### Verification Plan

*   **Compilation/Build**: `dotnet build` for the solution, with no new warnings, including nullable warnings.
*   **Unit Tests**: `dotnet test --treenode-filter /*/CapriKit.Tests.DirectX11.PostProcessing/PostProcessPassTests/*` passes; then run the full `CapriKit.Tests` suite, which also passes.
*   **Static Analysis & Linting**: `dotnet format`, as described in the root `README.md`, leaves no changes in the touched files.
*   **E2E/Integration** (run the robot as described in `.claude/skills/robot/SKILL.md`):
    *   **Debug robot run** for `ShaderTest`, `RenderModelTest` and `ToneMappingTest`. Each exits 0 with no debug-layer exception. This shows the pass raises no resource-hazard warnings across frames.
    *   **Release robot run** for the same tests, as the new baseline. `Results.json` has the Setup, Scene and PostProcess sections.
    *   **Image check**:
        *   Compare `BackBuffer.png` of `ShaderTest` and `RenderModelTest` with the Step 0 baseline. Away from triangle edges, no channel differs by more than 1/255. Edges are smoother.
        *   `ToneMappingTest` (robot, ACES) shows bands that never clip to pure white or full color.
        *   `DepthBuffer.png` of `RenderModelTest` shows the model in grey on black.
    *   **Interactive check**:
        *   Start the tool, wait for loading, switch between tests, and resize and minimize the window. ImGui windows draw on top of the scene with the same colors as before, and nothing throws in Debug.
        *   In `ToneMappingTest`, switch between Off, Reinhard and ACES: Off clips the bright bands, and the other two roll them off.
        *   Edit `ToneMapShader.hlsl` while the tool runs: the output changes without restarting the tool.

--------------------------------------------------------------------------------

*Drafted with EGM*
