# HDR output: alternatives

> **BLUF:** Recommended: B, a final display pass. Scenes, post-process effects and ImGui all
> write linear color where 1.0 means "SDR white", and only one small engine-owned pass knows
> whether the display is SDR or HDR. It costs one extra full-screen pass and one 1-sample float16
> texture (8 MB at 1024x1024). In return, nothing else changes, and the robot path stays
> byte-for-byte the same.

---

## Alternatives Considered

The two DXGI output paths are scRGB and HDR10.

- **scRGB:** float16 back buffer, `RgbFullG10NoneP709`. It is linear Rec.709, and 1.0 = 80 nits.
- **HDR10:** 10-bit back buffer, `RgbFullG2084NoneP2020`. It needs PQ encoding and a
  Rec.709 → Rec.2020 matrix.

All options below use scRGB, because the pipeline is already linear float.

### A. Always use a float16 scRGB back buffer, and scale in the output merger

- **How it works:**
  - The swap chain is always `R16G16B16A16_Float`, `G10_P709`, even on an SDR display.
  - `PostProcessPass` draws with a blend state of `Src * BlendFactor`, with the blend factor set
    to `paperWhite / 80` in HDR and 1 in SDR. That multiplies every effect's output without any
    shader knowing about it.
  - ImGui gets the same scale as a constant in its internal shader.
- **Pro:**
  - There is one back buffer format and no format switch.
  - It has no extra pass.
- **Con:**
  - The blend-factor multiply is a trick that is easy to forget.
  - ImGui needs its own scale.
  - The robot can no longer read 8-bit sRGB pixels. It needs a CPU float16 → sRGB encode
    (new code plus a test), and `BackBuffer.png` can change by ±1 compared with the baselines.

### B. A final display pass (recommended)

- **How it works:**
  - `FrameRenderer` owns a 1-sample `R16G16B16A16_Float` "display" target.
  - The post-process pass and ImGui draw into it. Values there are linear, and 1.0 = SDR white.
  - A tiny engine-owned `DisplayPass` copies it to the back buffer:
    - in SDR it writes to today's `R8G8B8A8_UNorm` back buffer through the `_SRgb` view, as now;
    - in HDR it multiplies by `paperWhite / 80` and writes to a float16 scRGB back buffer.
- **Pro:**
  - Effects, scenes and ImGui don't change at all.
  - The robot forces SDR, so its output and baselines stay comparable.
  - The display rules live in one ~20-line shader.
- **Con:**
  - One extra full-screen pass, plus 8 MB of VRAM at 1024x1024.
  - `SwapChain` keeps a choice between two formats.

### C. A shared "display" constant buffer that every effect applies (rejected)

The pass binds `b13 { float OutputScale; float Headroom; }`, and every effect multiplies its
output by `OutputScale`. It has no extra pass, but every effect, including future ones, has to
remember to apply it. That is the maintenance cost this task wants to avoid.

### D. HDR10 / PQ (rejected)

The output would need a PQ curve and a gamut matrix, and the result could not be read back as
linear values for debugging. It offers no benefit over scRGB here.

## The one thing that must know about HDR

Tone mapping decides where highlights end up, so it needs the display's **headroom**: peak
brightness divided by paper white. That is 1.0 in SDR and, for example, 1000 / 200 = 5 in HDR.
Every option exposes this as a single number, for example `SwapChain.Headroom`. Only `ToneMapping`
in the test tool reads it. Effects that don't tone map ignore it: values above 1.0 then show up
brighter in HDR and clip in SDR.
