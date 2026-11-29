## Generate

```csharp
if (TerrainGeneration.CanGenerate(engine, out var problem))
    TerrainGeneration.Generate(engine);
else
    Debug.LogWarning(problem);
```

## ResetTerrain

```csharp
TerrainGeneration.ResetTerrain(engine);
```

## GenerateHeights

```csharp
var heights = TerrainGeneration.GenerateHeights(
    profile, 513, new Vector3(1000f, 200f, 1000f), new SeededRandom(7), ExecutionMode.Burst);
```

## SeaLevelWorldY

```csharp
// Keep prefabs out of the water.
engine.PrefabGeneration.MinHeight = TerrainGeneration.SeaLevelWorldY(engine) + 1f;
```
