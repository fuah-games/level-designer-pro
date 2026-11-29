# Rivers

The **Rivers** height layer carves rivers into the ground below it, from the high ground down to the coast, and records
where they ended up (rivers and lakes) so texture rules and placement can use them. It is a `HeightLayer` in a
`TerrainProfile` (`RiverLayer`), takes the engine's seed, and has a managed reference implementation and a Burst
implementation. It never reads the profile's **Sea Level**: the layer has its own **River Mouth Height**, so changing
the sea level can never move the terrain (the same rule as the masks' Base Height).

Put it after the layers that make the ground and after the masks, so the rivers cut the final shape. The Island,
Archipelago and Mountains templates include it. It shows a warning when no layer above it adds height (nothing to
carve) or when Count is 0.

## How it works

1. **Sources.** The highest point of the terrain is found. The *source line* is a fraction (`SourceMinHeight`) of the way
   from the River Mouth Height up to that highest point. Cells above the line (not on the border) are eligible. Each
   source is the highest of four random eligible cells (a uniform pick would start most rivers on the low ground near
   the coast, where they come out short). Every attempt draws its numbers from the layer's `SeededRandom`.
2. **Tracing.** Each river follows the steepest way down over the eight neighbours, on the heights as they were before
   any carving. It stops when it

    - comes down to the River Mouth Height (`RiverEnd.Mouth`, the coast),
    - reaches the edge of the terrain (`RiverEnd.Edge`),
    - reaches a cell of another river (`RiverEnd.Joined`), or
    - runs into a pit with no way down (see *Lakes*).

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

When a river reaches a cell with no lower neighbour, the pit is flooded (a priority flood, capped at 60,000 cells) until
the water finds a way out, which gives the pit's depth.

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
| **River Mouth Height** | 0.15 | 0 - 1 | Height (fraction of the terrain's height) where rivers stop, and where the source range starts. Set it near your Sea Level so rivers end at the coast. The Sea Level is not used. |
| **Width** | 12 m | 1 and up | Width of the channel. |
| **Depth** | 4 m | 0 and up | How deep the channel is cut below the ground. |
| **Meander** | 0.3 | 0 - 1 | How much the river winds from side to side (the sideways amplitude is `Meander x 3 x Width`). 0 follows the steepest path exactly. |
| **Min Length** | 150 m | 0 and up | Rivers shorter than this are dropped. |
| **Min Lake Depth** | 3 m | 0 and up | A basin shallower than this is crossed; a deeper one ends the river in a lake. |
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

## Texture rules along rivers

A texture rule can paint only near the rivers. In the rule, tick **Near Rivers** and set **River Distance** (meters from a
river's centre line, default 30) and **River Blend** (meters over which the paint fades out beyond it, default 15). The
paint then goes only within that distance of the rivers of the last **Generate Terrain** (all enabled Rivers layers of
the engine's Terrain Profile), combined with the rule's other ranges. With no rivers, a rule with Near Rivers paints
nothing. The distance to the nearest river is computed once per painting, in plain C#, and shared by both execution modes.

## Execution

- Rivers and lakes are planned the same way in both execution modes; only the carving runs as a Burst job.
- Rivers pick their sources and paths by comparing heights, so the tiny differences between Burst and managed terrain can
  move a river. On the same ground, both modes carve the same rivers.
- On a 513 x 513 Island, the layer takes about 7 ms with Burst and 10 ms managed on the development machine.

## How many to expect

Some terrains give fewer rivers than **Count**, or none, when the high ground is small or sits near the edge. In ten test
seeds, the Island template averaged 2.9 of 3 rivers, the Archipelago 2.4 of 4 and the Mountains 1.6 of 4. Try another
seed, a lower **Source Min Height** or a shorter **Min Length**. Island rivers tend to be short because the ground drops
steeply to the coast.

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
