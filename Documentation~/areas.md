# Areas

An **area** is a circle or a rectangle on the ground with a soft edge. Positions are in **meters from the center of the
terrain** (X, then Z): (0, 0) is the middle of the terrain, so an area at the default position sits in the middle of the
level whatever the terrain's size or where it is in the world. Areas are used for **blocked areas** and for the **area of effect** of terrain layers, both described on this page.

## The `Area` type

| Option | Default | Effect |
|---|---|---|
| **Shape** | Circle | `AreaShape.Circle` or `AreaShape.Rectangle`. |
| **Center** | (0, 0) | Where the area is, in meters from the center of the terrain. |
| **Radius** | 50 m | Radius of a circle. |
| **Size** | 100 x 100 m | Width (X) and depth (Z) of a rectangle. |
| **Feather** | 20 m | Meters **beyond the edge** over which the area fades out (0 gives a hard edge). |

- `Area.SignedDistance(offset)` is negative inside the shape, zero on the edge and positive outside (a circle is
  `|p - center| - radius`; a rectangle uses the box signed distance, so its corners are exact).
- `Area.Influence(offset)` is **1 inside the shape and falls smoothly (smoothstep) to 0 over the feather outside it**. The
  feather lies outside the shape, so the radius or size you set is fully covered (the same outward blend the texture rules
  use).
- `Area.Contains(offset)` is `SignedDistance <= 0` (the feather is not included).
- From code: `Area.Circle(center, radius, feather)` and `Area.Rectangle(center, size, feather)`.

## Blocked areas

A **blocked area** is a part of the level that must stay clear, for example the middle of a pirate map where the player's
boat appears. Each one has a **Name**, an **Area** and a **Height** (0-1, a fraction of the terrain's height, default 0).
They live on the engine (`LevelDesignerEngine.BlockedAreas`), in the **Blocked Areas** section of its Inspector (the fourth
icon). A new area starts at the center of the terrain; the list can be reordered (areas lower in the list are flattened
later, so they win where they overlap) and the Height is shown in meters next to the field, to compare it with the Sea Level.

A blocked area does four things, and **each can be switched off per area** (all are on by default):

| Switch | Default | Effect when on |
|---|---|---|
| **Flatten Terrain** (`FlattensTerrain`) | on | The ground inside is flattened to **Height** once all the layers have run (the Height field only shows while this is on). |
| **Keep Islands Out** (`BlocksIslands`) | on | The Archipelago Mask plans its islands clear of the area and its feather. |
| **Keep Rivers Out** (`BlocksRivers`) | on | River sources are never inside, and rivers don't run through it. |
| **Block Prefabs** (`BlocksPlacement`) | on | Prefab placement skips the area. |

An area can also be switched off as a whole with the checkbox on its row (`BlockedArea.Enabled`, on by default): it keeps its settings, but flattens and blocks nothing, and the Scene view draws it gray, labelled "(off)".

For example, an area with only **Block Prefabs** on is a spot where no prefabs go but the terrain is untouched (a path or
a building site); with only **Flatten Terrain** on it is a plateau that islands, rivers and prefabs may still use. The
four effects:

1. **Flattens the terrain.** Once all the layers have run, the ground inside is blended towards the area's Height:
   `height = lerp(height, area.Height, area.Influence)`. Below your Sea Level the area is open water for the boat; above it,
   a flat plateau (a spawn arena). The pass runs once on the finished heights, the same way in both execution modes.
2. **Keeps islands out.** The Archipelago Mask plans its islands outside the areas: an island (with its coast noise) is
   rejected if its distance to the area is less than its reach plus the area's feather, so no island is cut in half by the
   flattening.
3. **Keeps rivers out.** River sources are never inside an area, and a river takes the next best way down instead of running
   into one. If every way down leads into an area the river stops there with `RiverEnd.Blocked`. Pits and lakes treat the
   area as a wall.
4. **Blocks prefab placement.** Nothing is placed inside the shape (the feather band is not blocked):

    - Single mode: `ObjectPlacement.IsAllowedAt` is false, `Place` and `Generate` place nothing, the seed is kept and no Undo
      step is recorded (like the slope and height filters).
    - Area mode (Random, Even Spacing and the count-limit passes): points inside are skipped before any random number is
      drawn.
    - The placement tool's disc turns red over a blocked area, in both modes.

    Textures are not affected.

`LevelDesignerEngine.IsBlockedAt(worldPoint)` answers whether a world position is inside an area that blocks prefabs (areas
with Block Prefabs off don't count; always false without a Terrain, because areas are measured from its center).

![A blocked area with its handles in the Scene view](images/blocked-areas.png)

### Scene view

While the engine is selected, every blocked area is drawn as a translucent shape at the height the ground is flattened to,
with its feather outline and a label ("Boat (10 m)"). An area that doesn't flatten the terrain is drawn at the height of the
ground at its center and labelled "(not flattened)". While the Blocked Areas section is open, the selected area also has
handles: drag its center on the ground plane, and its radius (circle) or width and depth (rectangle). Every drag is one Undo
step. The handles are hidden while the placement tool is active, like the sea level arrow.

### From code

```csharp
engine.BlockedAreas.Add(new BlockedArea("Boat", Area.Circle(Vector2.zero, 80f, feather: 40f), height: 0.05f));
engine.BlockedAreas.Add(new BlockedArea("Camp", Area.Circle(new Vector2(200f, 0f), 30f)) { FlattensTerrain = false, BlocksRivers = false }); // only keeps islands and prefabs out
TerrainGeneration.Generate(engine);                 // flattens it, keeps islands and rivers out
ObjectPlacement.PlaceInArea(engine, center, Vector3.up);   // nothing is placed inside

// Without an engine: GenerateHeights takes the areas too.
var heights = TerrainGeneration.GenerateHeights(profile, 513, size, random, ExecutionMode.Burst, engine.BlockedAreas);
```

## Area of effect of a terrain layer

Every terrain layer can be limited to an area, like a layer mask in an image editor: the layer only has effect inside the
area (or, with **Invert**, outside it), fading in and out across the area's feather. Use it to put mountains on one side of
the terrain and plains on the other, to limit an island mask to a region, or to cut rivers only in one part. It is the
**Area of Effect** foldout at the bottom of the layer's box (its title says "(limited)" when it is on).

| Option | Default | Effect |
|---|---|---|
| **Limit to an Area** (`Limit`) | off | Off: the layer acts on the whole terrain, exactly as before. On: the layer is limited to the area. |
| **Shape**, **Center**, **Radius** or **Size**, **Feather** | circle, 200 m, feather 80 m | The area, in meters from the center of the terrain (see *The `Area` type*). |
| **Invert** (`Invert`) | off | Apply the layer everywhere except inside the area. |

### How it works

The terrain generation applies the weight around each limited layer, so no layer needs to support it and custom layers get it too: `result = lerp(before the layer, after the layer, weight)`, where the weight is the area's influence (1 inside, a
smooth fade over the feather, 0 beyond; one minus that with Invert). Because the layer's own **Strength** is already inside
"after the layer", the two multiply: Strength 0.5 inside an area is half the layer, fading out over the feather.

- A layer's random numbers are drawn exactly as before, so switching a layer's limit on or off never changes the other layers.
- A disabled layer ignores its area. Blocked areas still flatten the terrain after all the layers.
- Limiting a layer costs very little in either execution mode.
- Every layer's result is blended by the weight, so it is exact for all of them. The layers that **choose where things go**
  also plan inside their area (when it is not inverted), so they don't waste work or get cut by its edge:

    - **Archipelago Mask:** islands are planned inside the area, each one entirely within it (with Invert, entirely beyond its
      feather), so none is cut by the edge and the count is spread over the area. If the islands are too big for the area you
      get fewer of them, never an error (50 islands of the default size do not fit in a 200 m circle).
    - **Island Mask:** the island is centered on the area and fits its size, instead of being centered on the terrain: Radius and
      Falloff become fractions of the area's own size, and the rest of the terrain is left alone. (Without a limit, or with Invert,
      it works on the whole terrain as before.)
    - **Rivers:** sources are picked inside the area, and the rivers only cut the ground there.
    - **Hydraulic Erosion:** droplets fall in and around the area (it reaches as far as a droplet can travel, so the erosion near
      the border is as it would be on the whole terrain), at the same density per cell, so fewer droplets are dropped in total.
    - Thermal Erosion and the noise layers have nothing to plan: the blend is all they need.
- **A mask only cuts ground away.** The Island and Archipelago masks (and erosion, rivers and Subtract noise) need land to work on:
  limiting a layer that makes the land (a Noise or Ridged Noise) removes the land outside its area, and nothing else will bring
  it back. To get an island in one place and an archipelago in another, give each place its own land layer (limit a Ridged
  Noise to each area) and limit each mask to its area. A limited mask, river or erosion layer shows a warning in its box when no
  enabled layer above it adds height where it acts.
- The area belongs to the layer, so it travels with the Terrain Profile asset, and is copied by templates, **From Profile**
  and `Clone()`.

### Removing the area

Untick **Limit to an Area** to turn it off and keep the settings, or press **Remove Area of Effect** (inside the foldout while
the layer is limited) to turn it off and put the area back to its defaults. Both are Undo steps.

![A layer limited to an area, drawn in blue](images/area-of-effect.png)

### Scene view

While a limited layer is selected in the Terrain Generation section, its area is drawn in blue (blocked areas are red) at the
height of the terrain under its center, with a label ("Ridged Noise: area of effect", or "... everywhere except here" when
inverted). While that section is open you can drag its center and radius (or width and depth); each drag is one Undo step
on the profile asset.

### From code

```csharp
var ridges = profile.Add<RidgedNoiseLayer>();
ridges.AreaOfEffect.Limit = true;
ridges.AreaOfEffect.Area = Area.Rectangle(new Vector2(-250f, 0f), new Vector2(500f, 1000f), feather: 120f); // the west half
// ridges.AreaOfEffect.Invert = true;  // ... or everywhere except there
```

### An archipelago in one place and an island in another

1. Add a **Ridged Noise** (Combine = Max) limited to a west area, and another limited to an east area. They make the land.
2. Add an **Archipelago Mask** limited to the west area: it plans its islands there.
3. Add an **Island Mask** limited to the east area: it shapes that land into one island centred on the area.

The rest of the terrain stays under water.
