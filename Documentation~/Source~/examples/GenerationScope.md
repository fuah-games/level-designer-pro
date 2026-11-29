## GenerationScope

```csharp
using (var generation = engine.BeginGeneration())
{
    // Placement calls continue one random sequence, and so can your own choices.
    var count = (int)generation.Random.Range(3f, 8f);
    for (var i = 0; i < count; i++)
        ObjectPlacement.PlaceInArea(engine, rockPrefab, center, Vector3.up);
}
```
