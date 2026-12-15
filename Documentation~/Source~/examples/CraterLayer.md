## LastCraters

```csharp
TerrainGeneration.Generate(engine);
foreach (var crater in craters.LastCraters)
    Instantiate(lavaPool, crater.WorldCenter(engine.Terrain), Quaternion.identity);
```

## CraterLayer

```csharp
var craters = profile.Add<CraterLayer>();
craters.MinHeight = 0.7f;
craters.MinRadius = craters.MaxRadius = 8f;
```
