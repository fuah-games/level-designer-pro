## PaletteEntry

```csharp
var palm = palette.Add(palmPrefab, 2f);
palm.OverrideSlope = true;
palm.MaxSlope = 25f;
palm.OverrideNoise = true; // palms grow in groves
palm.NoiseScale = 30f;
palm.Coverage = 0.4f;
```

## SetFixedScale

```csharp
palette.Entries[0].SetFixedScale(1.5f);
```

## AcceptsSurface

```csharp
var fits = palette.Entries[0].AcceptsSurface(engine.PrefabGeneration, hit.point, hit.normal);
```
