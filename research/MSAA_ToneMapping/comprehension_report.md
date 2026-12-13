# Stage 6: Comprehension Test

* **Target:** `docs/designs/msaa_postprocess_pipeline.md`
* **FeatureRange:** lines 1-376. **DetailedRange:** lines 377 to the end.
* **Reviewer:** `egm-comprehension`. It had no document standard and no baseline context, and read only the target.

## FeatureRange paraphrase (lines 1-376)

**What this proposes**
Scenes in CapriKit.Tests.Tool stop drawing straight into the window's back buffer. They draw into an off-screen 8x MSAA target: a 16-bit float color texture plus an 8-sample depth buffer. A single full-screen post-process pass then reads every color and depth sample and writes one color per pixel to the back buffer, and ImGui draws on top.

An effect is an `IPostProcess` that wraps a complete pixel shader. It must follow a fixed binding contract: color at t0 and depth at t1, both `Texture2DMS`, with constant buffers from b0.

The default effect only averages the samples. It is inline HLSL so it can run on the first frame. All other effects are AssetLibrary shader assets. Two are added: tone mapping (Off/Reinhard/ACES, used only by a new `ToneMappingTest` screen) and depth visualization.

A shared `FrameRenderer` owns the targets and the frame order for both `GameLoop` and `Robot`. The robot gets `DepthBuffer.png` by rendering one extra frame with the depth-visualization effect and reading back the back buffer.

**How the existing system works, per this document**
The tool runs test scenes interactively (`GameLoop`) or unattended for measurement (`Robot`). The robot writes `Results.json` (profiler sections), `BackBuffer.png` and `DepthBuffer.png`.

Both loops draw directly into an 8-bit flip-model back buffer with no anti-aliasing, and each repeats the same setup: depth buffer, clear, bind and viewport. The robot's depth image comes from a CPU readback of a single-sample depth texture (`ReadDepth`), stretched to its min..max range.

In Debug builds, any Direct3D debug-layer warning throws. Shaders are normally assets that load asynchronously in "bundles" and hot-reload. `ImGuiEffect` is the existing example of compiling inline HLSL at startup.

## DetailedRange paraphrase (lines 377-end)

**What this proposes**
The plan has five ordered steps:
1. A spike checks that the HLSL generator and transcoder accept a shader file that contains only a pixel shader.
2. CapriKit.DirectX11:
   * debug names on `RenderTarget`
   * a typeless, shader-readable `DepthStencilBuffer`
   * deletion of `ReadDepth`
   * new `IPostProcess`, `PixelShaderPostProcess` and `PostProcessPass`
   * nullable `SetShaderResource`
   * deletion of `SwapChain.Clear`
   * README text
   * two GPU tests
3. Two HLSL assets and their csproj entries.
4. `FrameRenderer`, the `PostProcess` hooks on `ITestScreen`/`IScene`/`MainScene`, and the new `GameLoop` frame order.
5. Robot changes (its own bundle, a `DepthVisualization` effect and an extra depth frame), plus `ToneMapping`, `ToneMappingTest`, DI registrations and robot skill doc edits.

Verification: build, unit tests, `dotnet format`, robot runs in Debug and Release, image comparisons and manual interactive checks.

**How the existing system works, per this document**
The plan relies on these existing pieces:
* `ShaderCompiler` over an `InMemoryFileSystem`.
* `StagingBuffer2D` readback.
* Generated shader classes exposing `Path`, `Ps`/`Vs`, a `Constants` struct and `ConstantsRegister`.
* `ConstantBuffer<T>`.
* Bundle factories registered through `AddBundle`/`AddTest` and resolved by key.
* `BasicShader`, whose vertex shader applies `ToLinear` to vertex colors.
* `ShaderTest` as the pattern for bundles and identity projection.

## Orchestrator notes

The reviewer read only the document, so some findings are gaps in context rather than design defects. Classification:

* **Real defects in the document:**
  * 1: the build breaks between steps.
  * 2: the spike does not test the transcoder or the generated constants.
  * 6: the baseline comparison contradicts itself.
  * 14: `1/60` is integer division.
* **Missing explanation (fact is right, but not stated):**
  * 3: the sRGB RTV does the gamma encoding.
  * 4: `SetupFullScreenTriangle` already exists in `DeviceContextExtensions.cs`, as Stage 5 confirmed.
  * 5: bundles.
  * 7: reverse-Z with an infinite far plane.
  * 9: IScene/ITestScreen.
* **Finding 8 (vertex color format):** `BasicShader.hlsl` declares `float4 color : COLOR` under `#pragma Input`, so values above 1 likely survive. The design should say so, and the implementation should check the generated input-layout format.
* **Finding 7 has a real edge:** `BasicShader` writes z = 0 and uses a 2D projection. Under reverse-Z, depth 0 means infinitely far. So in `ShaderTest` and `ToneMappingTest`, `near / depth` divides by zero, and the depth image of those tests will be a flat color. That is harmless, but the design should state it.

## Findings

### 1. Major: the step order breaks the build, against the promise on line 379
**Scope:** line 379; Step 2 items 2 and 7 (lines 407 and 449); Step 4 item 15; Step 5 items 18 and 21.

* Step 2 deletes `DepthStencilBuffer.ReadDepth` and `SwapChain.Clear`. Their callers are `Robot.cs` (Step 5) and `GameLoop.cs` (Step 4), so Steps 2 through 4 do not compile.
* Item 7 says `Clear` "has no callers after Steps 5 and 6", but there is no Step 6. Items 5 and 6 are not the callers either.
* `GameLoop` injects `FrameRenderer` in Step 4, but `FrameRenderer` is registered in `Services.cs` only in Step 5. Step 4 compiles but fails at startup.

### 2. Major: undefined project concepts, and the spike does not test what it claims
**Scope:** Open Questions (line 64), Step 1 (lines 381-387), Steps 17 and 19.

* **Undefined terms:** the HLSL generator (`CapriKit.Generators.HLSL`), `PixelShaderTranscoder`, `#pragma PixelShader`/`Input`, and the generated members `Path`, `Ps`, `Constants` and `ConstantsRegister`.
* **The transcoder is not tested:** the spike checks only that the generated class has `Path`/`Ps` and that an existing test still loads. No bundle requests `ToneMapShader.Ps` until Step 5.
* **The generated constants are not tested:** Steps 17 and 19 depend on a generated `Constants` struct and `ConstantsRegister` for pixel-only files, and the spike does not check them.
* **Setup is missing:** the spike does not add the `AdditionalFiles` csproj entry (item 12) that the generator probably needs.
* **Only one shader shape is tested:** the spike covers `ToneMapShader` but not the depth shader (`Texture2DMS<float>`, t1 only).

### 3. Major: where gamma encoding happens is unclear
**Scope:** "Colors" bullet of the binding contract (line 155), Goal on `BackBuffer.png` (line 37), Alternative P (lines 333-336).

"Linear and gamma-encoded when written to the back buffer" does not say how. The default shader only averages, and the unit test writes to a float target. Alternative P calls the back buffer `R8G8B8A8_UNorm` and says a draw is needed, which reads as if the shader encodes. The sRGB RTV is never named as the place where encoding happens.

### 4. Major: `SetupFullScreenTriangle` is not listed as existing or new
**Scope:** lines 169 and 435.

The reader cannot tell whether it is an existing helper or a missing file.

### 5. Major: "bundle" is never explained
**Scope:** lines 70, 93, 224-228, 554-555, 577 and 593-594; "the `ShaderTest` pattern" (lines 554 and 583).

The document never explains:
* what a bundle contains and how it is keyed;
* what a bundle factory is;
* how `RobotBundle` is resolved by `nameof(Robot)`;
* what "waits with the same loop" means;
* what `AddTest<TTest, TBundle>` registers.

It also points to the `ShaderTest` pattern and identity projection without describing either.

### 6. Major: contradictory statements about baseline comparison
**Scope:** Goal (line 37), Non-Goals (line 58), NFR GPU time (line 363), "Image check" in Verification (line 615).

The Non-Goal excludes comparing with earlier baselines, and the NFR says old results are not comparable. Yet the Goal and the verification compare `BackBuffer.png` with a run from before the change. The likely intent is timings versus images, but the document does not say so.

### 7. Major: the depth formula assumes a projection that is never stated
**Scope:** lines 187 and 492, line 154, line 69.

`distance = near / depth` holds only for reverse-Z with an infinite far plane. The document also does not say what happens for tests with a different near plane, an orthographic projection or an identity projection.

### 8. Major: whether tone mapping can be proven depends on an unstated vertex color format
**Scope:** `ToneMappingTest` geometry (line 584), Goal "Both routes are proven" (line 41).

Colors of about 2.57 survive only if `BasicShader`'s vertex color is a float format. The document does not say which format it is.

### 9. Nit: the IScene/ITestScreen split is used as an argument but never defined
**Scope:** lines 56, 67, 210, 323-327, 346-350 and 370.

### 10. Nit: ACES input scaling is left as research inside a step
**Scope:** Step 10, line 484. Narkowicz applies an exposure factor of 0.6.

### 11. Nit: brainstorm and `concepts_brief.md` are mentioned without a path
**Scope:** lines 291 and 297.

### 12. Nit: profiler sections
**Scope:** line 43 versus lines 220 and 527.

The Goal omits the CPU Present section, and "end section 0/1/2/3" assumes the reader knows the profiler's section-index API.

### 13. Nit: the ImGui guard is worded inconsistently
**Scope:** line 74 ("is not null") versus line 580 (`!= IntPtr.Zero`).

### 14. Nit: `test.Render(context, 1/60)` is integer division
**Scope:** line 558.

### 15. Nit: the Step 5 heading says "robot", but the step also covers tone mapping, DI and the skill doc
**Scope:** line 540.

### 16. Nit: small unexplained references
* The robot skill doc and why its line numbers matter (lines 364 and 596).
* "Pipeline counts" (line 603).
* The "about 10 lines" criterion (line 278).
* "`dotnet format` (root `README.md`)" (line 611).
* Access to `internal` members from tests assumes `InternalsVisibleTo` (line 397).
* `swapChain` is passed as an `IRenderTargetView` (line 513).
