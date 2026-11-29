## Create

```csharp
var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
engine.TerrainProfile = profile;
```

## Add

```csharp
var erosion = profile.Add<ThermalErosionLayer>();
erosion.TalusAngle = 30f;
```

## ApplyTemplate

```csharp
profile.ApplyTemplate(TerrainTemplate.Hills);                       // replace the layers
profile.ApplyTemplate(TerrainTemplate.Mountains, TemplateMode.Append); // add after them
```
