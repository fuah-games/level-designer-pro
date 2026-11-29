## LevelDesignerEngine

```csharp
var engine = LevelDesignerEngine.Create();
engine.Randomness.SetFixedSeed(1234);
engine.Terrain = terrain;
engine.TerrainProfile = TerrainProfile.Create(TerrainTemplate.Island);

TerrainGeneration.Generate(engine);
```

## Create

```csharp
var engine = LevelDesignerEngine.Create("Island Level", transform);
```

## BeginGeneration

```csharp
using (var generation = engine.BeginGeneration())
{
    ObjectPlacement.ClearPlaced(engine);
    TerrainGeneration.Generate(engine);
    ObjectPlacement.PlaceInArea(engine, treePrefab, center, Vector3.up);
    Debug.Log($"Level seed: {generation.Seed}");
}
```

## BlockedAreas

```csharp
var boat = new BlockedArea("Boat", Area.Circle(Vector2.zero, 80f, 40f), 0.05f);
engine.BlockedAreas.Add(boat);
```

## IsBlockedAt

```csharp
if (!engine.IsBlockedAt(transform.position))
    ObjectPlacement.Place(engine, chestPrefab, transform.position, Vector3.up);
```
