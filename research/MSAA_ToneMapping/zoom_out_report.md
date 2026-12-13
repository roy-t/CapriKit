# Stage 5: Initial Zoom Out Review

* **Target:** `docs/designs/msaa_postprocess_pipeline.md` (full file)
* **Goldfish context:** `RenderTarget.cs`, `DepthStencilBuffer.cs`, `SwapChain.cs`, `Debug/ImGuiEffect.cs` (CapriKit.DirectX11); `GameLoop.cs`, `Robot.cs` (CapriKit.Tests.Tool); `CapriKit.Tests/README.md`
* **Reviewers:** `egm-zoom-out` (standard `zoom-out-standard`), `egm-inventive-catalyst` (Mode: REVIEW)
* **Failed reviewers:** none

## Orchestrator notes

* Both reviewers found the same issue on their own: the robot re-renders the scene to get the depth image (Zoom Out 4 = Catalyst 2). The finding is concrete. The measured frame is still in the MSAA targets after `EndScene`, so a second `Apply` with the depth effect gives the depth image of the exact frame in `BackBuffer.png`.
* Zoom Out 1 and 2 recommend cutting scope that you asked for explicitly during drafting:
  * You asked for an AssetLibrary tone-mapping shader with an ImGui picker, as proof that asset-based effects work.
  * You asked for the depth shader to live in AssetLibrary.

  The reviewer did not know that history. Its argument still stands on its own: these parts carry the design's only open risk (the spike on pixel-shader-only asset files) and about 10 of the 22 files. Keeping them is a valid choice. Keeping them because they were already decided is not a reason.
* Zoom Out 2 (inline depth shader) conflicts with a Non-Goal you set: only the default effect is inline. Catalyst 2 says the same: the depth effect still needs a bundle.

## Part A: Zoom Out (simplicity and scope)

**Verdict:** The design passes the context check and does not need a rewrite. It is sound but too large.

Its core solves three real, current problems:
* MSAA (no anti-aliasing today, so edges are jagged).
* Duplicated frame setup in `GameLoop.cs:73-77` and `Robot.cs:74-77`.
* `ReadDepth` breaking under MSAA.

On top of that core it builds HDR tone mapping, a per-test effect hook and a new asset route. Alternative N admits these are not needed yet ("No current shader needs depth or values above 1.0").

### Z1. Major: tone mapping and the per-test effect hook are speculative; move them to a follow-up change
* **Where:** Goals (lines 38 and 41), CUJ 3, CUJ 5, Open Questions (line 64), Alternatives N, Q, R and S, Steps 1, 10, 14, 16, 19 and 20, and parts of 21 and 22.
* **Why:**
  * No current scene produces values above 1.0. ToneMappingTest exists only to create HDR input, so the feature is built to prove itself.
  * It pulls in `ITestScreen.PostProcess`, `IScene.PostProcess`, the pass-through in MainScene (which Future Improvements calls awkward), the `ToneMapping` class, enum and constant buffer, and the `ImGui.GetCurrentContext()` guard. The guard weakens robot SKILL.md rule 5.
  * It also carries the only unresolved risk (the Step 1 spike) and a research task left inside an implementation step (line 484, checking Narkowicz input scaling).
* **Simpler path:**
  * Phase 1: MSAA, `FrameRenderer`, `PostProcessPass` with the inline default, depth the shader can read, and the robot depth image.
  * Phase 2: effect hooks, asset effects and tone mapping, added when a scene needs them.
  * Phase 1 blocks nothing in Phase 2. It has no spike and touches about 12 files instead of 22.
  * Keeping the float16 target in Phase 1 is fine, because it costs one line.

### Z2. Major: the depth-visualization shader should be inline, not in AssetLibrary
* **Where:** Non-Goals (line 55), Resolved (lines 70 and 75), Asset bundles (lines 224-228), Steps 11, 12, 17, 18 and 21.
* **Why:**
  * By the design's own rule (Alternatives H and I), inline is for infrastructure and assets are for test effects that benefit from hot reload. The depth effect is unattended robot infrastructure.
  * As an asset it forces a new `Robot` bundle, a `RobotBundle` record and factory, and a second wait loop.
  * Interactive mode then loads a bundle it never uses, and the effect depends on the unverified pixel-shader-only route.
* **Simpler path:** Compile the depth shader inline, like `ImGuiEffect.cs:14-16`, and make near/max `static const` in the HLSL. The `DepthVisualization` class and its constant buffer then go away. With Z1, Phase 1 needs no AssetLibrary changes.

### Z3. Major (only if Z1 and Z2 are accepted): `IPostProcess`, `SetConstants` and `PixelShaderPostProcess` exist only for tone mapping
* **Where:** Technical Plan lines 139-157 and 214, Steps 3 and 4, Alternative M.
* **Why:** No effect in Phase 1 has constants.
* **Simpler path:** In Phase 1, `Apply` takes `IPixelShader?` and documents the binding contract on `PostProcessPass`. Add `IPostProcess` when the first effect with constants arrives. If everything stays in one change, the interface is fine.

### Z4. Nit: the robot does not need to re-render to get the depth image
* **Where:** Technical Plan Robot (line 222), Step 18 (line 559).
* **Why:** After `EndScene`, the MSAA color and depth targets still hold the measured frame. Re-rendering with `Render(0)` assumes the test has no internal state.
* **Simpler path:** After `BackBuffer.png`, run `EndScene` or `Apply` again with the depth effect and read the back buffer again.

### Z5. Nit: the Technical Plan drops to implementation detail and repeats itself
* **Where:** Lines 177-190 repeat Steps 10 and 11. Step 20 (lines 576-586). Step 22 (line-numbered SKILL.md edits).
* **Why:**
  * The formulas, grey mapping and cbuffer padding appear twice.
  * Band colors, radio-button layout and window titles are code-level choices.
  * Edits pinned to line numbers go stale.
* **Keep:** the binding contract (lines 150-157) and the six-step `Apply` order.

### Z6. Nit: unrelated changes ride along in RenderTarget
* **Where:** Technical Plan (line 135), Step 2.1 (lines 395-396).
* **Why:** The debug-name fix and the exception rewording are valid cleanups outside this feature. Mark them as incidental or drop them. The internal texture accessor for tests is in scope.

### Z7. Nit: the document never argues for 8x over 4x
* **Where:** Goals (line 35), Alternative E, NFR GPU memory (line 362).
* **Why:** Alternative E says the gains above 4x are small. 8x roughly doubles memory (760 MiB at 4K) and the per-pixel cost of the post-process loop. Add one sentence on why 8x, for example "a deliberate stress-test choice".

### What the design gets right (no action needed)
* **Reuse:** `SetupFullScreenTriangle` (its doc already names post-processing), the `ImGuiEffect` inline pattern, `ConstantBuffer<T>`, the existing `sampleCount` parameters, `ReadBackBuffer`, `StagingBuffer2D`, and the null branch in `PixelShaderContext.SetShaderResource`. The reviewer found no existing post-process shader that this duplicates.
* **Placement:** `PostProcessPass` in CapriKit.DirectX11, `FrameRenderer` in the tool.
* **Duplication:** `FrameRenderer` removes the duplicated setup, and shared profiler sections keep the robot measuring the same pipeline.
* **Arguments:** the inline default (Alternatives H and P) and ImGui after the pass (Alternative F) are well argued.
* **Tests:** the planned tests match the guidelines in `CapriKit.Tests/README.md`.

## Part B: Inventive Catalyst (false compromises)

**Overall:** The core architecture is sound. Three constraints are real platform limits, not false compromises:
* Flip-model swap chains need 1 sample (Alternative A).
* Resolve and copy cannot gamma-encode a float target (Alternative P).
* Tone mapping must happen per sample (Alternative C).

Fixing the count at 8x and throwing on unsupported devices are deliberate scope choices.

### C1. Major: the binding contract is enforced only by reading the docs; the reason given for rejecting Alternative K applies equally to the chosen design
* **Where:** Alternatives J, K and L; the binding contract on `IPostProcess`; the Non-Goal of a shared HLSL include.
* **False compromise:**
  * K was rejected because two copies of the contract fail silently, with only wrong output.
  * The chosen design has N+1 copies: every effect declares its own inputs and writes its own loop, plus the XML doc.
  * A changed register, a hard-coded sample count, a declared sampler, or the wrong type on t1 gives the same silent wrong output.
  * This conflicts with the project's fail-loud rule (debug-layer warnings throw, `InfoQueueSubscription.cs:44-54`).
  * J may still be the right choice for its other reasons, but this reason for rejecting K does not hold.
* **Proposed resolution (Beforehand Cushioning):** Keep complete shaders, but check the contract automatically.
  * In Debug builds, `PostProcessPass` reflects the effect's pixel shader on first use and after each hot reload.
  * It throws on a violation:
    * t0 is not `Texture2DMS<float4>`.
    * t1 is not `Texture2DMS<float>`.
    * A sampler is declared.
    * Anything other than constant buffers is bound beyond t0 and t1.
    * The input is not `SV_POSITION` only.
  * Cheaper variant: the HLSL generator emits the check or a build warning.
  * Not verified: whether `IPixelShader` keeps its bytecode and whether reflection can be reached from CapriKit.DirectX11. The Step 1 spike could check this.
* **Secondary liabilities:**
  * The bytecode or reflection must be kept.
  * The new reflection code needs maintenance and must re-run on hot reload.
  * Only the shape of the bindings is checked, not their meaning.
  * Debug and Release behave slightly differently.

### C2. Nit: the depth image re-renders, and the fixed range is an avoidable trade-off
* **Where:** Step 18, Alternative G, Future Improvement "Depth image range per test".
* **False compromise:**
  * The measured frame is still in the targets, so no re-render is needed (same as Z4).
  * Alternative G was rejected for needing a pass into a single-sample target, but the design already builds that machinery: `Apply` takes any RTV, tests read back 1-sample targets with `StagingBuffer2D`, and RenderTarget gains a texture accessor.
  * The depth effect could write raw distance into a 1-sample `R32_Float` target. The CPU then picks the mapping: fixed for images you can compare between runs, stretched for images you can read.
* **Proposed resolution:**
  * Minimum: run the pass again on the existing targets.
  * Optional: GPU writes linear floats and the CPU maps them.
* **Secondary liabilities:**
  * A `FrameRenderer` method that runs outside `BeginScene`/`EndScene` must be documented as an exception.
  * The float route adds a target, a readback and CPU mapping code.
  * The Robot bundle stays, because the depth effect is not inline.

### C3. Nit: every robot-capable test must remember the ImGui guard
* **Where:** ToneMappingTest, Alternative R, SKILL.md rule 5.
* **False compromise:** The only safeguard is a documentation rule. A forgotten guard likely crashes in native code, not with a clean managed exception.
* **Proposed resolution:** One of these:
  * (a) The robot runs a headless ImGui context (NewFrame/EndFrame, no render). This breaks the Non-Goal "no ImGui in robot runs" and adds CPU and allocation noise.
  * (b) A `TestGui.TryBegin(...)` helper holds the check in one place. This keeps the Non-Goal, but authors still have to know to use the helper.

### Checked and judged balanced
* The resize order.
* The single-pass, no-neighbor-reads scope.
* The `IScene.PostProcess` pass-through, which is openly deferred.
* The new robot baselines.
* The 8x memory budget.
