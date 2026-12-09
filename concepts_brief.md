# MSAA Render Target and Post-Process Pipeline for CapriKit.Tests.Tool

* **Author:** Roy Triesscheijn
* **Date:** 2026-12-06

## Overview

Today every scene in CapriKit.Tests.Tool draws straight into the window's back buffer. There is no anti-aliasing, so edges look jagged, and there is no step that runs after the scene.

The proposal changes each frame to three steps:

1. The scene draws into a 16-bit float image with 8 samples per pixel (8x MSAA, `R16G16B16A16_Float`) and a matching 8-sample depth buffer.
2. A full-screen shader (the post-process pass) reads every color and depth sample (`Texture2DMS`) and writes one final color per pixel to the back buffer. The back buffer's sRGB view applies gamma encoding on write.
3. ImGui draws on top of the back buffer.

A post-process effect is an `IPostProcess` object. Its HLSL is a single per-sample function held in a C# string. CapriKit.DirectX11 compiles it at startup together with a shared entry point that owns the sample loop. The default effect returns each sample unchanged and averages them, so the output matches today's apart from smoother edges. An `ITestScreen` can supply its own effect, for example tone mapping per sample.

One small `FrameRenderer` class in the tool owns the scene targets, clearing, resizing and the frame order. Both `GameLoop` (interactive) and `Robot` (unattended benchmark) use it, with the same profiler sections. The robot keeps its `DepthBuffer.png` by rendering one extra, untimed frame with a depth-visualization effect and saving the back buffer.

## Analysis

The review found no reason to drop the idea. The hard parts are not the anti-aliasing itself. They are binding order, where the default shader comes from on the first frame, where a test declares its effect, and how the testing rule fits code inside an executable. All of these now have a decided answer, listed below.

### Risks and how they are handled

**1. Binding order (implementation requirement).**
In Debug builds, `InfoQueueSubscription.LogMessages` throws on any debug-layer warning (`source/CapriKit.DirectX11/Debug/InfoQueueSubscription.cs:44-54`), and the robot then exits with -1. Two hazards must be avoided:
- Reading depth in the pass while it is still bound as the depth target.
- Leaving color and depth bound as shader inputs (t0/t1) after the pass. The next frame binds them as render targets again. ImGui rebinds t0, but nothing clears t1, and the robot draws no ImGui.

This is an implementation bug to avoid, not a design flaw. The throwing debug layer helps here: a missed unbind fails on the first frame. To keep it in one place, the post-process pass owns the full order: bind the back buffer without depth, bind inputs, set state, draw, unbind inputs. An `IPostProcess` never binds or unbinds anything itself, so a custom effect cannot break the order. Unbinding needs `null!` with `PixelShaderContext.SetShaderResource` today (`PixelShaderContext.cs:36-40`), or a small unset overload.

**2. Default shader on the first frame (resolved).**
AssetLibrary shaders load asynchronously, and `GameLoop` starts on `LoadingScene`. The default effect is therefore inline HLSL compiled at startup, the same way `ImGuiEffect` compiles its shaders (`Debug/ImGuiEffect.cs:14-16`) through `ShaderCompiler` and an `InMemoryFileSystem`. Override effects use the same string route, so no effect ever waits for asset loading. The cost is no hot reload for post-process HLSL and HLSL inside C# strings.

**3. Testing rule versus code in an executable (resolved).**
`CapriKit.Tests` does not reference the tool, and the tool's types are `internal`. The testable parts go into CapriKit.DirectX11, next to the existing ImGui code: `RenderTarget`, the shader-readable `DepthStencilBuffer`, `IPostProcess` with its compiler helper, the default effect, the depth-visualization effect, and the post-process pass. The pass writes to any `IRenderTargetView`, so a test can render into a 1-sample `RenderTarget` and read it back with `StagingBuffer2D`. The tool's `FrameRenderer` stays thin and is covered by a Debug robot run.

**4. Where a test declares its effect (resolved, with known awkwardness).**
`GameLoop` runs an `IScene`, while `Robot` runs an `ITestScreen` directly, and `MainScene` wraps the current test screen. `ITestScreen` gets a default member that returns null, meaning "use the default effect". `MainScene` passes the current test's effect along, and both loops hand the effect to `FrameRenderer` every frame. The screen that creates an effect also disposes it, and the pipeline never disposes an override. The split between `IScene` and `ITestScreen` is a separate, later work item.

**5. The contract an effect author must know (Major).**
An effect author needs to know:
- color is in t0 as `Texture2DMS<float4>`
- depth is in t1 as `Texture2DMS<float>`
- depth is reverse-Z (0 = far or cleared)
- the vertex shader is a full-screen triangle built from `SV_VertexID`
- which constant-buffer slot is free for `SetConstants`
- what the function returns and what happens to alpha

The XML documentation on `IPostProcess` is the place to explain this. The shared entry-point HLSL holds the register comments.

**6. `DepthStencilBuffer` change is more than a format swap (Major).**
Reading depth in a shader needs:
- an `R32_Typeless` texture with the `ShaderResource` bind flag
- explicit view descriptions: depth view `D32_Float`, shader view `R32_Float`, multisampled or plain 2D depending on the sample count
- an implementation of `IShaderResourceView`
- keeping the support check on `D32_Float`

`ReadDepth` cannot read an MSAA buffer and its only caller goes away, so it is deleted.

**7. Depth image looks different (accepted).**
Today `Robot.WriteDepth` (`Robot.cs:118-133`) stretches the min..max depth range of the whole image. A per-pixel shader cannot know that range without an extra reduction pass. The depth-visualization effect converts reverse-Z depth to view distance using the near-plane value (distance = near / depth) and maps it to grey with a fixed maximum distance. Both values are constants set by the effect. The new `DepthBuffer.png` is an RGBA image written through the sRGB back buffer, and it will not match old ones.

**8. Robot results stop being comparable (accepted).**
Both loops use the sections Setup / Scene / PostProcess. `GameLoop` also has Gui. This changes the keys in `Results.json`. The MSAA cost and the new pass add GPU time, and the pass adds width × height pixel-shader invocations, which breaks the sanity check in the robot `SKILL.md`. `SKILL.md` also describes the old `DepthBuffer.png` and must be updated in the same change. Old baselines are a clean break.

**9. GPU memory (accepted).**
8x `RGBA16F` uses 64 bytes per pixel and 8x `D32` uses 32 bytes per pixel:

| Resolution | Color + depth |
| --- | --- |
| Robot, 1024×1024 | about 96 MiB |
| 1920×1080 | about 190 MiB |
| 4K borderless fullscreen | about 760 MiB |

On resize, dispose the old targets before creating new ones, and skip recreation while the window is minimized.

**10. Smaller points (Nit).**
- `FrameRenderer` must clear the scene target to the same linear CornflowerBlue and clear depth to 0 (reverse-Z), or every background changes. `SwapChain.Clear` then has no users and is removed.
- Every rasterizer state has scissor enabled (`RasterizerStates.cs:85`), so the pass sets its own full viewport and scissor, plus opaque blend, no depth test and no culling.
- `OM.SetRenderTargetToBackBuffer` stays public. Only the pass and `FrameRenderer` should use it.
- `RenderTarget.cs` lines 32 and 35 build the debug names of the views from `Texture`, so all three objects share one name in RenderDoc.
- The "MSAAx8 not supported" error should say that 8x is a fixed choice.
- Keep the sample count as one C# constant. The shared HLSL reads it with `GetDimensions` instead of hard-coding 8.
- The shared entry point averages in linear space; values above 1 clamp when written to the 8-bit back buffer. Name the default effect for what it does (for example `ResolveAverage`), not "raw".

### Claims checked against the code
- Back buffer `R8G8B8A8_UNorm` with an sRGB view, FlipDiscard, 1 sample (`SwapChain.cs:19-20, 106, 133, 136`).
- `DeviceContextExtensions.SetupFullScreenTriangle` already sets a null input layout and the topology for a full-screen pass.
- `OM.SetRenderTarget(IRenderTargetView, IDepthStencilView?)` already accepts `RenderTarget`.
- ImGui on the back buffer keeps today's colors: it converts to linear (`ImGuiEffect.cs:95`) and the back buffer view stays sRGB. It draws without depth testing.
- Scenes take their aspect ratio from `SwapChain.AspectRatio`, which stays valid because the scene target has the same size.

### Ideal Final Result
Scenes draw exactly as they do today, into whatever target is bound. `FrameRenderer` is the only code in the tool that knows about MSAA, target size, clearing and the back buffer. A post-process effect is one small per-sample HLSL function in an `IPostProcess`. The robot gets both its color and depth images through the single back-buffer readback path. Duplicated frame setup in `GameLoop` and `Robot`, `ReadDepth` and `WriteDepth` are deleted.

### Reviewer status (first review round)

| Lens | Status |
| --- | --- |
| `egm-design` | completed |
| `egm-codebase-details` | completed |
| `egm-zoom-out` | completed |
| `egm-comprehension` | completed |
| `egm-implementation-readiness` | completed |
| `egm-structural` | completed |
| `egm-inventive-catalyst` | completed |

## Goals vs. Non-Goals

* **In-Scope Goals:**
  - Smooth edges in every test scene through fixed 8x MSAA.
  - A post-process pass on every frame, with `IPostProcess` as the contract. The default effect reproduces today's look apart from smoother edges.
  - 16-bit float scene color, so tone mapping has headroom.
  - Shader-readable MSAA depth, with a depth-visualization effect as its first user.
  - `ITestScreen` can supply its own effect.
  - One shared `FrameRenderer` used by `GameLoop` and `Robot`, with the same profiler sections, including resize.
  - ImGui drawn after post-processing, interactive mode only.
  - The robot keeps `BackBuffer.png` and `DepthBuffer.png`.
  - No debug-layer warnings in Debug builds.
  - Happy-path tests for the new CapriKit.DirectX11 parts.
* **Out-of-Scope Non-Goals:**
  - Fallback for devices without 8x MSAA support for these formats. They throw.
  - Picking the highest supported sample count per machine.
  - Hardware resolve (`ResolveSubresource`) in any form.
  - Effects that need neighboring pixels (blur, bloom).
  - Hot reload of post-process HLSL, or post-process HLSL as AssetLibrary files.
  - Reworking the split between `IScene` and `ITestScreen`, or running the robot through a scene.
  - ImGui in robot runs.
  - Comparing new robot results with baselines recorded before this change.
  - Unit tests for `FrameRenderer` inside the tool executable.
  - CPU readback of the MSAA depth buffer.

## Alternatives Weighed

- **MSAA directly on the swap chain.** Rejected by author: not possible with flip-model swap chains, which require a sample count of 1.
- **Hardware `ResolveSubresource` then `CopyResource` to the back buffer.** Rejected by author: every frame should go through a post-process shader.
- **Hardware resolve into a single-sample texture that the post-process shader samples.** Rejected by author: tone mapping after averaging leaves bright edges aliased; per-sample tone mapping needs `Texture2DMS`.
- **8-bit `R8G8B8A8_UNorm_SRgb` scene target.** Rejected by author: it quantizes twice and has no headroom for tone mapping.
- **Highest supported MSAA level.** Rejected by author: a fixed 8x keeps robot results comparable across machines.
- **Keeping ImGui in the scene target.** Rejected by author: post-processing would change GUI colors, and MSAA on the GUI is wasted work.
- **Robot depth PNG through CPU readback of the MSAA depth buffer.** Rejected by author: it needs more than about 10 lines of extra code. Replaced by the depth-visualization effect.
- **Default shader as an AssetLibrary asset with a per-frame readiness gate.** Rejected by author: adds a loading gate to both loops; inline HLSL compiled at startup has no such gate.
- **Override effects as AssetLibrary `.hlsl` files.** Rejected by author for now: brings asynchronous loading back. Effects are HLSL strings compiled at startup.
- **Override as a bare `IPixelShader`.** Rejected by author: an `IPostProcess` contract gives a place to document the effect and to set its own constants.
- **Each override as a complete pixel shader.** Rejected by author: every effect would repeat the sample loop and bindings; a per-sample function in a shared entry point keeps them in one place.
- **Deferring the readable depth buffer and the override hook.** Rejected by author: the depth-visualization effect needs depth now and is useful for debugging.
- **Depth image stretched over the image's min..max range.** Rejected by author for now: needs a reduction pass; a fixed distance mapping is enough for a quick check.
- **Running the robot through `IScene` or the loading scene.** Rejected by author for now: belongs to the later `IScene` / `ITestScreen` work item.

## Key Decisions & Staging for Next Steps

**Decisions**
1. Fixed 8x MSAA, one C# constant; unsupported devices throw.
2. Scene color `R16G16B16A16_Float`; depth `R32_Typeless` with `D32_Float` and `R32_Float` views.
3. Post-process reads color and depth as `Texture2DMS`; no hardware resolve.
4. Effects are `IPostProcess` objects (`PixelShader`, `SetConstants`). Their HLSL is a per-sample function string compiled at startup with a shared entry point. The default effect averages unchanged samples.
5. The pass owns all binding, state and unbinding; it writes to any `IRenderTargetView`.
6. `ITestScreen` gets a default member returning null for "use the default effect"; `MainScene` passes it on; the creator disposes the effect.
7. Library parts live in CapriKit.DirectX11; `FrameRenderer` in the tool stays thin.
8. Both loops use Setup / Scene / PostProcess sections; `GameLoop` adds Gui. The robot draws no ImGui.
9. `DepthBuffer.png` comes from one extra, untimed frame rendered with the depth-visualization effect (view distance from the near plane, fixed maximum distance).

**Suggested staging (small, iterative steps)**
1. **DirectX11 targets and tests:**
   - Fix the `RenderTarget` debug names and the 8x error message.
   - Add `RenderTargetTests` (create at 8x and clear).
   - Change `DepthStencilBuffer` to a typeless texture with explicit depth and shader views; delete `ReadDepth`; add `DepthStencilBufferTests`.
2. **Post-process in DirectX11:**
   - Add `IPostProcess` with XML documentation of the contract.
   - Add the shared entry-point HLSL (full-screen triangle vertex shader, sample loop calling the per-sample function) and a helper that compiles it with an effect's function string.
   - Add the default averaging effect and the pass. Test by rendering into a 1-sample `RenderTarget` and reading it back.
   - Add the depth-visualization effect.
3. **`FrameRenderer` in the tool:**
   - `BeginScene` checks the size against `SwapChain`, recreates targets if needed, clears, binds, and sets viewport and scissor.
   - `EndScene(context, effect)` runs the pass to the back buffer.
   - Register it in `Services.cs`.
4. **Effect hook:** add the default member on `ITestScreen` and pass it through `MainScene` and `IScene`.
5. **Switch `Robot`:** use `FrameRenderer`, the new sections, and the extra depth frame; remove `WriteDepth`.
6. **Switch `GameLoop`:** use `FrameRenderer`, draw ImGui after the pass, use the new sections, remove `SwapChain.Clear`.
7. **Verify and document:**
   - Update the robot `SKILL.md` (sections, invocation count check, depth image).
   - Run the robot in Debug (no debug-layer exceptions) and Release (new baseline).
   - Compare `BackBuffer.png` with an old run: only edges should differ.
   - Add a tone-mapping test screen as the first override.
