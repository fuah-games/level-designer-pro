## DefaultMaxDistance

```csharp
// A shorter ray than the default, for ground that is known to be close.
ObjectPlacement.TryGetSurfacePoint(ray, out var hit, ObjectPlacement.DefaultMaxDistance / 10f);
```

## Spawner

```csharp
public sealed class CountingSpawner : IObjectSpawner
{
    public int Count;

    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        Count++;
        return UnityEngine.Object.Instantiate(prefab, position, rotation, parent);
    }
}

// Every placement call now goes through it:
// ObjectPlacement.Spawner = new CountingSpawner();
```

## TryGetSurfacePoint

```csharp
var ray = new Ray(new Vector3(500f, 1000f, 500f), Vector3.down);

if (ObjectPlacement.TryGetSurfacePoint(engine, ray, out var hit))
    ObjectPlacement.Generate(engine, hit.point, hit.normal);
```

## CanGenerate

```csharp
if (!ObjectPlacement.CanGenerate(engine, out var problem))
    Debug.LogWarning(problem);
```

## Generate

```csharp
engine.PrefabGeneration.Mode = PlacementMode.Area;
engine.PrefabGeneration.Density = 20;

var placed = ObjectPlacement.Generate(engine, hit.point, hit.normal);
Debug.Log($"Placed {placed.Count} objects");
```

## IsAllowedAt

```csharp
var canBuildHere = ObjectPlacement.IsAllowedAt(engine, hit.point, hit.normal);
marker.SetActive(canBuildHere);
```

## Place

```csharp
// From the palette: null when the point is rejected.
var instance = ObjectPlacement.Place(engine, hit.point, hit.normal);
if (instance == null)
    Debug.Log("Nothing can go here");

// A single prefab, no palette needed.
ObjectPlacement.Place(engine, chestPrefab, hit.point, hit.normal);
```

## PlaceInArea

```csharp
var settings = engine.PrefabGeneration;
settings.AreaRadius = 25f;
settings.Density = 60;
settings.Distribution = AreaDistribution.EvenSpacing;
settings.MinDistance = 3f;

ObjectPlacement.PlaceInArea(engine, hit.point, hit.normal);             // from the palette
ObjectPlacement.PlaceInArea(engine, rockPrefab, hit.point, hit.normal); // only rocks
```

## ClearPlaced

```csharp
var removed = ObjectPlacement.ClearPlaced(engine);
Debug.Log($"Removed {removed} objects");
```

## Spawn

```csharp
// Exact position and rotation; the engine only parents the instance.
ObjectPlacement.Spawn(engine, gatePrefab, new Vector3(10f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
```
