# Using the monitor's full HDR range

## Context

This came up after HDR output (scRGB) was added to CapriKit.DirectX11 and CapriKit.Tests.Tool on branch `feature/HDR`.

**The setup.**
- A `DisplayPass` scales the final image by `SdrWhiteNits / 80`.
- Tone mapping gets `Headroom = PeakNits / SdrWhiteNits`.
- `ToneMappingTest` draws white, red, green and blue bands from linear 0 to 8. It defaults to Reinhard adjusted for
  headroom, `c / (1 + c / Headroom)`.

**The monitor.** It supports HDR10, HDR10+ and DisplayHDR 400 True Black. It reports a peak of 400 nits, 160 nits for a
full white screen, and Windows' SDR white is 160 nits.

**The question.** Raising the "Peak (nits)" slider in the "Display" window from 400 to 600 seemed to make the right end
of the white band brighter, though that was hard to see. Is that real?

## Why it gets brighter

It is real, and it does not mean the monitor goes above 400 nits. With Reinhard, the white band never reaches the peak
that was set. Raising the peak setting raises the whole curve, so the right end of the band asks for more light, and at
400 nits there was still room for it.

With SDR white at 160 nits and the band's right edge at linear 8: `Headroom = Peak / SdrWhite`, Reinhard gives
`c / (1 + c / Headroom)`, and the result in nits is that value × 160.

| Peak setting | Headroom | Right edge (c = 8) | Middle (c = 1) |
|---|---|---|---|
| 400 (reported) | 2.5 | 1.90 → **~305 nits** | 0.71 → ~114 nits |
| 600 | 3.75 | 2.55 → **~408 nits** | 0.79 → ~126 nits |
| 1000 | 6.25 | 3.51 → ~561 nits | 0.86 → ~138 nits |

- **At the reported peak, the brightest white is only about 305 nits.** Reinhard approaches the headroom but never
  reaches it, and the band stops at linear 8. Roughly 100 nits of the monitor's range goes unused.
- **At 600 the right edge asks for about 408 nits.** That is right at what the monitor can do, so it really does get
  brighter, by about a third.
- **It's hard to see because the eye responds roughly logarithmically.** 305 → 408 nits is a small step. The rest of
  the band brightens by about 10% too, so the contrast between the middle and the end barely changes.

## Above about 600 the monitor decides what happens

When the requested value goes over 400 nits (for example around 561 at a 1000 setting), Windows still sends it in the
HDR10 signal, and the monitor maps it to what it can show. Many monitors start rolling off below their peak, so you may
still see a faint difference there, but it isn't reliable.

## Two monitor effects that confuse a comparison by eye

- **Area-dependent brightness.** The 400 nits only holds for a small bright area; the monitor reports 160 nits for a
  full white screen. A DisplayHDR True Black panel is very likely OLED, and OLEDs dim large bright areas. The white band
  covers a fair part of the window, so its brightness also depends on window size and on what else is on screen.
- **Adaptation.** Your eyes adjust while you move the slider. Switching back and forth quickly between two values is
  more reliable than comparing slowly.

## Option: extended Reinhard with a white point

With Reinhard and this scene, "reported peak" doesn't mean "uses the full range". If the brightest value in the scene
should land exactly on the display's peak, extended Reinhard with a white point `W` is the usual next step. `W` is the
scene value that should map to the peak.

The curve works in headroom units: with `w = W / Headroom` and `x = c / Headroom`,

```hlsl
// Maps c = 0 to 0 and c = W to Headroom; nearly linear for small c
float3 ReinhardExtended(float3 c, float W, float headroom)
{
    float  w = W / headroom;
    float3 x = c / headroom;
    return headroom * saturate(x * (1.0f + x / (w * w)) / (1.0f + x));
}
```

Example for the same setup, with peak 400, headroom 2.5 and `W = 8`:
- the right edge (c = 8) maps to 2.5, which is **400 nits**, the full range;
- the middle (c = 1) maps to about 0.74, about 119 nits, close to plain Reinhard.

**Points to decide before using it.** This is an image-quality decision.
- **Choosing `W`.**
  - A fixed value per scene (8 for `ToneMappingTest`) is simple.
  - A real renderer would derive it from exposure, or auto-exposure, or from a "max scene brightness" setting.
- **Values above `W` clip.** That is the `saturate`. With a `W` that is too low, highlights lose detail.
- **In SDR (headroom 1)** it becomes the classic extended Reinhard, so the same code serves both modes.
- **Other curves that target a display peak.** Hable/Uncharted 2 with a white point, and filmic curves with a
  configurable shoulder, such as AgX or Tony McMapface, are alternatives if Reinhard looks too flat.
