# Terrain generation

The **Terrain Generation** section rewrites the heightmap of a Unity **Terrain** from a **Terrain Profile**.

![Terrain Generation: layer list and selected layer](images/terrain-inspector.png)

## Generate a terrain

1. Assign a **Terrain**, or click **New** to create a 1000 x 200 x 1000 m terrain (heightmap 513) and its data asset.
2. Assign a **Profile**, or click **New** to create one from the Island template. Profiles are also under
   **Create > FUAH Level Designer Pro > Terrain Profile**.
3. Click **Generate Terrain**.

Generation is one Undo step. It uses the engine's [seed](seeds.md), covers the whole terrain, and leaves placed objects
where they are. To rebuild a level, clear the placed objects and place them again.

**Reset Terrain** flattens the terrain to height 0. It doesn't change the seed, the placed objects or the textures.

In play mode, generation writes to a copy of the terrain data, so the asset on disk never changes.

## Profiles and layers

A profile is a reusable asset with an ordered **stack of layers** and a **Sea Level**. Layers run from top to bottom, each
reshaping what the ones above left. The terrain starts flat at height 0.

| Button | Effect |
|---|---|
| **+** | Add a layer, grouped as Shape, Masks, Erosion and Water, and Custom |
| **Duplicate** | Copy the selected layer and its settings right below it |
| **-** | Remove the selected layer |
| Arrows | Reorder |
| Row checkbox | Turn a layer on or off |

Each row shows the layer's name and main settings, an **area** mark when it is limited to an area, and a warning icon when
something is wrong. Type a **Name** in the selected layer's box to tell similar layers apart. **About this layer**
explains the selected layer.

### Which order

1. **Shape:** Noise, then Ridged Noise. Terrace goes after the ground it cuts, which can be after the masks. Crater goes
   after the masks too, so it digs the peaks the islands ended up with, and before Terrace and Rivers.
2. **Erosion:** Hydraulic and Thermal.
3. **Masks:** Island or Archipelago.
4. **Rivers.**

The templates follow this order.

## Templates

Click **Start from template** and choose a template, or **From Profile** to copy the layers of another profile in your
project. Your own templates are simply profiles you saved.

| Template | Layers | Sea level |
|---|---|---|
| **Island** | Noise, Ridged Noise, Hydraulic Erosion, Island Mask, Rivers | 0.15 |
| **Archipelago** | Noise, Ridged Noise, Hydraulic Erosion, Archipelago Mask, Rivers | 0.15 |
| **Mountains** | Noise, Ridged Noise, Hydraulic Erosion, Rivers | 0.10 |
| **Hills** | Noise, Hydraulic Erosion | 0.10 |

A template fills the profile once; the profile doesn't stay linked to it. If the profile already has layers, you choose
**Replace layers** (which also takes the template's sea level), **Add to existing** (which keeps your sea level) or
**Cancel**.

## Sea level

**Sea Level** is the water line, a fraction of the terrain's height. **It never changes the terrain:** raising it floods
more of the same ground. The package doesn't create a water surface; add your own water object at that height.

The Inspector shows the level in meters (for example "15% = 30 m"). While the engine is selected, the Scene view shows a
blue plane at sea level, and you can drag its arrow to change the level. The arrow is hidden while the placement tool is
active.

![Sea level plane and arrow over an island](images/sea-level.png)

The masks have their own **Base Height**, the height of the ground around the islands. The water around an island is as
deep as Sea Level minus Base Height, so keep Base Height below the sea level if you want water around it.

## Shape layers

Every layer has a **Strength** (0 does nothing, 1 is the full effect) and an optional
[area of effect](areas.md#area-of-effect-of-a-terrain-layer).

### Noise

Fractal noise: rolling hills and plains. Use it as the base ground.

| Option | Default | Effect |
|---|---|---|
| **Combine** | Add | **Add** puts hills on top, **Max** keeps the taller of the two, **Subtract** digs basins. |
| **Height** | 0.5 | Height of the noise, as a fraction of the terrain's height. |
| **Scale** | 300 m | Size of the largest features. |
| **Octaves** | 4 | Layers of detail (1 to 8). |
| **Persistence** | 0.5 | How much each octave contributes. Higher is rougher. |
| **Lacunarity** | 2 | How much finer each octave is. |
| **Offset** | 0, 0 | Moves the noise across the terrain, in meters. |

A **Subtract** layer needs ground above it in the stack to dig into.

### Ridged Noise

Sharp mountain crests. It has the Noise options plus **Sharpness** (1 to 4, default 2). To make mountains rise out of
hills, put it after a Noise layer with **Combine = Max**.

### Terrace

Cuts the ground into flat ledges joined by walls: stepped cliffs, mesas, rice fields.

| Option | Default | Effect |
|---|---|---|
| **Step Height** | 0.1 | Height between one ledge and the next, as a fraction of the terrain's height. |
| **Base Height** | 0 | Height of the lowest ledge. Ground below it doesn't change. |
| **Sharpness** | 0.7 | How steep the walls are: 0 changes nothing, 1 gives vertical walls. |

Put it after the layers that make the ground. After a mask, it gives every island its ledges; a **Base Height** just above
the sea level then makes a low shelf around each tall island and keeps the sea floor smooth.

### Crater

Digs a rimmed bowl into the highest peaks: the mouth of a volcano, a caldera, a hollow hilltop.

| Option | Default | Effect |
|---|---|---|
| **Count** | 8 | Most craters to dig. The tallest peaks get them first. |
| **Min Height** | 0.6 | Lowest peak that gets a crater, as a fraction of the terrain's height. |
| **Min Separation** | 40 m | Least distance between two craters' peaks. It is raised to what two of the biggest craters, rims included, need. |
| **Chance** | 1 | Chance a peak gets its crater. The seed decides which ones do. |
| **Min/Max Radius** | 6 / 10 m | Radius from the center to the crest of the rim. Each crater gets one at random. |
| **Depth** | 0.08 | How far the floor lies below the crest, as a fraction of the terrain's height. A floor below the sea level makes a crater lake. |
| **Floor Size** | 0.4 | The flat part of the floor, as a fraction of the radius. |
| **Rim Height** | 0.02 | How much the rim stands above the ground around it. |
| **Rim Width** | 3 m | Width of the slope from the crest down to the ground outside. |
| **Floor Noise** | 0.15 | How much noise roughens the floor, as a fraction of the depth. |
| **Irregularity** | 0.25 | How much noise bends the rim out of a circle. |

The rim's crest sits at the height the ground has around the peak at that distance, so the bowl joins the flank without a
step, and the crater cuts the top off the peak. With a [Cone](#cones) island this makes a volcano.

After generating, the layer's `LastCraters` lists each crater's center, radius, floor height and crest height, so you can place
a lava pool, a lake or smoke in it (see [scripting](scripting.md)). When the layer is limited to an [area](areas.md#area-of-effect-of-a-terrain-layer),
only peaks inside the area get a crater, and only those are listed (with Invert, only the ones outside).

## Mask layers

Masks cut ground away, so they need a shape layer above them.

### Island Mask

Fades the terrain down toward its edges, leaving one island.

| Option | Default | Effect |
|---|---|---|
| **Shape** | Circle | Circle or Square. |
| **Profile** | Dome | **Dome** keeps the ground the layers above made and slopes down to the sea over the Falloff. **Cone** makes the whole island one slope from the coast up to the middle (see [Cones](#cones)). |
| **Cone Curve** | 1.5 | The cone's flank. Only used by the Cone profile. |
| **Radius** | 0.8 | Where the coast ends, as a fraction of the distance from the center to the edge. |
| **Falloff** | 0.3 | Width of the slope down to the sea. The Cone profile ignores it. |
| **Base Height** | 0 | Height of the ground outside the island. |
| **Coast Noise** | 0.2 | How much the coastline bends. |
| **Coast Scale** | 150 m | Size of the bays and capes. |

### Archipelago Mask

Leaves several separate islands. Their positions and sizes follow the seed. If they don't all fit, fewer are placed.

| Option | Default | Effect |
|---|---|---|
| **Count** | 4 | How many islands to place. |
| **Min/Max Radius** | 0.15 / 0.3 | Island radius, as a fraction of the distance from the center to the edge. |
| **Min Spacing** | 0.1 | Least sea between two coasts, in the same units. Islands never merge. |
| **Profile** | Dome | **Dome** keeps the ground the layers above made and slopes down to the sea over the Falloff. **Cone** makes each island one slope from its coast up to its peak (see [Cones](#cones)). |
| **Cone Curve** | 1.5 | The cones' flank. Only used by the Cone profile. |
| **Min/Max Height** | 0.35 / 0.7 | Each island gets a random peak in this range, as a fraction of the terrain's height. |
| **Falloff** | 0.5 | Width of each island's slope, as a fraction of its radius. The Cone profile ignores it. |
| **Base Height** | 0 | Height of the ground outside the islands. |
| **Coast Noise** | 0.4 | How much each coast bends, as a fraction of its own radius. More noise needs more room. |
| **Coast Scale** | 150 m | Size of the bays and capes. |

Keep **Min Height** above the sea level, or islands stay under water. If it is below **Base Height**, those islands become
dents, and the layer warns you.

### Cones

With the **Cone** profile a mask no longer leaves the ground as it found it: the land rises in one slope from the coast
to the middle of the island, where it reaches its peak, and the ground the layers above made is only the roughness on
top of that slope. A flat, bumpy ground under a Cone mask gives smooth volcano flanks; a strongly noisy one gives craggy
peaks. A Square Island Mask gives a pyramid.

**Cone Curve** sets the flank. At 1 the slope is straight. Above 1 it is gentle at the bottom and steepens toward the top
(1.5 to 2 looks like a volcano); below 1 it is steep at the coast and flattens out (a shield). The sea hides the lowest part
of the slope, so a cone island's visible radius is smaller than its **Radius**: a cone with a peak at 90% of the terrain's
height and a curve of 1.5 shows about half of its radius above a sea level at a third.

For a flat-topped island with steep sides (a mesa), keep the **Dome** profile and lower the **Falloff**.

## Other layers

- [Erosion](erosion.md): Hydraulic Erosion and Thermal Erosion.
- [Rivers](rivers.md).
- [Custom layers](custom-layers.md): your own.

## Performance

**Execution**, in the **Settings** section, picks **Burst (jobs)**, the default and much faster, or **Managed**, plain C#.
As a rough guide, a 513 x 513 Island without erosion or rivers takes about 20 ms with Burst and 640 ms with Managed.
Times depend on your computer. Noise and mask layers give the same terrain in both modes, within rounding; [erosion](erosion.md) gives the same
kind of terrain but not identical values.

## From code

See [Scripting](scripting.md#terrain).
