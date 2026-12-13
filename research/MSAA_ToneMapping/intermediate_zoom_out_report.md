# Stage 8: Intermediate Zoom Out Review

* **Target:** `docs/designs/msaa_postprocess_pipeline.md`, full file. No edits have been made since Stage 5.
* **Goldfish context:**
  * the seven baseline files
  * `zoom_out_report.md`
  * `comprehension_report.md`
  * `critic_report.md`
* **Reviewer:** `egm-zoom-out` (standard `zoom-out-standard`). It completed.
* **Extra files the reviewer read to verify claims:**
  * `AssetPipeline/AssetBundle.cs`
  * `DirectX11/Buffers/StagingBuffer2D.cs`
  * `TextureFormat.cs`
  * `Directory.Build.props`
  * grep results for `SetupFullScreenTriangle`, `ShaderCompiler` and the shader pragmas

## Orchestrator notes

* **Critic F5 is wrong, and I checked it.**
  * `AssetBundle.Loaded` counts failed assets too (`AssetBundle.cs:108-112`). So `LoadingComplete` becomes true even when a shader fails.
  * Resolving the bundle then throws `AssetLoadException`.
  * A broken depth shader makes the robot fail fast. It does not hang. My Stage 7 summary repeated the hang claim without checking it.
* **Critic F2 is partly wrong.** Far geometry clamps to 0.125 grey (Step 11, line 492), not black. The rest of F2 still stands.
* **Unverified:** the debug-layer half of the C1 rebuttal. The rebuttal says a mismatched SRV dimension or an unset sampler already raises a warning, which throws. The Debug run of `PostProcessPassTests` would show whether that is true.

## Verdict

The Stage 5 findings all stand, and the later rounds made Z1 (phase split) and Z2 (inline depth shader) stronger:
* About 40% of the open review items belong to the speculative half: tone mapping, the per-test hook, asset effects and the asset-based depth effect.
* Fixing those items in place means adding explanations to an already long document: bundles, the generator, the IScene/ITestScreen split, ACES scaling and the vertex color format.
* Applying Z1 and Z2 first is less total work than fixing every finding in the current scope.

## 1. Status of the Stage 5 findings

| ID | Status | Note |
|---|---|---|
| Z1 phase split | Stands, stronger | Critic F7, F9, F11, N3, N10 and N16, and comprehension 2, 5, 8, 10, 13 and 15, all belong to Phase 2. |
| Z2 inline depth shader | Stands, stronger | Removes F5, comprehension 5 and the depth half of the spike. `ShaderCompiler` and `InMemoryFileSystem` are public. |
| Z3 `IPixelShader?` in Phase 1 | Stands, still conditional on Z1+Z2 | Removes F9. |
| Z4 no re-render for depth | **Raised to Major** | Critic F1 shows a correctness regression for animated tests. The fix is to call `EndScene` a second time with the depth effect. No new `FrameRenderer` method is needed. |
| Z5 Technical Plan too detailed, duplicates | Stands | F13 and N22 are more of the same. |
| Z6 unrelated RenderTarget cleanups | Stands | |
| Z7 8x vs 4x | Stands | Critic F6 raises it independently. |

## 2. Audit of the proposed fixes

### 2a. Reviewer claims that are wrong

* **Critic F5 (the robot hangs): false.** See the orchestrator notes. Do not add a timeout.
* **Critic F2 (far geometry is black): false.** It is 0.125 grey.
* **Critic N4 ("throws on the first frame"): contradicts Step 13.** The constructor creates the targets, so the throw happens at startup. See N-2 for the simpler fix.
* **Catalyst C1 (contract violations only give silent wrong output): mostly false.** These shape mismatches already raise debug-layer warnings, and warnings throw:
  * a declared SRV dimension that does not match the bound view;
  * a declared sampler that is not set.

  Only a hard-coded sample count or a read from the wrong register stays silent. This rebuttal is not verified.

### 2b. Fixes that add scope: reject or shrink

| Proposed fix | Recommendation |
|---|---|
| C1 Debug reflection validator | **Reject.** It is a new subsystem whose feasibility is unknown, and it would protect a contract with two implementations, both written by the owner of the pass. Add one Risks sentence instead. |
| C3 `TestGui.TryBegin` helper or headless ImGui | **Reject.** It applies to Phase 2 only, and there is one guard in total. |
| N5 opt-in shader view on `DepthStencilBuffer` | **Reject (YAGNI).** `FrameRenderer` replaces all three callers, and it always needs the SRV. |
| F4 full Risks & Mitigations section | **Shrink.** Move 5-6 existing bullets into it: unsupported device (line 51), memory (line 362), baselines (line 363), contract violations, and "security: not applicable". Delete the originals. |
| F6 "fixed 4x" as a full alternative | **Shrink.** One sentence on why 8x, or switch to 4x. |
| F3 pixel tolerance for `BackBuffer.png` | **Shrink.** Make the goal a visual check ("looks the same, smoother edges") and limit Non-Goal line 58 to timings. |
| Comprehension 5: explain bundles | **Moot under Z1+Z2.** Otherwise one sentence plus a pointer to the AssetPipeline README. |
| Comprehension 2: strengthen the spike | **Moot under Z1+Z2.** Otherwise it is real: all four existing shader assets contain VS, PS and Input. The spike should request the shader in a bundle and check the generated constants. |

### 2c. Fixes that reduce weight or cost nothing: apply

* **Comprehension 1:** reorder the steps so each one builds.
  * Delete `ReadDepth` and `Clear` in the steps that remove their callers.
  * Register `FrameRenderer` in the step that first injects it.
  * Fix the reference to "Steps 5 and 6" on line 449.
* **Comprehension 14:** change `1/60` to `1f/60` on line 558. `Robot.cs:79` is already right.
* **Comprehension 3:** add one clause saying the back buffer's sRGB view does the encoding (`SwapChain.cs:17-20`).
* **Comprehension 4:** add "(exists, `DeviceContextExtensions.cs:31`)".
* **F1/Z4:** apply.
* **F8:** list the changed outputs in one sentence.
* **F10:** fix the Reason fields only for the alternatives that stay. About 9 of the 19 move to Phase 2 under Z1.
* **F11:** moot under Z1. Otherwise change two pointers.
* **F12, F14, N1, N9, N12:** one-line fixes.
* **F13:** delete the "Resolved during drafting" list. This is the largest cut available without a design change.
* **N22:** delete the duplicated solution paragraph.
* **Comprehension 10:** moot under Z1. Otherwise state the 0.6 input factor.
* **F7 / comprehension 8:** moot under Z1. Otherwise cite `float4 color : COLOR`.

### 2d. A smaller depth-image route (author's choice, not a defect)

Draw raw depth into a 1-sample `R32_Float` target and keep today's CPU mapping.

* **New:**
  * `TextureFormat.R32_FLOAT`.
  * A public read method on `RenderTarget`. This is needed because `StagingBuffer2D` is internal, and only CapriKit.Tests has `InternalsVisibleTo`. The method replaces the planned internal texture accessor.
  * One 1-sample target in `Robot`.
  * An inline shader that copies one depth sample per pixel.
* **Unchanged:**
  * `Robot.WriteDepth`.
  * The `DepthBuffer.png` format: 1 channel with a min..max stretch.
  * The robot skill doc's description of the PNG.
* **Removed from the design:**
  * the near/MaxDistance constants;
  * the fixed-range decision;
  * the reverse-Z assumption;
  * the question of how to combine samples;
  * the Future Improvement "Depth image range per test";
  * the `DepthVisualization` class;
  * most of F8.
* **Given up:** depth shades that can be compared between runs. Nobody asked for that.

If you prefer the fixed range, keep it and add one sentence stating the projection assumption.

## 3. New findings

* **N-1. Major: the review load itself shows the scope problem.**
  * About 60 items came out of the reviews. Most Majors that are not about wording come from the speculative half.
  * Fixing them in place makes the document heavier. Doing Z1 and Z2 first is less total work.
* **N-2. Nit: `FrameRenderer` creates its targets in two places.**
  * The constructor creates them (Step 13, line 508), and `BeginScene` recreates them when the size changes (line 202).
  * Let `BeginScene`'s size check create them on the first frame as well. That leaves one code path.
* **N-3. Nit: with Z2, Phase 1 has no effect that binds constants.**
  * `Apply(…, IPixelShader? effect)`, with the contract in `PostProcessPass`'s XML doc, is enough.
  * `IPostProcess`, `PixelShaderPostProcess` and `DepthVisualization` drop out: three fewer files.

## 4. Smallest set of changes that fixes the real defects

**Track A (recommended): apply Z1 + Z2 (+ Z3, Z4)**
1. Split the document:
   * **Phase 1:** MSAA, `FrameRenderer`, `PostProcessPass` with the inline default, shader-readable depth, and the robot depth image.
   * **Phase 2:** the hooks, asset effects and tone mapping.

   Move the Phase 2 goals, CUJs 3 and 5, Steps 1, 10, 12, 14, 16, 19 and 20, and Alternatives I-M and Q-S out of this document.
2. Make the depth effect inline and re-run `EndScene` on the existing targets. Choose the fixed-range route (add one sentence on the projection) or the 2d raw-depth route.
3. Make `Apply` take an `IPixelShader?`, with the contract documented on `PostProcessPass`.
4. Reorder the steps so each builds, and change `1/60` to `1f/60`.
5. Add one clause each for: sRGB view encoding, `SetupFullScreenTriangle` exists, and the reason for 8x.
6. Make the `BackBuffer.png` goal a visual check, and limit Non-Goal line 58 to timings.
7. Add a short Risks section made of moved bullets, and list the changed outputs under Rollback.
8. Delete the "Resolved during drafting" list and the duplicated solution paragraph. Fix the Reason fields that remain. Make Future Improvements an H2. Reword the resize memory claim. Fix the line references.
9. Drop the `RenderTarget` debug-name and message changes, or mark them as incidental.

Do not apply C1, C3, N5, the F5 timeout, the 4x alternative block, or a pixel-tolerance spec.

**Track B (keep the full scope):** Track A items 4-9, plus:
* strengthen the spike;
* one clause each for `BasicShader`'s `float4` color, ACES 0.6 and bundles (as a pointer);
* move `PixelShaderPostProcess` to the DirectX11 section;
* point K and L at the binding contract;
* exempt test shaders from the inline rule.

Even in Track B, still apply Z2 and Z4.
