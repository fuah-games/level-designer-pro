# Erosion

Two height layers make terrain look weathered: **Hydraulic Erosion** (water carving valleys) and **Thermal Erosion**
(steep ground crumbling). Both are `HeightLayer`s in a `TerrainProfile`, run in the order of the layer stack, take the
engine's seed, and have a managed reference implementation and a Burst (jobs) implementation. Neither uses the sea
level: changing it never changes the eroded terrain.

Put them after the layers that make the ground (Noise, Ridged Noise) and before the masks (Island Mask, Archipelago
Mask), so the masks keep a clean coast. The Island, Archipelago, Mountains and Hills templates already include
Hydraulic Erosion in that position. An erosion layer with nothing above it that adds height shows a warning in the
Inspector, because the terrain starts flat and there is nothing to erode.

## Hydraulic Erosion

### The concept: droplets

The layer simulates rain. A **droplet** is one imaginary raindrop, and the layer drops thousands of them on the
terrain one after another (method after Beyer, and the implementation popularized by Sebastian Lague). Each droplet:

1. **Lands** at a random position. The positions come from the seed, so the same seed gives the same rain.
2. **Rolls downhill**, following the slope of the ground. Some inertia keeps it from turning sharply.
3. **Picks up sediment** while it moves fast down steep ground. This lowers the ground and carves channels.
4. **Drops sediment** when it slows down (flat ground, or going uphill). This fills hollows and raises valley floors.
5. **Dies** after `Lifetime` steps, when it leaves the map, or when it can't move. Its water evaporates a little at
   every step, so it carries less as it goes.

One droplet changes almost nothing. Thousands together carve gullies and valleys, because streams keep following and
deepening the same low paths, and deposition smooths the valley floors.

The sediment a droplet can carry (its *capacity*) grows with its speed, its water and the steepness of the slope it is
on. A droplet carrying more than its capacity deposits the surplus; one carrying less picks up more. Going uphill, it
fills the hollow it is in up to the new height.

Heights are processed in **cell units** (height in meters divided by the size of one heightmap cell), so slopes are
real slopes and a taller terrain erodes more. Speed follows physics (downhill speeds a droplet up, uphill slows it
down).

### Options

| Option | Default | Range | Effect |
|---|---|---|---|
| **Droplets** (`DropletsPer1000Cells`) | 200 | 0 and up | How much rain, per 1000 heightmap cells. It is a density, so a bigger heightmap gets proportionally more droplets and looks alike. More droplets erode more and take longer. The Inspector shows the total (513 x 513 gives 52,634 droplets). |
| **Erosion** | 0.3 | 0 - 1 | How quickly droplets pick up sediment from the ground. |
| **Deposition** | 0.3 | 0 - 1 | How quickly droplets drop the sediment they carry above their capacity. |
| **Evaporation** | 0.01 | 0 - 0.5 | How much of a droplet's water evaporates each step. Higher values give shorter, weaker streams. |
| **Lifetime** | 30 | 1 and up | How many steps a droplet rolls before it disappears. Higher values give longer channels. |
| **Strength** (every layer) | 1 | 0 - 1 | Blend between the original ground (0) and the fully eroded ground (1). |

**Advanced** (a foldout in the Inspector, good defaults):

| Option | Default | Range | Effect |
|---|---|---|---|
| **Inertia** | 0.05 | 0 - 0.95 | How much a droplet keeps its heading instead of turning downhill. 0 follows the slope exactly; higher values make straighter, wider channels. |
| **Capacity** | 4 | 0.1 and up | How much sediment a droplet can carry relative to its speed, water and the slope. Higher values carve deeper channels before depositing. |
| **Min Slope** | 0.01 | 0 and up | The least slope that still counts for capacity, so droplets on flat ground still pick up a little. |
| **Gravity** | 4 | 0 and up | How fast droplets speed up going downhill and slow down going uphill. |
| **Brush Radius** | 3 | 1 - 8 cells | Radius of the area a droplet erodes around itself. Larger values give smoother, wider valleys. |

### Execution and results

- Droplets run one after another, because each one changes the ground the next ones roll over. The Burst version is a
  single-threaded job.
- Erosion is **chaotic**. Burst and managed code round numbers very slightly differently, and thousands of droplets
  amplify it. The two modes produce the **same kind of terrain** but **not identical heights**. Each mode always gives the
  same result for the same seed, and layers below erosion use the same random numbers in both.
- On a 513 x 513 terrain, erosion takes about 320 ms managed and 150 ms with Burst on the development machine, measured in
  the Editor.

## Thermal Erosion

Ground steeper than the **Talus Angle** crumbles, and the material slides down to the lower neighbours, so cliffs soften
into scree slopes and sharp peaks round off. It only limits how steep the ground can be; it does not carve valleys (use
Hydraulic Erosion for that).

Each pass, every cell decides how much to send to each lower neighbour (eight directions, diagonals count a longer
distance): only down slopes steeper than the talus, split in proportion to how far past it each one is, and never more
than half of the biggest excess in total. Then every cell adds what it receives. Nothing is written while it is read,
so cells are independent and run in parallel. Material is moved, not lost (the total height is conserved, except where
clamped to the 0-1 range).

| Option | Default | Range | Effect |
|---|---|---|---|
| **Talus Angle** | 35 | 1 - 89 degrees | The steepest slope, in degrees from flat, the ground keeps. Lower values give gentler terrain. |
| **Iterations** | 50 | 1 - 500 | Passes of sliding. Material moves one cell per pass, so large steep terrain needs many. More passes settle the slopes closer to the Talus Angle. |
| **Strength** (every layer) | 1 | 0 - 1 | Blend between the original and the settled ground. |

Because material moves one cell per pass, a steep terrain settles gradually. In one test, a 62 degree slope on a 129 x 129
heightmap with a 20 degree Talus Angle was still at about 40 degrees after 60 passes and 25 degrees after 200.

## From code

```csharp
var profile = TerrainProfile.Create(TerrainTemplate.Hills);
var erosion = profile.Add<HydraulicErosionLayer>();
erosion.DropletsPer1000Cells = 300f;
erosion.Advanced.BrushRadius = 4;
profile.Add<ThermalErosionLayer>().TalusAngle = 30f;

int droplets = erosion.DropletCount(513);                                     // for example, to show the cost
var heights = TerrainGeneration.GenerateHeights(profile, 513, size, random, ExecutionMode.Burst);
```
