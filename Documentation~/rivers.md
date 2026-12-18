# Rivers

The **Rivers** height layer carves rivers into the ground below it, from the high ground down to the coast, and records
where they ended up (rivers and lakes) so texture rules and placement can use them. It is a `HeightLayer` in a
`TerrainProfile` (`RiverLayer`), takes the engine's seed, and runs in both [execution modes](terrain.md#performance).
It never reads the profile's **Sea Level**: the layer has its own **River Mouth Height**, so changing
the sea level can never move the terrain (the same rule as the masks' Base Height).

Put it after the layers that make the ground and after the masks, so the rivers cut the final shape. The Island,
Archipelago and Mountains templates include it. It shows a warning when no layer above it adds height (nothing to
carve) or when Count is 0.

## How it works

1. **Sources.** The highest point of the terrain is found. The *source line* is a fraction (`SourceMinHeight`) of the way
   from the River Mouth Height up to that highest point. Cells above the line (not on the border) are eligible. Each
   source is the highest of four random eligible cells (a uniform pick would start most rivers on the low ground near
   the coast, where they come out short).
2. **Tracing.** Each river follows the steepest way down over the eight neighbours, on the heights as they were before
   any carving. It stops when it

    - comes down to the River Mouth Height (`RiverEnd.Mouth`, the coast),
    - reaches the edge of the terrain (`RiverEnd.Edge`),
    - reaches a cell of another river (`RiverEnd.Joined`), or
    - runs into a pit with no way down (see *Lakes*).

   With **Start At Top**, the river is then extended uphill from its source: the steepest way up, until no neighbour is
   higher (a peak, or the rim of a crater), without crossing another river, a lake or a blocked area. The source range
   still decides which hills get rivers; the river just begins at their top. A crater's rim is as high as it climbs, so
   the river pours down the outside and never into the crater.

3. **Short rivers are dropped.** A river shorter than `MinLength` is discarded and another source is tried (ten attempts
   per requested river, plus ten). A terrain with little high ground can therefore end with fewer rivers than `Count`.
4. **The channel.** The cell path is smoothed (two rounds of corner cutting, which removes the grid staircase) and
   bent sideways with a slow noise wave (`Meander`), fading to nothing at both ends so a river still starts and ends
   where it was traced. The bed is the lowest the ground has been so far along the river, minus the depth, so
   **the bed never rises downstream**. The channel starts at 70% of its width and 60% of its depth and grows to the full
   values at the end.
5. **Carving.** Every segment of the channel lowers the cells around it towards the bed with a smoothstep cross-section
   (full depth along the middle, fading to the banks). A segment only ever lowers a cell, so the result doesn't depend
   on the order, and rivers never raise the terrain. **Strength** blends between the original and the carved ground.

### Lakes

When a river reaches a cell with no lower neighbour, the water rises in that pit until it finds a
way out, which gives the pit's depth.

- If the pit is shallower than `MinLakeDepth` it is just a dent: the river crosses it along the cheapest route to the
  outlet and carries on.
- Otherwise the river ends in a **lake** (`RiverEnd.Lake`). The terrain keeps its basin; the lake is recorded with its
  centre, its water level (the height where the basin would spill) and its area, for placing a water plane or reeds.
  Several rivers that end in the same basin share one lake. A lake is only recorded if the river that found it is kept.

## Options

| Option | Default | Range | Effect |
|---|---|---|---|
| **Count** | 3 | 0 and up | How many rivers the layer tries to make (per terrain). Rivers shorter than Min Length are dropped, so there can be fewer. |
| **Source Min Height** | 0.6 | 0 - 1 | Where sources can be: a fraction of the way from the River Mouth Height up to the highest point. 0 allows sources anywhere above the mouth; 1 only at the very top. |
| **Start At Top** | Off | | Extends every river uphill from its source to the top of its hill: the peak, or the rim of a crater, so lava or water seems to pour from the summit. |
| **River Mouth Height** | 0.15 | 0 - 1 | Height (fraction of the terrain's height) where rivers stop, and where the source range starts. Set it near your Sea Level so rivers end at the coast, or a little under it so they run on into the water. The Sea Level is not used. |
| **Width** | 12 m | 1 and up | Width of the channel. |
| **Depth** | 4 m | 0 and up | How deep the channel is cut below the ground. |
| **Meander** | 0.3 | 0 - 1 | How much the river winds from side to side (the sideways amplitude is `Meander x 3 x Width`). 0 follows the steepest path exactly. |
| **Min Length** | 150 m | 0 and up | Rivers shorter than this are dropped. |
| **Min Lake Depth** | 3 m | 0 and up | A basin shallower than this is crossed; a deeper one ends the river in a lake. |
| **Surface Material** | None | | Draws a surface along the rivers with this material (see *Surfaces* below). None: no surface. |
| **Surface Width** | 0.8 | 0.1 - 1.5 | Width of the surface as a fraction of the channel's width. |
| **Surface Height** | 0.3 m | 0 and up | How far above the ground the surface lies. |
| **Surface Follow Ground** | Off | | Off: the surface is level across, like water filling the channel. On: it follows the ground across too (see *Surfaces* below). |
| **Surface Edge Softness** | 0 | 0 - 1 | How much of each half of the surface fades out towards its edges (see *Soft edges* below). 0: hard edges. |
| **Surface Edge Noise** | 0 | 0 - 1 | How uneven the edges are: they wander in and out by up to this fraction of half the width. |
| **Surface Edge Noise Scale** | 3 m | 0.1 and up | Length of the edges' bends along the river. |
| **Surface Edge Foam** | 0 | 0 - 1 | Foam along the edges: banks of foam on water, a cooled crust on lava. |
| **Surface End Fade** | 0 m | 0 and up | Distance before a river's end over which its surface fades out and gathers foam. 0: a straight cut. |
| **Strength** (every layer) | 1 | 0 - 1 | Blend between the original ground and the carved ground. |

The templates use Count 3 (Island) or 4 (Archipelago, Mountains), Source Min Height 0.4, a River Mouth Height equal to
the template's sea level, Width 14 m, Depth 6 m and Min Length 100 m (80 m for Mountains).

## Results

After a generation the layer instance holds (not serialized, like the Archipelago's `LastIslands`):

| Member | Content |
|---|---|
| `LastRivers` | `River` structs: `Points` (the bed of the channel, terrain-local meters: X and Z from the terrain's corner, Y above its bottom), `Width`, `End` (`RiverEnd`), `Length`, and `WorldPoint(terrain, i)`. |
| `LastLakes` | `Lake` structs: `Center` (X, Z local), `Level` (meters above the terrain's bottom), `Area` (m2), `Radius`, and `WorldCenter(terrain)`. |
| `PlanRivers(heights, context, random)` | The same rivers and lakes for some heights, without changing them. |

The Inspector shows "Last generation: 3 rivers, 0 lakes" under the layer's fields.

## Surfaces

Give the layer a **Surface Material** to fill its rivers with water, lava or mud. After every **Generate Terrain** the
layer gets one mesh with a strip along each river, under the terrain (a child GameObject named after the layer, with a
`RiverSurfaceObject` component). Generating again replaces it, and **Reset Terrain** removes it. In edit mode it is part of
the same Undo step; in play mode it is built at run time like the rest of the terrain.

The strip follows the river's center line on the **final** ground (after every layer, so layers below the Rivers layer
can still reshape it), raised by **Surface Height** (in a carved channel, about half its **Depth** fills it; lower, the
channel walls hide part of the strip). Across the channel it never rises above the ground in the middle, so
higher banks hide its edges and it hangs down where the ground falls away.

That is right for water, but a narrow stream running across a hillside has one bank higher than the other, and from that
side the bank hides the strip. Turn on **Surface Follow Ground** for lava or mud flowing down slopes: every vertex sits
**Surface Height** above its own ground, so the strip lies over the channel walls and tilts with the hill, and shows from
every side. Give it a little more height (about 0.4 m with 1 m cross-sections), or bumps between vertices poke through.

The strip starts at 40% of its width at the source
and reaches the full **Surface Width** after 4 m, and has a cross-section every meter with five vertices across.

Use a water or river shader. The mesh carries what they need:

| Channel | Content |
|---|---|
| UV0.x | Meters across the strip, 0 to its width |
| UV0.y | Meters along the river from its source, so a shader that scrolls along Y flows downstream |
| UV0.z | The slope there: 0 flat to 1 vertical (where Stylized Water's River Modeler stores its slope) |
| Vertex color | Red and blue 0; green the transparency, alpha the foam (see *Soft edges* below) |

With **Stylized Water 3**, turn on **River Mode** in the material. The mesh has the slope in UV0.z, so leave **Legacy
behaviour** off. The slope foam colors steep stretches: on short, steep rivers raise the slope threshold or lower the
foam so they aren't all foam.

### Soft edges

A strip with straight, parallel sides looks laid on the ground rather than flowing in it. The edge settings write
vertex colors in the channels Stylized Water reads:

- **Surface Edge Softness** puts the second and fourth vertices of each cross-section where the fade starts, and
  sets the green channel from 0 there to 1 at the edges. Turn on **Vertex color transparency (G)** in the material
  (Fog/Density): the strip fades out towards its banks. Raise **Surface Width** a little, since the faded part shows less.
- **Surface Edge Noise** moves each edge in and out along the river, each side with its own noise, and leaves a little
  of the fade inside, so the outline is irregular. The noise comes from where the river starts, so the same terrain
  always gives the same strips.
- **Surface Edge Foam** sets the alpha channel at the edges (half of it at the second and fourth vertices, none in the
  middle). Turn on **Vertex color painting (A)** in the material (Surface Foam): water gets foamy banks; lava, whose
  "foam" is its crust, cools along them.
- **Surface End Fade** fades the last meters of every river to fully transparent, with the edge foam all across, so a
  river that runs on under the sea or into a lake melts into it instead of ending in a straight cut. Give the River
  Mouth Height a little below the water so the river reaches it.

With every edge setting at 0 the vertex colors are all black, which a water shader ignores. Stylized Water's docs
recommend black vertex colors for river meshes for the same reason: white floods every vertex-color option you turn on
(a fully transparent strip, foam everywhere, flat waves).

From code, `RiverSurface.Build(layer.LastRivers, terrain, settings)` gives the same mesh without any GameObject, for your
own objects, and `RiverSurfaceObject.Under(terrain)` finds the layer's surfaces.

## Texture rules along rivers

A texture rule can paint only near the rivers. In the rule, tick **Near Rivers** and set **River Distance** (meters from a
river's centre line, default 30) and **River Blend** (meters over which the paint fades out beyond it, default 15). The
paint then goes only within that distance of the rivers of the last **Generate Terrain** (all enabled Rivers layers of
the engine's Terrain Profile), combined with the rule's other ranges. With no rivers, a rule with Near Rivers paints
nothing.

## Execution

- Rivers pick their sources and paths by comparing heights, so the tiny differences between Burst and managed terrain can
  move a river. On the same ground, both modes carve the same rivers.
- The layer is fast: around 10 ms on a 513 x 513 terrain.

## How many to expect

Some terrains give fewer rivers than **Count**, or none, when the high ground is small or sits near the edge. This is
more common with the Mountains and Archipelago templates than with the Island. Try another seed, a lower **Source Min
Height** or a shorter **Min Length**. Island rivers tend to be short because the ground drops steeply to the coast.

## From code

```csharp
var profile = TerrainProfile.Create(TerrainTemplate.Hills);
var rivers = profile.Add<RiverLayer>();
rivers.Count = 4;
rivers.RiverMouthHeight = 0.1f;          // not the profile's sea level: rivers never read it
rivers.Width = 16f;

TerrainGeneration.Generate(engine);       // engine.TerrainProfile = profile
foreach (var river in rivers.LastRivers)
    Debug.Log($"{river.End}, {river.Length} m, starts at {river.WorldPoint(engine.Terrain, 0)}");
foreach (var lake in rivers.LastLakes)
    Debug.Log($"lake at {lake.WorldCenter(engine.Terrain)}, radius {lake.Radius} m");
```
