Status: resolved

**Resolution (2026-12-13):**
* **Decisions:**
  * D1: Track B (tone mapping stays).
  * D2: the depth shader stays in AssetLibrary.
  * D3: accepted.
  * D4: fixed-range effect, as drafted.
* **Applied:** B1, M1-M5, D3, N1-N10 and N13-N16. This includes the cross-range edits to Non-Goal line 58 and line 135, and the matching D3 text on lines 31 and 222.
* **Contested:** N11 (APIs exist; added one citation anyway) and N12.

# Goldfish Annotated Review Report

**Target:** `docs/designs/msaa_postprocess_pipeline.md` (lines 377-623, Detailed Implementation Plan)
**Findings source:** `implementation_readiness_report.md` (Stage 9, round 1)

## Decisions that change this plan (open since Stages 5-8, not yet made)

These come from the feature-spec stages, which you chose to pass without resolving. Every one of them rewrites part of the Detailed Implementation Plan. The fixes below therefore assume the **current scope (Track B)**. Each fix says what changes under Track A.

* **D1. Scope (Stage 5 Z1, Stage 8 N-1).**
  * **Track A:** keep Phase 1 only (MSAA, `FrameRenderer`, `PostProcessPass` with the inline default, robot depth image). This drops Steps 1, 10, 12 and 14, item 16, and items 19-20, plus fixes M1 and M2 below.
  * **Track B:** keep everything.
* **D2. Depth effect location (Stage 5 Z2).**
  * **Inline in the tool**, with `static const` near and max values. This removes `RobotBundle`, the second bundle wait, the asset file and the `DepthVisualization` class.
  * **Keep it as an AssetLibrary asset**, as you decided during drafting.
* **D3. Depth image frame (Stage 5 Z4, Stage 7 F1, rated Major in Stage 8).** After the measured frame, call `EndScene(context, depthVisualization)` a second time on the existing targets, then read the back buffer. Do not render the scene again. This fixes a correctness regression: today, animated tests can show a different moment in `DepthBuffer.png` than in `BackBuffer.png`. I recommend applying this in every track. The proposed edit is under **Issue D3** below.
* **D4. Depth image format (Stage 8, section 2d).**
  * **Raw depth into a 1-sample `R32_Float` target**, which keeps `WriteDepth` and today's 1-channel min..max PNG.
  * **Fixed-range grey effect**, as drafted.

## Prioritized Findings & AI Suggestions

### [Issue B1] [`egm-implementation-readiness`, `egm-codebase-details`, `egm-style`] - Severity: Blocker
*   **Affected Scope:** [Lines 379-594](docs/designs/msaa_postprocess_pipeline.md#L379-L594) (Detailed Implementation Plan)
*   **Discrepancy Description:** The plan says each step builds. It doesn't:
    *   Step 2 deletes `ReadDepth` (called at `Robot.cs:102`) and `SwapChain.Clear` (called at `GameLoop.cs:74` and `Robot.cs:74`).
    *   Step 4 injects `FrameRenderer`, but it is registered only in Step 5, and `ValidateOnBuild` makes startup fail.
    *   "Steps 5 and 6" points to a step that does not exist.
*   **Rationale:** Every phase must leave the code buildable and testable.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Verified. `Robot.cs:74` and `:102` still call both methods. Step 2's change to a typeless depth texture keeps `ReadDepth` working until Step 5, because `CopyResource` from `R32_Typeless` to an `R32_Float` staging texture stays within one format family.
*   ***Proposed Edit:***
    *   Line 379: "Steps are ordered so the solution builds, and the tool starts, after each step. Paths are relative to the repository root. File entries are numbered "File 1".."File 24" across all steps."
    *   Rename every `#### N.` heading to `#### File N.`.
    *   File 2 (line 407): delete the bullet "Delete `ReadDepth` …".
    *   File 7 (`SwapChain.cs`, lines 446-449): move it out of Step 2.
    *   Step 4: add "File 16b": `Console/Services.cs` (Modify), `services.AddSingleton<FrameRenderer>()`. File 21 keeps only the `AddBundle` and `AddTest` lines.
    *   New "Step 6: Remove obsolete APIs", after Step 5:
        *   `DepthStencilBuffer.cs`: delete `ReadDepth`, the now-unused `Device` field and their usings.
        *   `SwapChain.cs`: delete `Clear(DeviceContext, IDepthStencilView, float)` and the usings that become unused. "After Step 5 nothing calls either."

### [Issue M1] [`egm-codebase-details`, `egm-implementation-readiness`, `egm-style`] - Severity: Major
*   **Affected Scope:** [Lines 381-387](docs/designs/msaa_postprocess_pipeline.md#L381-L387) (Step 1: Spike)
*   **Discrepancy Description:**
    *   A robot run of an existing test never compiles `ToneMapShader.hlsl`, because assets are compiled on request (`AssetManager.cs:154-176`).
    *   The generator only sees `AdditionalFiles` entries (`ShaderTypeGenerator.cs:33-34`), and the spike does not add one.
    *   `Constants` and `ConstantsRegister` are not checked.
*   **Rationale:** The spike cannot answer its own question.
*   ***AI Suggestion:*** PROPOSE FIX. This is moot under Track A.
*   ***Justification:*** Valid. The generator half is cheap to test, and part of it is already covered (`VariableParserTests.cs:82-87` parses `Texture2DMS<float4, 8>`).
*   ***Proposed Edit:*** Replace lines 383-385 with:
    > Before any other change, confirm that a file with only a `cbuffer`, a `Texture2DMS` declaration and a `#pragma PixelShader` function works. Add `ToneMapShader.hlsl` (File 10) together with its csproj entry (File 12), then:
    > *   build `CapriKit.AssetLibrary`, and check that the generated `ToneMapShader` class has `Path`, `Ps`, a `Constants` struct with a `Method` field, and `ConstantsRegister`;
    > *   in a throwaway test, compile the file's text with `ShaderCompiler.CompilePixelShader` (the path `PixelShaderTranscoder.cs:15` uses) and check that it compiles without warnings.

### [Issue M2] [`egm-implementation-readiness`, `egm-codebase-details`, `egm-style`] - Severity: Major
*   **Affected Scope:** [Lines 482-484](docs/designs/msaa_postprocess_pipeline.md#L482-L484) (File 10: ToneMapShader.hlsl)
*   **Discrepancy Description:**
    *   The ACES input scale is left for the implementer to research.
    *   Without a pre-scale, the curve reaches 1.0 at about 7.24, so the bands (up to 8) clip and the check on line 615 fails.
    *   `2.51c` is not valid HLSL.
*   **Rationale:** Zero-decision rule.
*   ***AI Suggestion:*** PROPOSE FIX. This is moot under Track A.
*   ***Justification:*** Valid, and I checked the numbers. With `c *= 0.6`, linear 8 becomes 4.8, which maps to `4.8·12.078 / (4.8·12.254 + 0.14)` ≈ 0.983, so nothing clips.
*   ***Proposed Edit:***
    *   Line 482: "2 (ACES): Narkowicz's fit with a 0.6 input exposure: `c *= 0.6; saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14))`".
    *   Line 484: "Cite Narkowicz, "ACES Filmic Tone Mapping Curve" (2016), in a comment, including the 0.6 exposure."

### [Issue M3] [`egm-implementation-readiness`, `egm-codebase-details`, `egm-style`] - Severity: Major
*   **Affected Scope:** [Line 615](docs/designs/msaa_postprocess_pipeline.md#L615) (Verification Plan: Image check)
*   **Discrepancy Description:**
    *   No step captures robot output from before the change.
    *   The check has no method or tolerance, and float16 storage shifts gradients by ±1/255.
    *   Non-Goal line 58 excludes comparing with earlier baselines.
*   **Rationale:** The pass condition cannot be measured.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Justification:*** Valid. SKILL.md:105 tells agents to compare pixel by pixel, so a check without a tolerance gives false failures.
*   ***Proposed Edit:***
    *   Add "Step 0: Baseline": on the unmodified code, run the robot in Release for `ShaderTest` and `RenderModelTest`, and copy their results directories aside.
    *   Line 615: "compare `BackBuffer.png` with the Step 0 baseline. Away from triangle edges, no channel differs by more than 1/255. Edges are smoother."
    *   **Outside this line range:** Non-Goal line 58 becomes "Comparing new `Results.json` timings with baselines recorded before this change."

### [Issue M4] [`egm-codebase-details`, `egm-implementation-readiness`, `egm-style`] - Severity: Major
*   **Affected Scope:** [Lines 463-470](docs/designs/msaa_postprocess_pipeline.md#L463-L470) (File 9: PostProcessPassTests)
*   **Discrepancy Description:**
    *   `StagingBuffer2D<T>` reads one `T` per pixel (`StagingBuffer2D.cs:32-42`), so `Half` reads the wrong amount.
    *   Clearing sets every sample to the same value, so the test does not prove averaging.
    *   The tolerance, the "for example" input and the namespace are loose.
    *   The depth test has no Act line.
*   **Rationale:** The implementer would have to invent the readback type.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Justification:*** Valid. I verified the per-pixel stride.
*   ***Proposed Edit:***
    *   File 9 scope: "namespace `CapriKit.Tests.DirectX11.PostProcessing`. Declares `private struct HalfColor { public Half R, G, B, A; }` for readback."
    *   Line 464: "clear it to (0.25, 0.5, 2.0, 1.0)".
    *   Line 466: "Assert: `StagingBuffer2D<HalfColor>` reads back exactly (0.25, 0.5, 2.0, 1.0) for every pixel. All values are exact in half precision. This covers the MSAA float target, the inline shaders and the t0 binding. Averaging of different samples is covered by the robot image check."
    *   After line 468, add: "Act: `Apply` with the test effect."
    *   Line 470: "Both tests end with `device.LogMessages()`, so a debug-layer warning throws inside the test."

### [Issue M5] [`egm-implementation-readiness`] - Severity: Major
*   **Affected Scope:** [Line 558](docs/designs/msaa_postprocess_pipeline.md#L558) (File 18: Robot.cs)
*   **Discrepancy Description:** The profiler call order is unspecified. It is unclear whether PostProcess is closed by `EndSection` or by `EndFrame`, and whether `UnsetRenderTargets` falls inside it.
*   **Rationale:** An off-by-one mislabels `Results.json`.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Justification:*** Valid. `GameLoop.cs:78-98` ends each section explicitly, except the last one, which `EndFrame` closes. `Robot.cs:71-84` keeps `UnsetRenderTargets` inside its single section.
*   ***Proposed Edit:*** Replace the line 558 bullet with:
    > Profilers: `GpuProfiler(Device, "Setup", "Scene", "PostProcess")` and `CpuProfiler("Setup", "Scene", "PostProcess")`. Each frame:
    > 1. `BeginFrame` on both.
    > 2. `BeginScene`, then `EndSection(…, 0)` on both.
    > 3. `test.Render(context, 1.0f / 60.0f)`, then `EndSection(…, 1)` on both.
    > 4. `EndScene(context, test.PostProcess)` and `UnsetRenderTargets`. `EndFrame` closes PostProcess, as today.

### [Issue D3] [`egm-design`, `egm-zoom-out`, `egm-inventive-catalyst`] - Severity: Major (Stages 5, 7 and 8)
*   **Affected Scope:** [Line 559](docs/designs/msaa_postprocess_pipeline.md#L559) (File 18: Robot.cs)
*   **Discrepancy Description:** The depth frame renders the scene again, so animated tests show a different moment than in `BackBuffer.png`.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Justification:*** The scene targets still hold the measured frame after `EndScene`, because only `BeginScene` clears them.
*   ***Proposed Edit:*** Line 559: "After writing `Results.json` and `BackBuffer.png` (unchanged), call `EndScene(context, depthVisualization)` again on the same targets, then `UnsetRenderTargets` and `Device.LogMessages()`. Write `SwapChain.ReadBackBuffer` to `DepthBuffer.png` with `WriteColor`." The SKILL.md text on line 600 changes to "one extra post-process pass over the measured frame".

### [Issue N1] [`egm-codebase-details`, `egm-implementation-readiness`, `egm-style`] - Severity: Nit
*   **Affected Scope:** [Line 558](docs/designs/msaa_postprocess_pipeline.md#L558)
*   **Discrepancy Description:** `1/60` is integer division and evaluates to 0.
*   ***AI Suggestion:*** PROPOSE FIX (already part of M5).
*   ***Proposed Edit:*** `1.0f / 60.0f`.

### [Issue N2] [`egm-codebase-details`] - Severity: Nit
*   **Affected Scope:** [Line 511](docs/designs/msaa_postprocess_pipeline.md#L511) (File 13: FrameRenderer)
*   **Discrepancy Description:**
    *   `DeviceContext.Clear(IRenderTargetView, r, g, b, a)` takes separate floats.
    *   The depth overload also clears stencil (`DeviceContext.cs:94-97`), while today's code clears depth only.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Justification:*** Verified in `DeviceContext.cs:94-103`.
*   ***Proposed Edit:*** "Clear color with `DeviceContext.Clear(color, c.R, c.G, c.B, c.A)`, where `c = Colors.CornflowerBlue.ToLinear()`. Clear depth to 0 with `DeviceContext.Clear(depth)`. That overload also sets the stencil flag. If the Debug run reports this as a warning on `D32_Float`, add a `DeviceContext.ClearDepth(IDepthStencilView, float)` that clears depth only."

### [Issue N3] [`egm-codebase-details`, `egm-implementation-readiness`] - Severity: Nit
*   **Affected Scope:** [Lines 403-407](docs/designs/msaa_postprocess_pipeline.md#L403-L407) (File 2)
*   **Discrepancy Description:** `Dispose` must also dispose the shader view, and the `Device` field becomes unused.
*   ***AI Suggestion:*** PROPOSE FIX. The `Device` field part moves to Step 6 under B1.
*   ***Proposed Edit:*** Add the bullet: "`Dispose` also disposes the shader view. A leaked view throws through `ReportLiveObjects` in Debug."

### [Issue N4] [`egm-codebase-details`, `egm-implementation-readiness`, `egm-style`] - Severity: Nit
*   **Affected Scope:** [Line 396](docs/designs/msaa_postprocess_pipeline.md#L396) (File 1)
*   **Discrepancy Description:** The current message (`RenderTarget.cs:21`) already says what the bullet asks for.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Proposed Edit:*** Delete the bullet on line 396. **Outside this range:** on line 135, remove the sentence about the exception message.

### [Issue N5] [`egm-codebase-details`] - Severity: Nit
*   **Affected Scope:** Files 5, 10 and 11
*   **Discrepancy Description:** `ShaderCompiler` throws on any compiler warning (`ShaderCompiler.cs:106-111`).
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Proposed Edit:*** Add a sentence to File 5 and to the Step 3 intro: "Shaders must compile without warnings, because `ShaderCompiler` treats warnings as errors. Use a `uint` loop counter to match `GetDimensions`."

### [Issue N6] [`egm-codebase-details`, `egm-style`] - Severity: Nit
*   **Affected Scope:** [Lines 467-470](docs/designs/msaa_postprocess_pipeline.md#L467-L470) and [line 559](docs/designs/msaa_postprocess_pipeline.md#L559)
*   **Discrepancy Description:** Debug messages throw only when `Device.LogMessages()` runs, which happens after Present or on Dispose.
*   ***AI Suggestion:*** PROPOSE FIX (already part of M4 and D3).

### [Issue N7] [`egm-codebase-details`, `egm-style`] - Severity: Nit
*   **Affected Scope:** [Line 580](docs/designs/msaa_postprocess_pipeline.md#L580) (File 20)
*   **Discrepancy Description:** `RadioButton(string, ref int, int)` cannot bind a property by `ref`.
*   ***AI Suggestion:*** PROPOSE FIX. This is moot under Track A.
*   ***Proposed Edit:*** "…three radio buttons (Off, Reinhard, ACES): copy `(int)ToneMapping.Method` into a local, pass it by `ref`, and assign it back."

### [Issue N8] [`egm-implementation-readiness`, `egm-style`] - Severity: Nit
*   **Affected Scope:** [Lines 492](docs/designs/msaa_postprocess_pipeline.md#L492) and [602](docs/designs/msaa_postprocess_pipeline.md#L602)
*   **Discrepancy Description:** Linear 0.125 is encoded as about 99/255, which is mid grey, not dark grey. White marks the near plane, not the camera.
*   ***AI Suggestion:*** PROPOSE FIX. This is moot under D4 raw-depth.
*   ***Proposed Edit:*** Line 492: change "dark grey" to "grey (about 99/255 after sRGB encoding)". Line 602: change "at the camera" to "at the near plane (0.01)" and "dark grey" to "grey". Line 492: change "which is black background" to "which is the black background".

### [Issue N9] [`egm-implementation-readiness`] - Severity: Nit
*   **Affected Scope:** [Line 514](docs/designs/msaa_postprocess_pipeline.md#L514) (File 13)
*   **Discrepancy Description:** The plan does not say who disposes `FrameRenderer`.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Proposed Edit:*** Add: "The DI container disposes it. It depends on `Device`, so the container disposes it before the device."

### [Issue N10] [`egm-implementation-readiness`] - Severity: Nit
*   **Affected Scope:** [Lines 613-614](docs/designs/msaa_postprocess_pipeline.md#L613-L614)
*   **Discrepancy Description:** There is no robot command line.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Proposed Edit:*** "Run the robot as described in `.claude/skills/robot/SKILL.md`."

### [Issue N11] [`egm-implementation-readiness`] - Severity: Nit (reviewer rated it Major)
*   **Affected Scope:** [Lines 433-437](docs/designs/msaa_postprocess_pipeline.md#L433-L437) and [511-512](docs/designs/msaa_postprocess_pipeline.md#L511-L512)
*   **Discrepancy Description:** The helper APIs are used without citations and may not exist.
*   ***AI Suggestion:*** CONTEST, with a small fix.
*   ***Justification:*** The reviewer could only read the seven baseline files. The codebase-details reviewer confirmed that all the APIs exist: `OM.SetRenderTarget(IRenderTargetView, IDepthStencilView? = null)`, `RS.SetViewport/SetScissorRect`, `DeviceContext.Clear` (`DeviceContext.cs:94-103`) and `SetupFullScreenTriangle` (`DeviceContextExtensions.cs:31`). A human reader still benefits from one citation.
*   ***Proposed Edit:*** Line 435: "`context.SetupFullScreenTriangle(...)` (exists, `DeviceContextExtensions.cs:31`)".

### [Issue N12] [`egm-implementation-readiness`] - Severity: Nit (reviewer rated it Major)
*   **Affected Scope:** [Lines 583-585](docs/designs/msaa_postprocess_pipeline.md#L583-L585) (File 20)
*   **Discrepancy Description:** The vertex color might be UNorm8 and clamp at 1.0.
*   ***AI Suggestion:*** CONTEST.
*   ***Justification:*** `BasicShader.hlsl` declares `float4 color : COLOR`. The generator maps `float4` to `R32G32B32A32_Float` (`PrimitiveTranslator.cs:39`, verified by `egm-codebase-details`), so values of 2.57 reach the shader.
*   ***Proposed Edit:*** None, beyond this note.

### [Issue N13-N16] [`egm-style`] - Severity: Nit
*   **Discrepancy Description:** Wording and claims:
    *   the Step 5 heading (line 540);
    *   "the debug layer turns hazards into exceptions" (line 457);
    *   the ownership rationale (line 422);
    *   "over a new `InMemoryFileSystem`" (line 428);
    *   section indices (lines 529-532);
    *   lines 609-619.
*   ***AI Suggestion:*** PROPOSE FIX.
*   ***Proposed Edit:***
    *   Line 540: "Step 5: CapriKit.Tests.Tool — robot, tone mapping and registration".
    *   Line 457: "because CapriKit throws on every debug-layer warning in Debug builds".
    *   Line 422: "Asset shaders belong to their bundle; the default shader belongs to `PostProcessPass`."
    *   Line 428: "using a new `InMemoryFileSystem`".
    *   Lines 529-532: "end Setup", "end Scene", "end PostProcess", "end Gui".
    *   Line 609: "no new warnings, including nullable warnings".
    *   Line 610: "…passes; then run the full `CapriKit.Tests` suite, which also passes."
    *   Line 611: "`dotnet format`, as described in the root `README.md`".
    *   Line 613: "This shows the pass raises no resource-hazard warnings across frames."
    *   Line 617: "ImGui windows draw on top of the scene with the same colors as before."
    *   Line 619: "the output changes without restarting the tool."
