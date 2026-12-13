# Stage 7: Critic Review (round 1)

* **Target:** `docs/designs/msaa_postprocess_pipeline.md`, FeatureRange lines 1-376
* **Goldfish context:** `RenderTarget.cs`, `DepthStencilBuffer.cs`, `SwapChain.cs`, `Debug/ImGuiEffect.cs`, `GameLoop.cs`, `Robot.cs`, `CapriKit.Tests/README.md`
* **Reviewers:**
  * `egm-design` (standard `feature-spec-standard`): completed.
  * `egm-structural` (standard `feature-spec-standard`): completed. It checked every cited `file:line` reference against the code, and all of them match.
  * `egm-style`: completed.
* **Failed reviewers:** none.
* **Round status:** not clean (unsettled Majors).

Duplicates are merged. Each item lists the ids of the reviewers who raised it (`design-1-n`, `structural-1-n`, `style-1-n`). "Seen before" marks overlap with Stage 5 (`zoom_out_report.md`) or Stage 6 (`comprehension_report.md`).

## Major

### F1. The robot's depth image comes from a different frame than the color image
* **Ids:** design-1-2. Seen before: Stage 5 Z4/C2.
* **Lines:** 31, 222.
* **Problem:** The extra frame calls `test.Render` again. For animated tests, `DepthBuffer.png` then shows a different moment than `BackBuffer.png`. Today both come from the same frame (`Robot.cs:99-103`).
* **Fix:** Call `Apply` again, with the depth effect, on the scene targets that still hold the measured frame. This also skips a full scene render.

### F2. The depth image gets worse, rests on an unstated projection assumption, and Alternative G was rejected on a weak basis
* **Ids:** design-1-3. Seen before: Stage 5 C2, Stage 6 #7.
* **Lines:** 69, 186-190, 212, 275-279, 371.
* **Problem:**
  * The fixed range (near = 0.01, max = 10) replaces the per-test min..max stretch.
  * Geometry farther than 10 looks the same as "nothing drawn" (both black), which contradicts CUJ 2.
  * `near / depth` is exact only for reverse-Z with an infinite far plane, and the document does not say so.
  * Alternative G was rejected as "more than about 10 lines". But `Apply` already accepts a 1-sample `RenderTarget`. An effect that writes raw distance into a 1-sample `R32_Float` target, read back with `StagingBuffer2D`, keeps the min..max stretch, drops the fixed constants and keeps the grey PNG.
* **Fix:** State the projection assumption and list the tests the constants were checked against. Re-evaluate Alternative G against this cheaper version.

### F3. The goal "differs from today's only along triangle edges" cannot be tested and is probably false
* **Ids:** design-1-1, style-1-M2. Seen before: Stage 6 #6.
* **Lines:** 37, 58, 83, 363.
* **Problem:**
  * The Non-Goal on line 58 excludes comparing with earlier baselines, and line 363 says old results are not comparable.
  * Float16 storage can move pixels near an 8-bit rounding boundary by 1 step.
  * Blending into a float target no longer clamps the source to [0,1], so blended or translucent pixels can change inside triangles too.
* **Fix:** Give a tolerance (for example, at most 1 step per channel away from edges for scenes without blending in [0,1]). Say whether the Non-Goal covers timings only or also images. Make CUJ 1 consistent with this.

### F4. There is no Risks & Mitigations section
* **Ids:** design-1-6, structural-1-1.
* **Problem:** The standard requires this section. The risks that are mentioned are scattered:
  * unsupported devices throw (line 51);
  * the spike (line 64);
  * 760 MiB at 4K (line 362);
  * baselines stop being comparable (line 363).

  Some risks are not named anywhere:
  * running out of memory when targets are recreated on a resize;
  * a hot-reloaded effect that breaks the binding contract, which makes debug-layer warnings throw;
  * a failed asset load in the robot (F5).

  Security is not mentioned, even to say it does not apply.
* **Fix:** Add an H2 "Risks & Mitigations" that gives each risk a mitigation or an explicit acceptance. Stage 5 C1 (a Debug reflection check of the contract) is one possible mitigation.

### F5. Every robot run now depends on an asset bundle that can fail
* **Ids:** design-1-7. New.
* **Lines:** 70, 228.
* **Problem:** Today, tests without assets skip the bundle wait (`Robot.cs:38-47`). The design makes every run wait on the `Robot` bundle. The wait loop has no timeout or failure exit. If `LoadingComplete` never becomes true when the shader fails to compile, a broken `DepthVisualizationShader.hlsl` hangs every unattended run.
* **Fix:** Say what happens when the bundle fails to load. Add a timeout or fail-fast, or load the depth effect only after `Results.json` and `BackBuffer.png` are written. Stage 5 Z2 (an inline depth shader) would remove this risk entirely.
* **Orchestrator:** not verified whether `LoadingComplete` stays false after a compile error.

### F6. 8x is chosen while the document says gains above 4x are small; fixed 4x is never evaluated
* **Ids:** design-1-5, style-1-M3. Seen before: Stage 5 Z7.
* **Lines:** 15, 35, 263-267, 362-363.
* **Problem:**
  * The comparability argument works equally well for a fixed 4x.
  * 4x halves memory (380 MiB instead of 760 MiB at 4K) and the number of loads in the post-process pass.
  * 8x also adds a fixed cost to the Scene section, which makes the robot less sensitive to the cost of the technique a test measures.
* **Fix:** Add "fixed 4x" as an alternative and give a concrete reason for 8x, or remove the claim.

### F7. Nothing shows that `BasicShader` can output values above 1.0
* **Ids:** design-1-8. Seen before: Stage 6 #8.
* **Lines:** 41, 71, 218.
* **Problem:** If the vertex color is 8-bit UNORM, as in ImGui (`ImGuiEffect.cs:22`), or the output is saturated, the bands stop at 1.0, and the tone-mapping proof fails.
* **Orchestrator:** `BasicShader.hlsl` declares `float4 color : COLOR` under `#pragma Input` and does not saturate, so values above 1 probably survive. The design should cite this, and the spike should check the format in the generated input layout.

### F8. The Rollback section says only `Results.json` changes
* **Ids:** design-1-4, style-1-M1.
* **Line:** 364.
* **Problem:** `DepthBuffer.png` changes from 1-channel grey with a stretch to RGBA with a fixed range, and `BackBuffer.png` changes along edges. "Reverting restores the old frame setup" adds nothing.
* **Fix:** List every changed output, and say what the update to the robot skill doc covers.

### F9. `PixelShaderPostProcess` is in the wrong section
* **Ids:** structural-1-3, style-1-M5, design-1-N4.
* **Lines:** 163, 214.
* **Problem:** The entry is marked "(new, CapriKit.DirectX11)" but sits under "Components in CapriKit.Tests.Tool". `PostProcessPass.Default` uses this type 50 lines earlier.
* **Fix:** Move it to the DirectX11 section, next to `IPostProcess`.

### F10. The "Reason for Rejection" fields name the author and repeat the decision
* **Ids:** structural-1-2, design-1-N1, style-1-N12.
* **Lines:** 243-356.
* **Problem:** All 19 start with "Rejected by author" without a link, which the standard forbids. B, F, G, H, J, K, L, M, P, R and S restate the decision instead of naming the deciding trade-off. The real reasons are already in the Cons.
* **Fix:** Drop the attribution and make each Reason name the deciding Con.
* **Orchestrator:** Severity differs. Structural rates this Major, the other two Nit. The fix is mechanical.

### F11. Alternatives K and L point to a rejected alternative
* **Ids:** structural-1-5.
* **Lines:** 303, 309.
* **Problem:** "In favor of complete pixel shaders (Alternative J)", but J is itself rejected.
* **Fix:** Point to the binding contract in the Technical Plan (lines 150-157) instead.

### F12. "Future Improvements" is an H3 under the NFRs
* **Ids:** structural-1-4, style-1-N13.
* **Line:** 368.
* **Fix:** Make it an H2.

### F13. "Resolved during drafting" duplicates decisions and holds changelog content
* **Ids:** style-1-M6, structural-1-6, structural-1-7.
* **Lines:** 66-75.
* **Problem:** The ImGui guard and "the robot uses ACES" appear on 6 different lines. The date stamps are inconsistent: only some items, and only Alternative P, have them.
* **Fix:** Replace the list with links to the sections that hold each decision, or drop it. Remove the dates.

### F14. Resize memory claim is too strong
* **Ids:** style-1-M4, design-1-N6.
* **Line:** 362.
* **Problem:** D3D11 frees memory only after the GPU is done with it, so both sizes can briefly exist at once.
* **Fix:** State only the order of the calls.

## Nit

* **N1. Nullable `effect` in `Apply`.** Ids: structural-1-9, style-1-N6. Lines 169-170. Step 3 uses `effect ?? Default` and step 4 calls `effect.SetConstants`. Resolve the effect once and use it in both steps.
* **N2. `RenderTarget` is labeled "(exists)" but has changes.** Ids: style-1-N4, structural-1-8. Line 135. The labels are inconsistent throughout lines 135-222, and the meaning of "8x is a fixed choice of the caller" is unclear.
* **N3. `PostProcessPassTests` breaks the "only the default is inline" rule.** Ids: design-1-N4. The depth test effect in `PostProcessPassTests` must be an inline string, because CapriKit.Tests cannot use AssetLibrary shaders. That conflicts with line 40 and Non-Goal line 55. State that test shaders are excluded.
* **N4. "They throw at startup" should say "on the first frame".** Ids: design-1-N5. Line 51. The targets are created in `BeginScene`.
* **N5. Shader-readable depth.** Ids: design-1-N7. Line 137.
  * Every `DepthStencilBuffer` becomes typeless and shader-readable, which can turn off depth compression. Consider making the SRV opt-in.
  * There is no check for multisample-load support for `R32_Float` and `R16G16B16A16_Float`.
* **N6. Combining depth samples is unspecified.** Ids: design-1-N8. Lines 186-190. It does not say whether the 8 samples are averaged by distance or by grey value, or whether "black at depth 0" applies per sample or per pixel.
* **N7. Unstated assumptions.** Ids: design-1-N9.
  * The `IPixelShader` reference stays valid across a hot reload (line 95).
  * Tests that render offscreen cannot access the scene targets (line 232).
  * Nothing in robot mode creates an ImGui context (line 218).
* **N8. Alternative B's Pros only work with an sRGB scene target.** Ids: design-1-N3. Line 247. Point to Alternative P.
* **N9. Wrong line references.** Ids: style-1-N1. Lines 28 and 220. The depth buffers are created at `GameLoop.cs:41`, `GameLoop.cs:139-140` and `Robot.cs:53`, not at 73-77 and 74-77.
* **N10. "Both routes are proven".** Ids: style-1-N2, structural-1-15. Line 41.
  * "Routes" is undefined.
  * "Proven" says too much; use "exercised".
  * "Two curves" omits Off.
  * The bullet holds 5 goals; split it.
* **N11. The pass does not always read all samples.** Ids: style-1-N3. Line 16. It "can read" all color and depth samples.
* **N12. Format name case.** Ids: style-1-N5. Line 198: `R16G16B16A16_FLOAT` should be `R16G16B16A16_Float`.
* **N13. Terms appear before they are defined.** Ids: style-1-N7.
  * `PostProcessPassTests` (line 214).
  * The robot skill doc (line 364).
  * MSAA is never spelled out.
* **N14. One thing has several names.** Ids: style-1-N8. Scene target, off-screen image, MSAA targets and "the targets" all mean the same thing. Use "scene target".
* **N15. Filler and informal wording.** Ids: style-1-N9.
  * "small", "very first", "thin", "bolted onto", "clean", "the pipeline you look at".
  * "(unverified)" is repeated on line 64.
* **N16. CUJ 5 cannot be checked.** Ids: style-1-N10. Line 107. "Its own contrast and saturation" and "full color" give a tester nothing to verify.
* **N17. Hedges.** Ids: style-1-N11.
  * "About 10 lines" (line 278).
  * "If its shader never outputs values above 1.0" (line 343).
  * "FlipDiscard's presentation behavior" (line 242): name v-sync off and G-Sync instead.
* **N18. Ambiguous "which".** Ids: style-1-N13. Line 203: "the same as `SwapChain.Clear` today, which is deleted". Also on line 216, "tool only" tags only some tool types.
* **N19. Frame-flow diagram.** Ids: structural-1-10. On line 120 the box border is 1 column out of line, and the right column is hard to read.
* **N20. Formatting.** Ids: structural-1-11, structural-1-12.
  * Alternative P alone uses nested Cons bullets.
  * Blank lines before lists are inconsistent.
* **N21. `concepts_brief.md` is not linked.** Ids: structural-1-13, design-1-N2. Lines 291 and 297.
* **N22. The solution is stated twice.** Ids: structural-1-14. Lines 13-19 and 31.
* **N23. Unclear wording.** Ids: style-1-N13. Line 371: "unreadable depth images" is vague.
