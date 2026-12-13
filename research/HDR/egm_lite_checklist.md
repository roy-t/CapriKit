# HDR output: execution checklist

**Goal.** The DirectX 11 engine outputs HDR as scRGB, and CapriKit.Tests.Tool demonstrates it. Scenes, post-process
effects and ImGui stay unaware of HDR. They write linear color where 1.0 means "SDR white". Only a final `DisplayPass`
and the tone mapper's single `Headroom` value depend on the display. Option B was chosen; see
[egm_lite_alternatives.md](egm_lite_alternatives.md).

**Agreed decisions**
- **SDR white level.** It comes from Windows' SDR content brightness, read through CsWin32 in CapriKit.Win32. A slider
  can override it.
- **Peak brightness.** It comes from `IDXGIOutput6.GetDesc1().MaxLuminance`, read in CapriKit.DirectX11. A slider can
  override it.
- **Display window.** The HDR toggle and both sliders live in a "Display" window that opens from the "@" menu.
- **Effective HDR.** HDR is on when the toggle is on AND the window's monitor is in HDR mode. This is re-evaluated at
  the start of each frame. A display refresh happens when the DXGI factory is stale (`IsCurrent == false`) or the
  window's monitor changes.
- **Tone mapping.**
  - Reinhard becomes `c / (1 + c / Headroom)` and is the default.
  - ACES stays SDR-only, with a comment saying so in the .hlsl and in the .cs.
  - `Headroom = PeakNits / SdrWhiteNits` in HDR, and 1 in SDR.
- **Robot.** It never runs the display update, so it always outputs SDR.

**Review baseline.** Commit `5923875cc349fc0becff444500177b79f8107c68` on `feature/HDR`. The only pre-existing
change is the untracked `research/HDR/`, which holds this session's own artifacts.

## Step 0: baseline and probe

- [x] **Record a baseline.** Build Release and run the robot for `ShaderTest` and `RenderModelTest` into
  `.build\robot\pre-hdr\`. These become the comparison images for Step 6.
- [x] **Probe the monitor.** The results are in "Implementation notes". A throwaway program, not committed, logs `GetDesc1()` for the output that
  shows the tool's window (`ColorSpace`, `MaxLuminance`, `MaxFullFrameLuminance`, `MinLuminance`). It also logs the SDR
  white level once Step 1 exists. This confirms that Windows reports HDR and that the values are plausible before
  anything depends on them.

## Step 1: CapriKit.Win32, SDR white level

- [x] **Generate the bindings.** Add `QueryDisplayConfig`, `GetDisplayConfigBufferSizes`, `DisplayConfigGetDeviceInfo`,
  `DISPLAYCONFIG_SOURCE_DEVICE_NAME`, `DISPLAYCONFIG_SDR_WHITE_LEVEL` and `MONITORINFOEXW` to
  [NativeMethods.txt](../../source/CapriKit.Win32/NativeMethods.txt). The `// Monitor` section, line 92, already has
  `MonitorFromWindow` and `GetMonitorInfo`.
- [x] **New `DisplayConfiguration.cs`.** A public static class that hides native pointers and is stateless.
  - `nint GetMonitor(nint windowHandle)`: wraps `MonitorFromWindow` with `MONITOR_DEFAULTTOPRIMARY`. A zero handle
    returns the primary monitor.
  - `float GetSdrWhiteLevel(nint monitor)`: returns nits.
    1. Get the monitor's GDI device name (`\\.\DISPLAYn`) through `GetMonitorInfo`.
    2. Find the active `QueryDisplayConfig` path whose source device name matches.
    3. Return `SDRWhiteLevel / 1000 * 80`.
    4. Return 80 nits when no path matches.
- [x] **New `CapriKit.Tests/Win32/DisplayConfigurationTests.cs`.** A happy-path test:
  `GetSdrWhiteLevel(GetMonitor(0))` returns a value in [80, 480]. That is the range of the Windows slider.
- [x] **[README.md](../../source/CapriKit.Win32/README.md).** Add one line about `DisplayConfiguration`.

## Step 2: CapriKit.DirectX11, swap chain HDR mode

- [x] **[SwapChain.cs](../../source/CapriKit.DirectX11/SwapChain.cs).**
  - **Formats.** Replace the constant formats at lines 18-19 with a choice based on `IsHdr`:
    - SDR: back buffer `R8G8B8A8_UNorm`, RTV `R8G8B8A8_UNorm_SRgb`, color space `RgbFullG22NoneP709`.
    - HDR: `R16G16B16A16_Float` for both, color space `RgbFullG10NoneP709`.
  - **Keep the window.** Store the `Win32Window`, so the swap chain can find its monitor.
  - **`public DisplayOutput Output { get; }`.** A public record `DisplayOutput(nint Monitor, bool SupportsHdr,
    float MaxLuminance, float SdrWhiteLevel)`.
    - `SupportsHdr` means `ColorSpace == RgbFullG2084NoneP2020`.
  - **`public bool RefreshOutput()`.**
    - It acts when the cached factory reports `IsCurrent == false`, or when
      `DisplayConfiguration.GetMonitor(window)` differs from `Output.Monitor`.
    - In that case it:
      1. creates a new `IDXGIFactory1`;
      2. enumerates adapters and outputs to find the one whose `Description.Monitor` matches;
      3. reads `GetDesc1()` and `DisplayConfiguration.GetSdrWhiteLevel`;
      4. returns `true`.
    - Otherwise it returns `false`. The constructor calls it once.
  - **`public bool IsHdr { get; }` and `public void SetHdr(bool hdr)`.**
    - `SetHdr` is a no-op when nothing changes.
    - Otherwise it disposes the RTV, calls `ResizeBuffers` with the other format and the same flags, calls
      `SetColorSpace1` through `IDXGISwapChain3`, and recreates the RTV.
    - Only call it while no render target is bound, between frames.
  - **`Resize`.** Lines 48-63 keep the current format.
  - **`ReadBackBuffer`.** Lines 83-89 throw `InvalidOperationException` when `IsHdr`, because the pixels are not RGBA8.
- [ ] **[⚠️ UNVERIFIED] DXGI behavior.** Three assumptions:
  - Confirmed by the interactive smoke test: `ResizeBuffers` can switch the format between `R8G8B8A8_UNorm` and
    `R16G16B16A16_Float` on this `FlipDiscard` + `AllowTearing` swap chain.
  - Verified by the Step 7 "Windows HDR toggle" check: a new factory reports the new `ColorSpace` after HDR is toggled
    in Windows.
  - Verified by the same Step 7 check: toggling HDR in Windows makes the old factory's `IsCurrent` false.

  Steps 6 and 7 verify these by hand.
- [x] **[README.md](../../source/CapriKit.DirectX11/README.md).** Add a short "HDR output" section:
  - 1.0 means SDR white;
  - only `DisplayPass` and the headroom depend on the display;
  - call `RefreshOutput`/`SetHdr` between frames.

## Step 3: CapriKit.DirectX11, DisplayPass

- [x] **New `PostProcessing/DisplayPass.cs`.** A public sealed `IDisposable` with inline HLSL, compiled like
  [PostProcessPass.cs](../../source/CapriKit.DirectX11/PostProcessing/PostProcessPass.cs) lines 18-24.
  - **The shader.**
    - It reuses the full-screen-triangle vertex shader source.
    - Pixel shader: `Texture2D<float4> Input : register(t0)`, `cbuffer { float Scale; float3 Padding; }`, and
      `return float4(Input.Load(int3(pos.xy, 0)).rgb * Scale, 1)`.
  - **The API.** `Apply(DeviceContext, RenderTarget input, SwapChain output)`.
    - `Scale = output.IsHdr ? output.Output.SdrWhiteLevel / 80 : 1`, unless the caller overrides it. The slider value
      is passed as a parameter: `float sdrWhiteNits`.
    - It binds the back buffer, draws, then unbinds t0.
- [x] **[IPostProcess.cs](../../source/CapriKit.DirectX11/PostProcessing/IPostProcess.cs) line 16.** Becomes "Output
  linear color where 1.0 is SDR white; values above 1.0 are clipped in SDR and shown brighter in HDR."
- [x] **New `CapriKit.Tests/DirectX11/PostProcessing/DisplayPassTests.cs`.** It follows `PostProcessPassTests`.
  - Apply the pass to a 1-sample float16 input cleared to (0.25, 0.5, 2.0).
  - The output is a float16 `RenderTarget` and Scale = 2.
  - Read it back and expect (0.5, 1.0, 4.0, 1).
  - This needs an `Apply` overload, or an internal one, that takes an `IRenderTargetView` + viewport + scale. The
    `SwapChain` overload only fills those in.

## Step 4: CapriKit.Tests.Tool, display state and frame flow

- [x] **New `DisplaySettings.cs`.** An internal singleton.
  - **Fields.** `bool HdrRequested = true`, `float SdrWhiteNits`, `float PeakNits`.
  - **`float Headroom`.** It is `SwapChain.IsHdr ? max(1, PeakNits / SdrWhiteNits) : 1`.
  - **`void Update()`.** It is called once per frame between frames:
    1. If `SwapChain.RefreshOutput()` returns true, reset `SdrWhiteNits` and `PeakNits` to `Output.SdrWhiteLevel` and
       `Output.MaxLuminance`.
    2. Call `SwapChain.SetHdr(HdrRequested && Output.SupportsHdr)`.
- [x] **[FrameRenderer.cs](../../source/CapriKit.Tests.Tool/FrameRenderer.cs).**
  - **A display target.** Add a 1-sample `R16G16B16A16_FLOAT` `RenderTarget`, created and resized together with
    color and depth at lines 37-42 and 62-66.
  - **`EndScene`.** Line 59 targets the display target instead of the `SwapChain`. It stays bound, so ImGui draws into
    it afterwards.
  - **New `Present(DeviceContext)`.** Runs `DisplayPass.Apply` into the back buffer with `DisplaySettings.SdrWhiteNits`.
- [x] **[GameLoop.cs](../../source/CapriKit.Tests.Tool/GameLoop.cs).**
  - Add a `"Display"` section to both profilers at lines 52-53.
  - Call `FrameRenderer.Present` after `Gui.Render` (line 88) and end the section.
  - Call `DisplaySettings.Update()` right after `HandleResize()` (line 103), before the next frame starts.
- [x] **[Robot.cs](../../source/CapriKit.Tests.Tool/Robot.cs).**
  - Add a `"Display"` section to both profilers at lines 65-66.
  - Call `FrameRenderer.Present` after `EndScene` (line 91), and again after the depth pass (line 114).
  - It never calls `DisplaySettings.Update()`, so it stays SDR.
- [x] **[Services.cs](../../source/CapriKit.Tests.Tool/Console/Services.cs) line 37.** Register `DisplaySettings` as a
  singleton.

## Step 5: CapriKit.Tests.Tool, GUI and tone mapping

- [x] **[MainScene.cs](../../source/CapriKit.Tests.Tool/MainScene.cs).**
  - Add a "Show Display Panel" checkbox to the "@" menu, at lines 71-75.
  - It opens a "Display" window in `UpdatePanels` with:
    - an "HDR" checkbox, disabled through `ImGui.BeginDisabled` when `!Output.SupportsHdr`;
    - an "SDR white (nits)" slider, 80-480;
    - a "Peak (nits)" slider, from SDR white to 10000, logarithmic;
    - a read-only line with the reported values and the current headroom.
- [x] **[ToneMapShader.hlsl](../../source/CapriKit.AssetLibrary/Assets/Shaders/ToneMapShader.hlsl).**
  - **Constants.** They become `uint Method; float Headroom; float2 Padding;`.
  - **Reinhard.** Becomes `c / (1 + c / Headroom)`.
  - **ACES.** Add a comment that it maps to [0, 1] only and so ignores HDR headroom.
- [x] **[ToneMapping.cs](../../source/CapriKit.Tests.Tool/ToneMapping.cs).**
  - Inject `DisplaySettings`.
  - `SetConstants` writes `Headroom`.
  - The default `Method` (line 35) becomes `Reinhard`.
  - Add a comment on `ToneMapMethod.Aces` that it is SDR-only.
- [x] **[ToneMappingTest.cs](../../source/CapriKit.Tests.Tool/Tests/ToneMappingTest.cs) line 51.** Inject
  `DisplaySettings` and pass it to `ToneMapping`.
- [x] **[SKILL.md](../../.claude/skills/robot/SKILL.md).**
  - Sections become Setup/Scene/PostProcess/Display.
  - The robot always renders SDR.
  - ToneMappingTest now defaults to Reinhard.

## Step 6: automated verification

- [x] **Build, tests and format.** `dotnet build` has 0 warnings, the full `dotnet test source\CapriKit.Tests` passes,
  and `dotnet format --verify-no-changes` is clean.
- [x] **Debug robot runs.** `ShaderTest`, `RenderModelTest` and `ToneMappingTest` all exit 0. The debug layer turns
  every warning into an error.
- [x] **Image comparison.** Release robot `BackBuffer.png` for `ShaderTest` and `RenderModelTest` against
  `.build\robot\pre-hdr\`: no channel differs by more than 1/255. The float16 display target adds at most one rounding
  step.

## Step 7: manual verification

[⏳ ACK] This needs the user at the HDR monitor.

- [ ] **Start-up.** HDR starts on, and the "Display" window shows the Windows SDR white level and `MaxLuminance`.
- [ ] **ToneMappingTest.** With Reinhard in HDR the bands get brighter than SDR white, and the "SDR white" slider
  changes the overall brightness.
- [ ] **The HDR checkbox.** Switching it switches the image within one frame. In SDR the desktop and the tool's whites
  match.
- [ ] **Windows HDR toggle.** Toggle HDR in Windows settings while the tool runs:
  - the tool follows;
  - the checkbox shows as disabled while Windows HDR is off;
  - the debug layer stays quiet in a Debug build.
- [ ] **Resize and minimize** in both modes.

## Review fixes (diff review round 1)

- [x] **[1] `DisplayConfiguration.GetSdrWhiteLevel`.**
  - Retry `GetDisplayConfigBufferSizes` and `QueryDisplayConfig` while the result is `ERROR_INSUFFICIENT_BUFFER`.
  - Return `float?`, where `null` means the monitor was not found.
- [x] **[2] `SwapChain.RefreshOutput`.** When the monitor is not found in DXGI, or its SDR white level is unknown, keep
  retrying every frame until both are found.
- [x] **[3] `SwapChain.SetHdr`.** ~~Only switch to HDR when `CheckColorSpaceSupport(RgbFullG10NoneP709)` reports
  `Present`. Otherwise stay in SDR.~~ Reverted, see the review fix notes.
- [x] **[4] `DisplayConfigurationTests`.** Assert that the result is not null, then check the range.
- [x] **[5] `imgui.ini`.** Run `git rm --cached imgui.ini` and add `imgui.ini` to `.gitignore`.
- [x] **[6] `SwapChain.Resize`.** Remove the unused `device` parameter and update `GameLoop`.
- [x] **[7] `SwapChain.ReadOutput`.** Use `QueryInterfaceOrNull<IDXGIOutput6>` and skip outputs without it.
- [x] **[8] Text fixes.**
  - The `DisplayPass.Apply` scale doc.
  - The `GameLoop` comment "Resolve the scene".
  - `DisplayPassTests` asserts with `IsEqualTo`.
- [x] **[9] This checklist.** Link Step 2's DXGI assumptions to Step 7, and clear the Step 0 tag.

## Implementation notes

- **`FrameRenderer.Display(context)`.** This was planned as `Present`. It was renamed so it is not confused with
  `SwapChain.Present`.
- **`DisplayPass.Apply`.** It has a single overload, `(context, input, IRenderTargetView output, viewport, scale)`.
  `DisplaySettings.OutputScale` computes the scale (`SdrWhiteNits / 80` in HDR, 1 in SDR), so the planned `SwapChain`
  overload was not needed.
- **`DisplayConfiguration`.** It is marked `[SupportedOSPlatform(Windows7)]`: the display-config APIs exist since Windows
  7, and CapriKit.DirectX11 targets Windows 7+.
- **Step 0 probe.** The monitor is DISPLAY1 on an RTX 5080. It reports `RgbFullG2084NoneP2020`, 10 bpc, `MaxLuminance`
  400, `MaxFullFrameLuminance` 160 and SDR white 160 nits, so the headroom is 2.5.
- **Step 6 results.**
  - 320 tests pass.
  - The Release images match `pre-hdr` with a maximum difference of 1/255.
  - The new `Display` section runs 1,048,576 pixel-shader invocations.
  - The GPU time of the last section, now `Display`, still absorbs the ~4 ms wait. `PostProcess` dropped to 0.018 ms.
- **Interactive smoke test.** A 12-second Debug run of the interactive tool on the HDR monitor ran without exceptions.
  That run included the switch to the HDR swap chain after the first frame. This covers the `ResizeBuffers`
  format-switch assumption, but not by eye.

- **Review fixes.**
  - Fix [3] was reverted. `CheckColorSpaceSupport` answers for the current back buffer format, so before the switch
    (still `R8G8B8A8_UNorm`) it returns `None` for scRGB and HDR never turned on. `SetHdr` no longer checks: it is only
    called with `true` when Windows reports HDR for the monitor, and `SetColorSpace1` throws on failure, so an
    unsupported color space is not silently ignored.
  - An unresolved output is read again every frame using the current factory. A new factory is created only when the
    old one is stale. `RefreshOutput` returns true only when `Output` actually changed, so the sliders do not reset
    while retrying.

## Pre-review exclusions

These were agreed during the critique.

- **No HDR10/PQ output or HDR metadata.** `SetHDRMetaData` is not used.
- **The robot has no HDR mode**, and `ReadBackBuffer` refuses to run in HDR.
- **ACES is not adapted to HDR.** It stays an SDR curve.
- **No live tracking of Windows' "SDR content brightness" slider.** The value is re-read only when the output refreshes
  (stale factory or monitor change).
- **Slider overrides reset** whenever the output refreshes.
- **ImGui is unchanged.** It draws into the display target, so it follows the SDR-white scale automatically.

---

### 🔍 Assumption Lifecycle Legend:
- `[⚠️ UNVERIFIED]`: Siloed external contract. Requires indisputable evidence to verify.
- `[⏳ ACK]`: Acknowledged assumption. Factual evidence unavailable; risk accepted and opaque-box empirical test strictly scheduled.
