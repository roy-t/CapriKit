# Stage 9: Implementation Readiness Test (round 1)

* **Target:** `docs/designs/msaa_postprocess_pipeline.md`, DetailedRange from line 377 to the end (Detailed Implementation Plan and Verification Plan).
* **Goldfish context:** the seven baseline files (`RenderTarget.cs`, `DepthStencilBuffer.cs`, `SwapChain.cs`, `Debug/ImGuiEffect.cs`, `GameLoop.cs`, `Robot.cs`, `CapriKit.Tests/README.md`).
* **Reviewers:** all three completed. None failed.
  * `egm-implementation-readiness` (standard `implementation-readiness-standard`). Verdict: NOT READY. It read only the baseline files.
  * `egm-codebase-details` (standard `implementation-readiness-standard`). It read every file the plan touches.
  * `egm-style`.
* **Round status:** not clean. One Blocker and several Majors are still open.

Ids: `ir-1-n` (implementation readiness), `cb-1-n` (codebase details), `style-1-n`.

## Orchestrator notes

* **Refuted by the codebase reviewer:** ir-1-M3 ("helper APIs uncited, maybe missing") and ir-1-M6 ("vertex color may be UNorm8"). The codebase reviewer checked these against the code:
  * `OM.SetRenderTarget(IRenderTargetView, IDepthStencilView? = null)`, `RS.SetViewport/SetScissorRect`, `DeviceContext.Clear` and `SetupFullScreenTriangle` (`DeviceContextExtensions.cs:31`) all exist.
  * `float4` vertex colors become `R32G32B32A32_Float` (`PrimitiveTranslator.cs:39`), so the 2.57 bands are not clamped.

  The remaining fix for these two findings is to cite the existing APIs, which also helps readers who don't know the code.
* **Confirmed against the code:**
  * the SKILL.md line numbers;
  * the generated members `Constants`, `ConstantsRegister` and `Ps` (`ShaderClassBuilder.cs:57,71`);
  * `InternalsVisibleTo`;
  * the test naming rules;
  * the ImGui guard (`ImGuiController` is the only place that calls `ImGui.CreateContext`).
* **Several findings repeat earlier stages:** build order, spike scope, ACES scaling, `1/60`, and the image-check tolerance. Five reviewers have now raised them independently.

## Blocker

### B1. The steps do not each build
* **Ids:** ir-1-B1, cb-1-1, style-1-1 and style-1-2. Also raised in Stage 6 (#1).
* **Lines:** 379, 407, 449, 504-526 and 592-594.
* **Problem:**
  * Step 2 deletes `ReadDepth` (still called at `Robot.cs:102`) and `SwapChain.Clear` (still called at `GameLoop.cs:74` and `Robot.cs:74`). `CapriKit.Tests.Tool` therefore fails to build from Step 2 until Step 5 is done.
  * Step 4 injects `FrameRenderer`, but it is registered only in Step 5. `Services.Build` uses `ValidateOnBuild = true` (`Services.cs:50-54`), so the tool cannot start after Step 4.
  * "Steps 5 and 6" on line 449 points to a Step 6 that does not exist. The root cause is two numbering schemes in the plan: Steps 1-5 and file items 1-22.
* **Fix:**
  * Move the deletions of `ReadDepth` and `Clear` (and `WriteDepth`) into Step 5, or merge Steps 4 and 5.
  * Register `FrameRenderer` in the step that first injects it.
  * Give the file items their own label, such as "File 15".

## Major

### M1. The spike cannot answer its own question
* **Ids:** cb-1-2, ir-1-M1 and style-1-7. Also raised in Stage 6 (#2).
* **Lines:** 381-387.
* **Problem:**
  * Assets are compiled only when requested (`AssetManager.cs:154-176`). A robot run of an existing test never compiles `ToneMapShader.hlsl`, so the transcoder is never exercised.
  * The generator only sees files listed in `AdditionalFiles` (`ShaderTypeGenerator.cs:33-34`), and the csproj lists every file explicitly. Without item 12, no class is generated, and the spike reports a false failure.
  * The spike does not check `Constants` and `ConstantsRegister` for pixel-only files.
  * Part of the risk is already covered: `Texture2DMS<float4, 8>` parses (`VariableParserTests.cs:82-87`).
* **Fix:**
  * Include the csproj entry in the spike.
  * Add a `ShaderTypeGeneratorTests` case for a pixel-only file.
  * Compile the file through `ShaderCompiler.CompilePixelShader` in a test, or run a scene that requests `ToneMapShader.Ps`.

### M2. The ACES input scale is left to the implementer, and verification depends on it
* **Ids:** ir-1-M2, cb-1-4, style-1-3 and style-1-4. Also raised in Stage 6 (#10).
* **Lines:** 482-484, 107 and 615.
* **Problem:**
  * Without a pre-scale, the curve reaches 1.0 at about 7.24, but the bands run up to 8. So line 615's "never clip" check fails.
  * With the 0.6 pre-scale, the maximum is about 0.983 and nothing clips.
  * `2.51c` is not valid HLSL.
* **Fix:** Settle the scale now and write the exact HLSL expression.

### M3. The image check has no baseline, method or tolerance
* **Ids:** ir-1-M4, cb-1-5 and style-1-6. Also raised in Stage 7 (F3) and Stage 8.
* **Line:** 615, together with Goal 37 and Non-Goal 58.
* **Problem:**
  * No step captures the robot output from before the change, and the old pipeline is gone after Step 2.
  * Storing scene color as float16 flips 8-bit values by ±1 on gradients (ShaderTest's vertex colors) and on the background.
  * SKILL.md:105 tells agents to compare images pixel by pixel.
* **Fix:**
  * Add a step that captures baseline output before any change.
  * State the method and the tolerance, for example a difference of at most 1 per channel away from edges, or say the check is visual.
  * Restrict Non-Goal 58 to timings.

### M4. `StagingBuffer2D` cannot read 4 × `Half` per pixel as written
* **Ids:** cb-1-3, ir-1-N3 and style-1-5.
* **Line:** 466.
* **Problem:** `StagingBuffer2D<T>` reads one `T` per pixel (`StagingBuffer2D.cs:32-42`). The test needs a named 8-byte struct, `{ Half R, G, B, A }`, in the test file.
* **Also:**
  * Clearing sets every sample to the same value, so the test does not prove averaging. Drop "and the averaging" from the description, or draw with partial coverage.
  * The test values are exact in half precision, so use `IsEqualTo` and drop "within half-precision tolerance".
  * Fix the input value; remove "for example".
  * Name the test namespace.

### M5. The order of Robot profiler calls is unclear
* **Ids:** ir-1-M5.
* **Line:** 558.
* **Problem:** "Ending one section after each" does not say whether the CPU PostProcess section closes with `EndSection` or with `EndFrame`, as `Present` does in GameLoop. It also does not say whether `UnsetRenderTargets` falls inside that section. An off-by-one here mislabels `Results.json`.
* **Fix:** Write out the exact call order, as item 15 does for GameLoop.

## Nit

* **N1. `1/60` is integer division, so it is 0.** Ids: cb-1-7, ir-1-N5 and style-1-8. Line 558. Write `1.0f / 60.0f`, like `Robot.cs:79`.
* **N2. `DeviceContext.Clear` overloads.** Ids: cb-1-6. Line 511.
  * The color overload takes separate floats, not a `Color4`.
  * The depth overload clears depth and stencil, while today's code clears depth only on a `D32_Float` target with no stencil.
  * Either accept the stencil clear or add a depth-only clear.
* **N3. DepthStencilBuffer follow-ups.** Ids: cb-1-8 and ir-1-N2. Line 407.
  * `Dispose` must also dispose the shader view. A leaked view shows up through `ReportLiveObjects` and throws.
  * Remove the now-unused `Device` field and its usings.
* **N4. RenderTarget exception message.** Ids: cb-1-9, ir-1-N1 and style-1-10. Line 396.
  * The current message already says what item 1 asks for, while line 135 asks for different wording.
  * Give the exact string or drop the bullet. Stage 5 Z6 suggests dropping it.
* **N5. Shader compiler warnings are errors.** Ids: cb-1-10.
  * `ShaderCompiler` throws on any warning (`ShaderCompiler.cs:106-111`).
  * Require all shaders to compile without warnings. Use a `uint` loop counter to match `GetDimensions`.
* **N6. Debug messages only throw at `Device.LogMessages()`.** Ids: cb-1-11 and style-1-14.
  * `LogMessages()` runs after Present or on `Dispose`. The unit tests and the robot's depth frame never present.
  * Call `Device.LogMessages()` explicitly at the end of each test and after the depth frame.
  * Add an Act line to `Apply_ReadsDepth`.
* **N7. ImGui radio buttons.** Ids: cb-1-12 and style-1-18. Line 580.
  * `RadioButton(string, ref int, int)` cannot bind a property or enum by `ref`, so a local int and a cast are needed.
  * Line 580 uses `!= IntPtr.Zero` while lines 74 and 218 say "is not null". Pick one form.
* **N8. Depth grey levels get sRGB-encoded.** Ids: ir-1-N4 and style-1-20. Lines 492 and 602.
  * Linear 0.125 is written as about 99/255, which is mid grey, not dark grey.
  * White corresponds to the near plane, not the camera.
* **N9. FrameRenderer disposal.** Ids: ir-1-N6. Line 514. Say who disposes it, and that the DI provider is disposed before the device.
* **N10. The robot command line is missing.** Ids: ir-1-N7. Lines 385 and 613-614. Give the exact command or point to SKILL.md.
* **N11. Cite the existing APIs.** Ids: ir-1-M3, downgraded because the APIs exist.
  * `OM.SetRenderTarget`, `SetupFullScreenTriangle` (`DeviceContextExtensions.cs:31`), `DeviceContext.Clear` (`DeviceContext.cs:94-99`).
  * State that the helper sets the topology and clears the input layout.
* **N12. Name the ToneMappingTest vertex type and band coordinates.** Ids: ir-1-M6, downgraded because the color format is fine. Lines 583-585.
* **N13. The Step 5 heading says "robot" but also covers tone mapping and registration.** Ids: style-1-9. Line 540.
* **N14. "The debug layer turns hazards into exceptions".** Ids: style-1-11. Line 457. The debug layer reports; CapriKit's `InfoQueueSubscription` throws, and only in Debug builds.
* **N15. Ownership rationale.** Ids: style-1-15. Line 422. Add that the default shader belongs to `PostProcessPass`.
* **N16. Wording.** Ids: style-1-16, 17, 19 and 21-26.
  * "over a new `InMemoryFileSystem`" should be "using".
  * Use section names instead of indices 0-3.
  * "which is black background" is missing "the".
  * "(Nullable is enabled)" should say why it matters.
  * Line 610 has a clause without a verb.
  * "(root `README.md`)" is cryptic.
  * "verifies the binding order" claims too much.
  * "ImGui looks unchanged" has no reference to compare against.
  * "hot-reloads" does not say what to observe.
