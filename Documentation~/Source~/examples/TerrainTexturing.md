## Paint

```csharp
if (TerrainTexturing.CanPaint(engine, out var problem))
    TerrainTexturing.Paint(engine);
else
    Debug.LogWarning(problem);
```

## ResetTextures

```csharp
TerrainTexturing.ResetTextures(engine);
```

## ComputeWeights

```csharp
var weights = TerrainTexturing.ComputeWeights(
    textures, heights, new Vector3(1000f, 200f, 1000f), 0.15f, 512, new SeededRandom(7));
```
