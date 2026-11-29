## LastRivers

```csharp
TerrainGeneration.Generate(engine);
foreach (var river in rivers.LastRivers)
    Debug.Log($"{river.End}, {river.Length} m, starts at {river.WorldPoint(engine.Terrain, 0)}");
```

## LastLakes

```csharp
foreach (var lake in rivers.LastLakes)
    Debug.Log($"Lake at {lake.WorldCenter(engine.Terrain)}, radius {lake.Radius} m");
```
