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
