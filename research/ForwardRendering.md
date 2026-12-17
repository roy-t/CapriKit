# Forward rendering for a Transport Tycoon-like game

## Context
CapriKit and `CapriKit.Tests.Tool` use very simple rendering: one hard-coded directional light with Lambert shading in `ModelShader.hlsl` and `InstancedModelShader.hlsl`. My old engine was deferred. For the new one I want:

- The crispness of MSAA, which doesn't combine well with standard deferred rendering.
- Physically based lighting, but readable first: objects must be easy to pick out from the background.
- A game that is mostly played from a birds-eye view, in the spirit of Transport Tycoon.
- Something one developer can build and maintain.

What exists already: 8x MSAA, a float render target, reverse-Z, instancing, and tone mapping per sample before the resolve. Everything below is a plan, none of it is built.

## Conclusion
Stay with **forward rendering**. Deferred pays off with many lights and heavy overdraw. Seen from above there is little overdraw and one dominant light, the sun.

Two topics deserve the most attention, because they fit this game better than the standard solutions do:

1. **[A world-space light grid](#the-light-grid)** for night scenes with many lights.
2. **[Thin geometry](#thin-geometry-wires-rails-and-fences)**: power lines, rails and fences become thinner than a pixel, and MSAA alone does not fix that.

### Alternatives considered

| Technique | MSAA | Many lights | Effort | Verdict |
|---|---|---|---|---|
| Forward | Native | Poor | Low | Start here |
| **Forward + world-space light grid** | Native | Good | Low-medium | **The goal** |
| Clustered forward | Native | Very good | Medium | Fallback if the grid falls short |
| Forward+ (tiled) | Good, tile culling needs a depth prepass | Good | Medium | Clustered is nicer |
| Deferred + MSAA | Per-sample G-buffer and edge shading | Very good | High | Fights the goals |
| Visibility buffer | Per-sample work at edges | Very good | High, awkward in DX11 | Overkill |

## The light grid

### The idea
Forward+ and clustered rendering divide the *screen* or the *view frustum* into cells and find the lights in each cell. They have to, because they must work for any scene. A tycoon map is almost flat, so we can divide the *world* instead: lay a 2D grid over the map and store for each cell which lights reach it. The pixel shader finds its cell from `worldPosition.xz`.

### Why it fits this game so well
- **It doesn't depend on the camera.** Panning, rotating and zooming never require a rebuild. Screen-based cells must be refilled whenever the camera moves.
- **Zooming out doesn't make it slower per pixel.** A world cell always holds the same lights. A screen tile covers more world when zoomed out, so it collects more lights, exactly when a tycoon player looks at a whole city.
- **Most lights never move.** Street lights, stations and factories only change when the player builds something.
- **No depth prepass and no compute shader.** Binning is a small loop on the CPU, which can be unit tested without a GPU.
- **Easy to debug.** Color the ground by light count and you see a heat map of the grid.
- **Reusable.** World-space decals (dirt, oil, tire marks) can go in the same cells, see technique 2 in `Stamping labels on textureless models.md`.

### Data
```hlsl
struct Light
{
    float3 position;
    float range;
    float3 color;       // multiplied by intensity
    float spotScale;    // 0 for point lights
    float3 direction;
    float spotOffset;   // 1 for point lights
};

struct Cell
{
    uint offset; // first entry in LightIndices
    uint count;
};

StructuredBuffer<Light> Lights : register(t18);
StructuredBuffer<Cell> Cells : register(t19);
StructuredBuffer<uint> LightIndices : register(t20);
```

A point light is a spot light whose cone never cuts anything off, so one buffer serves both without a type field.

### Shader
```hlsl
float3 LocalLights(Surface s)
{
    int2 cell = (int2) floor((s.position.xz - GridOrigin) / CellSize);
    if (any(cell < 0) || any(cell >= (int2) GridSize)) { return 0.0f; }

    float3 color = 0.0f;
    Cell c = Cells[cell.y * GridSize.x + cell.x];
    for (uint i = 0; i < c.count; i++)
    {
        color += LocalLight(s, Lights[LightIndices[c.offset + i]]);
    }
    return color;
}

float3 LocalLight(Surface s, Light light)
{
    float3 toLight = light.position - s.position;
    float distance = length(toLight);
    float3 L = toLight / max(distance, 0.001f);

    // Inverse square falloff that fades smoothly to zero at the light's range
    float window = saturate(1.0f - pow(distance / light.range, 4.0f));
    float attenuation = window * window / (distance * distance + 1.0f);
    float cone = saturate(dot(-L, light.direction) * light.spotScale + light.spotOffset);

    return Brdf(s, L) * light.color * attenuation * cone;
}
```

### Binning
```csharp
// A light goes into every cell that its range touches
foreach (var (index, light) in lights.Index())
{
    var min = ToCell(light.Position - new Vector3(light.Range));
    var max = ToCell(light.Position + new Vector3(light.Range));
    // snip: clamp to the grid, loop over min..max, skip cells outside the circle, add index to the cell
}
// snip: flatten the lists per cell into Cells (offset, count) and LightIndices
```

Example size: a 1024 x 1024 m map with 16 m cells has 64 x 64 = 4096 cells, so `Cells` is only 32 KB.

### Gotchas
- **Lights need a finite range.** Without a cutoff every light is in every cell.
- **Cell size is a trade-off.** Small cells hold fewer irrelevant lights, large cells need fewer index entries. Start near the range of a street light and measure.
- **Height is ignored.** A tall building with lights on every floor puts them all in the same few cells. The distance check still gives the correct image, it only costs time. If it becomes a problem, split the cells into a few height layers, or fake lit windows with emission.
- **Moving lights** such as headlights do need binning every frame. Rebuild everything first, that is probably fast enough. If not, keep one grid for static lights and one for moving lights.
- **Light leaks through walls**, because these lights cast no shadows. Short ranges and downward-facing spots hide most of it.

## Thin geometry: wires, rails and fences

### The problem
MSAA improves edges, but it still only tests 8 points per pixel. An object thinner than a pixel can fall between them. It then breaks up into dashes that crawl when the camera moves. This game is full of such objects, and they are seen from far away.

Sizes in pixels at 1080p with a 30 degree vertical field of view:

| Object | 100 m | 250 m | 500 m | 1000 m |
|---|---|---|---|---|
| Power line (3 cm) | 0.6 | 0.24 | 0.12 | 0.06 |
| Rail head (7 cm) | 1.4 | 0.56 | 0.28 | 0.14 |
| Fence post (10 cm) | 2.0 | 0.8 | 0.4 | 0.2 |
| Space between sleepers (60 cm) | 12 | 4.8 | 2.4 | 1.2 |
| Space between rails (1.435 m) | 29 | 12 | 5.8 | 2.9 |

So sub-pixel rails and wires are the normal case here, not an exception.

### The solution: never thinner than a pixel, fade instead
This is Emil Persson's "phone-wire AA". When an object would become thinner than a pixel, the vertex shader widens it to exactly one pixel and lowers its opacity by the same factor. A wire that should cover 25% of a pixel becomes one pixel wide at 25% opacity. The average brightness stays correct, but the line is continuous and stable.

```hlsl
// Half the size of a pixel in world units at a distance of 1.
// Computed on the CPU: 1 / (Projection.M22 * viewportHeight)
float HalfPixel;

// w is the w component of the clip-space position of the center line
float WidenRadius(float radius, float w, out float fade)
{
    float widened = max(radius, w * HalfPixel);
    fade = radius / widened;
    return widened;
}
```

### Power lines
Don't model these. Draw each span as a camera-facing ribbon, generated in the vertex shader from a small buffer with one entry per wire:

```hlsl
struct Wire
{
    float3 start;
    float radius;
    float3 end;
    float sag;
};

// Triangle strip, one instance per wire, 2 * (SEGMENTS + 1) vertices
PS_INPUT VS(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    Wire wire = Wires[instanceId];
    float t = (vertexId / 2) / (float) SEGMENTS;
    float side = (vertexId & 1) ? 1.0f : -1.0f;

    // A parabola is close enough to a real hanging cable
    float3 center = lerp(wire.start, wire.end, t);
    center.y -= wire.sag * 4.0f * t * (1.0f - t);
    float3 tangent = wire.end - wire.start;
    tangent.y -= wire.sag * 4.0f * (1.0f - 2.0f * t);

    float fade;
    float w = mul(ViewProjection, float4(center, 1.0f)).w;
    float radius = WidenRadius(wire.radius, w, fade);

    float3 across = normalize(cross(tangent, CameraPosition - center));
    float3 position = center + across * side * radius;
    // snip: output the clip-space position, side and fade
}
```

- Draw wires after all opaque objects with alpha blending (`NonPreMultiplied`), depth testing on and depth writes off (`ReverseZReadOnly`).
- Near the camera, use `side` to fake a round normal. Once the wire is faded the normal varies within a single pixel, so blend to one constant normal to prevent sparkle.
- Wires need no LOD meshes. Far away, only lower the number of segments.

### Rails
Rails use the same trick, but widen *sideways along the ground* from the center line of each rail. The vertex shader must therefore know that center line. The CKT format only stores a position and a normal, so there are two options:

- Generate rails from the track curve at runtime, where the center line is known. Preferred, since curved track needs generated geometry anyway.
- Add the offset from the center line as an extra vertex attribute.

Sleepers are a different problem. They are a *repeating pattern*, and patterns close to the pixel size cause moiré. Widening doesn't help there, fading the contrast does:

| Distance | Track |
|---|---|
| Near | Real geometry for rails and sleepers |
| Middle | Widened, fading rails. Sleepers fade into the average color of the track bed |
| Far | One strip with the average color of the whole track, itself never thinner than a pixel |

Choose the steps by size in pixels, not by distance, so they keep working for any resolution and zoom level.

### Fences, pylons and other thin parts
- **Fence wires and railings:** the same ribbon as power lines.
- **Fence posts and lattice pylons:** use widened lines for the beams, or an LOD that replaces the lattice with a simpler, partly transparent shape.
- **Foliage:** low-poly modeled trees, or alpha-to-coverage for leaf textures. `BlendStates` has no alpha-to-coverage state yet.

### Making them look great, not just correct
- **Fade floor.** Physically correct wires vanish when zoomed out. For gameplay a player should still see where the power lines run, so limit the fade to a minimum, for example `max(fade, 0.3f)`. Make it a setting and judge it by eye.
- **Exaggerate.** Tycoon games rarely use real proportions. Making rails two or three times thicker solves part of the problem before any shader is involved.
- **High roughness.** Shiny thin objects sparkle. Let the roughness go up as `fade` goes down.
- **Shadows.** Wires are thinner than a shadow map texel and give broken, flickering shadows. Leave them out of the shadow map, and leave rails out too since they lie on the ground.
- **Test it in motion.** A still image hides the problem. Make a test scene in `CapriKit.Tests.Tool` with wires, rails, sleepers and fences at several distances and a slowly moving camera, with the techniques switchable.

## Organizing the shaders
Deferred gives each light its own shader. In forward rendering each object's shader computes all lighting, but it only has to be written once. Split the work in two:

- **Surface:** what is this pixel made of? Different for each kind of object.
- **Lighting:** how does light hit it? One shared function.

```hlsl
// Includes/Lighting.hlsl
struct Surface
{
    float3 position;
    float3 normal;
    float3 baseColor;
    float metallic;
    float roughness;
    float3 emission;
};

float3 Shade(Surface s)
{
    return s.emission + Ambient(s) + Sun(s) * SunShadow(s.position) + LocalLights(s);
}
```

```hlsl
// RailShader.hlsl
float4 PS(PS_INPUT input) : SV_Target
{
    Surface s = RailSurface(input); // the only rail-specific part
    return float4(Shade(s), 1.0f);
}
```

Water or foliage can call `Ambient`, `Sun` and `LocalLights` in their own combination when they need a different response to light.

### Bind once per frame

| Frequency | Contents | Slots (example) |
|---|---|---|
| Per frame | Camera, sun, ambient, shadow map, cubemap, lights, grid | `b1`, `t16+` |
| Per model | Materials, triangles | `t0`, `t1` |
| Per draw | Instances, constants | `b0`, `t2` |

`Lighting.hlsl` declares the per-frame slots and a single C# class fills and binds them before anything lit is drawn. The HLSL generator already resolves includes, so the slots should be available from the class generated for `Lighting.hlsl`.

- There is always exactly one sun and one ambient light, so they are plain fields in the per-frame constant buffer.
- The frame slots are reserved. A pass that reuses them silently replaces the lighting data.
- Unbind the shadow map as a shader resource before rendering to it, otherwise DX11 sets that slot to null and only the debug layer tells you.

## Lighting and readability
- **Direct light:** GGX specular and Lambert diffuse. `metallic` and `roughness` are already in the materials. Diffuse is divided by pi, so the sun needs an intensity of about pi to keep the current brightness.
- **Ambient light:** start with a blend between a sky and a ground color based on `normal.y`. Metals need something to reflect or they turn nearly black, so add a small prefiltered cubemap later.
- **Sun shadows:** these anchor objects to the ground. From above, one or two shadow maps fitted to the view may be enough. Snap them to texels to prevent shimmer, and use PCF since MSAA doesn't smooth shadow edges.
- **Ambient occlusion:** SSAO is awkward with MSAA. Bake it per vertex in the Blender export, or derive it from a top-down height map of the world, which uses the same "the world is almost flat" idea as the light grid.
- **Color:** keep the terrain low in contrast and saturation, and save strong colors for vehicles and buildings.
- **Tone mapping:** ACES shifts hues. Khronos PBR Neutral is designed to preserve base colors, but has to be adapted to the HDR headroom.
- **Outlines:** only for hovered or selected objects. An inverted hull gets MSAA for free, but needs smoothed normals on hard-edged models.

### Other things MSAA doesn't solve
- **Specular shimmer:** MSAA shades once per triangle per pixel. Geometric specular AA helps on curved surfaces. Flat facets, like container corrugation, need LODs and a higher roughness.
- **Tiny triangles:** every triangle in a pixel runs the pixel shader again, so LODs matter for performance too.
- **Memory:** at 4K, 8x MSAA with RGBA16F color and 32-bit depth takes about 800 MB. 4x halves that, so make the sample count a setting.

## Suggested order
1. `Lighting.hlsl` with `Surface`, `Shade()`, GGX, the sun and sky/ground ambient light. Use it in both model shaders, which now duplicate their lighting.
2. Sun shadow map.
3. Thin geometry test scene, then power lines as ribbons. This depends on nothing else, so it can move forward.
4. Rails with widening and the track LODs.
5. Neutral tone mapper and environment reflections.
6. Baked or height-map ambient occlusion.
7. Local lights with a plain loop over all lights, then the light grid. Only the loop in `LocalLights` changes.
8. Selection outlines.

## Open questions
- What are the real zoom limits and field of view? They decide how thin things get, and where the LOD steps go.
- Is the map flat enough for a grid without height layers, also with hills and skyscrapers?
- What fade floor looks good for wires, and should it differ for rails?

## Further reading
These are from memory, so look them up by title.
- Emil Persson (Humus), "Phone-wire AA"
- Ola Olsson, Markus Billeter and Ulf Assarsson, "Clustered Deferred and Forward Shading" (2012)
- Yusuke Tokuyoshi and Anton Kaplanyan, "Improved Geometric Specular Antialiasing" (2019)
- Jason Mitchell, Moby Francke and Dhabih Eng, "Illustrative Rendering in Team Fortress 2" (2007)
- Google, "Physically Based Rendering in Filament"
- Khronos, "PBR Neutral Tone Mapper"
