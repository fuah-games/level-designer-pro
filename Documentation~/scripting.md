# Scripting

This is the guide; every type and member is listed in the [API reference](html/api.html).

Every feature of the Inspector is available from code, in edit mode and play mode. In edit mode, the same calls keep
prefab links and record Undo steps, as the Inspector does.

If your scripts use an assembly definition, make it reference `FuahGames.LevelDesignerPro`.

| Namespace | Main types |
|---|---|
| `FuahGames.LevelDesignerPro` | `LevelDesignerEngine`, `RandomSettings`, `GenerationScope`, `SeededRandom` |
| `FuahGames.LevelDesignerPro.Placement` | `ObjectPlacement`, `PrefabPalette`, `PaletteEntry`, `PrefabGenerationSettings`, `PoissonDisc`, `DensityNoise` |
| `FuahGames.LevelDesignerPro.Terrains` | `TerrainGeneration`, `TerrainProfile`, `HeightLayer`, `TerrainTexturing`, `TextureProfile` |
| `FuahGames.LevelDesignerPro.Areas` | `Area`, `BlockedArea`, `AreaOfEffect` |

## The engine

```csharp
var engine = LevelDesignerEngine.Create();
```

| Property | Content |
|---|---|
| `Randomness` | The [seed](seeds.md) |
| `PrefabGeneration` | Placement settings |
| `Palette`, `SelectedEntryIndex` | What to place |
| `Terrain`, `TerrainProfile` | Terrain generation |
| `TextureProfile`, `PaintAfterGenerating` | Texture painting |
| `BlockedAreas` | [Blocked areas](areas.md) |
| `Execution` | `ExecutionMode.Burst` or `Managed` |

Changes you make to settings and assets from code are not recorded for Undo.

## Prefab placement

```csharp
// In the Editor, save a palette with AssetDatabase.CreateAsset to reuse it.
var palette = PrefabPalette.Create(pinePrefab, birchPrefab);
palette.Entries[0].Weight = 3f;
palette.Entries[1].Alignment = EntryAlignment.KeepUpright;
engine.Palette = palette;

var settings = engine.PrefabGeneration;
settings.Mode = PlacementMode.Area;
settings.AreaRadius = 10f;
settings.Density = 25;
settings.Distribution = AreaDistribution.EvenSpacing;
settings.MinDistance = 2f;
settings.AlignToSurfaceNormal = true;
settings.MinRotation = -180f;
settings.MaxRotation = 180f;

if (ObjectPlacement.TryGetSurfacePoint(engine, new Ray(origin, Vector3.down), out var hit))
    ObjectPlacement.Generate(engine, hit.point, hit.normal); // follows the mode, like a click
```

| Method of `ObjectPlacement` | Effect |
|---|---|
| `Generate(engine, position, normal)` | Place according to the engine's mode |
| `Place(engine, position, normal)` | One instance from the palette |
| `Place(engine, entry, position, normal)` | One instance of a palette entry |
| `Place(engine, prefab, position, normal)` | One instance of a prefab, no palette needed |
| `PlaceInArea(engine, center, normal)` | An area from the palette |
| `PlaceInArea(engine, prefab, center, normal)` | An area of one prefab |
| `Spawn(engine, prefab, position, rotation)` | Create an instance exactly as given, ignoring the settings |
| `CanGenerate(engine, out problem)` | Whether the palette has something to place |
| `IsAllowedAt(engine, position, normal)` | Whether a single placement would place something there |
| `TryGetSurfacePoint(engine, ray, out hit)` | Raycast to the ground, honoring Surface Layers and Ignore Placed Objects |
| `ClearPlaced(engine)` | Destroy everything placed under the engine, and its terrain trees, and return the count |

Entries with `PlaceAsTerrainTree` become [terrain trees](palettes.md#terrain-trees): placement returns no GameObject for
them. `TerrainTrees.Count(engine)` and `TerrainTrees.Clear(engine)` count and remove them.

```csharp
palette.Entries[0].PlaceAsTerrainTree = true;
ObjectPlacement.PlaceInArea(engine, center, Vector3.up);
Debug.Log($"{TerrainTrees.Count(engine)} trees");
```

`Place` returns null when the filters or a blocked area reject the point. The placement methods throw
`InvalidOperationException` when there is nothing to place.

### Custom spawning

`ObjectPlacement.Spawner` creates the instances. Replace it with your own `IObjectSpawner`, for example to use an object
pool. `ClearPlaced` destroys the objects, so return pooled objects yourself instead of calling it.

```csharp
public sealed class MySpawner : IObjectSpawner
{
    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        return UnityEngine.Object.Instantiate(prefab, position, rotation, parent);
    }
}

// ObjectPlacement.Spawner = new MySpawner();
```

The Editor assembly sets its own spawner when scripts load, to keep prefab links and Undo.

### Sampling helpers

- `PoissonDisc.SampleDisc(radius, minDistance, random)` returns evenly spaced points in a disc.
- `DensityNoise.KeepChance(position, scale, coverage, seed)` is the noise behind **Noise**.

## Terrain

```csharp
engine.Terrain = terrain;
engine.TerrainProfile = TerrainProfile.Create(TerrainTemplate.Island);

if (TerrainGeneration.CanGenerate(engine, out var problem))
    TerrainGeneration.Generate(engine);
else
    Debug.LogWarning(problem);
```

Build or change a profile:

```csharp
var profile = TerrainProfile.Create(TerrainTemplate.Hills);
profile.Add<ThermalErosionLayer>().TalusAngle = 30f;
profile.Layers.Add(new RidgedNoiseLayer { Combine = NoiseCombine.Max, Height = 0.7f });
profile.ApplyTemplate(TerrainTemplate.Mountains, TemplateMode.Append);
profile.SeaLevel = 0.2f;
```

| Member | Effect |
|---|---|
| `TerrainGeneration.ResetTerrain(engine)` | Flatten the terrain |
| `TerrainGeneration.SeaLevelWorldY(engine)` | World height of the sea, for height filters |
| `TerrainGeneration.GenerateHeights(profile, resolution, size, random)` | Compute heights without a terrain |
| `ArchipelagoMaskLayer.LastIslands` | Where the islands of the last generation are |
| `CraterLayer.LastCraters` | Where the craters of the last generation are: center, radius, floor and crest height |
| `RiverLayer.LastRivers`, `LastLakes` | The rivers and lakes of the last generation |
| `RiverSurface.Build(rivers, terrain, settings)` | A surface mesh along rivers (water, lava), for a water or river shader |
| `RiverSurfaceObject.Under(terrain)` | The river surfaces Generate Terrain left under a terrain |

Keep trees out of the water:

```csharp
engine.PrefabGeneration.MinHeight = TerrainGeneration.SeaLevelWorldY(engine) + 1f;
```

## Textures

```csharp
var textures = ScriptableObject.CreateInstance<TextureProfile>();
textures.BaseLayer = grassLayer;
textures.Add(rockLayer).MinSlope = 35f;
engine.TextureProfile = textures;

if (TerrainTexturing.CanPaint(engine, out var problem))
    TerrainTexturing.Paint(engine);
```

`TerrainTexturing.ResetTextures(engine)` leaves only the base layer. `TerrainTexturing.ComputeWeights` computes the
splatmap, indexed `[row, column, layer]`, without a terrain.

## Whole levels

Use a [generation scope](seeds.md#generation-scopes) to build terrain, textures and prefabs from one seed.

## Play mode and builds

- Generation and painting write to a copy of the terrain data, also assigned to the `TerrainCollider`, so your assets stay
  as they are.
- Large generations run to completion inside the call, so call them during a loading screen.
- `ClearPlaced` destroys objects at the end of the frame in play mode, so a raycast in the same frame can still hit them.
  With **Ignore Placed Objects** on, placement skips them.
