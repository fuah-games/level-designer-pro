## PrefabGenerationSettings

```csharp
var settings = engine.PrefabGeneration;
settings.Mode = PlacementMode.Area;
settings.AreaRadius = 20f;
settings.Density = 40;
settings.Distribution = AreaDistribution.EvenSpacing;
settings.MinDistance = 3f;
settings.AlignToSurfaceNormal = true;
settings.MaxTilt = 25f;
settings.TiltFallback = TiltFallback.StandUpright;
settings.MinRotation = -180f;
settings.MaxRotation = 180f;
```
