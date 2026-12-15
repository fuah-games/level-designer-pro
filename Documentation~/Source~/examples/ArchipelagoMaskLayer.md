## LastIslands

```csharp
TerrainGeneration.Generate(engine);
foreach (var island in archipelago.LastIslands)
    Debug.Log($"Island at {island.WorldCenter(engine.Terrain)}, radius {island.WorldRadius(engine.Terrain)} m");
```

## PlanIslands

```csharp
var islands = archipelago.PlanIslands(new SeededRandom(3));
```

## Profile

```csharp
// Volcano-shaped islands: straight slopes would be 1, steepening toward the peak is above 1.
archipelago.Profile = IslandProfile.Cone;
archipelago.ConeCurve = 1.6f;
```
