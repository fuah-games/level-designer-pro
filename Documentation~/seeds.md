# Seeds

The engine has one **seed**, shared by placement, terrain generation and texture painting. It is in the **Settings**
section.

| Control | Effect |
|---|---|
| **Seed** | The number every generation starts from |
| **Fixed** on | Each generation starts from the seed: same seed and inputs, same result |
| **Fixed** off | Each generation picks a new seed and writes it here, so you can fix one you liked |
| **New Seed** | Pick another random seed and turn **Fixed** on |
| **Copy** | Copy the seed to the clipboard |

A **generation** is one click or one call: placing prefabs, generating the terrain or painting it. **Reset Terrain**,
**Reset Textures** and **Clear Placed Objects** don't use or change the seed.

## What "same result" means

The result depends on the seed and on everything else you feed in: settings, palette, profiles, terrain size and the
surfaces under the cursor. With the **Burst** and **Managed** execution modes, [erosion](erosion.md#execution-and-results)
and, as a consequence, [rivers](rivers.md#execution) can differ between modes. Keep the same mode to rebuild a level.

## Generation scopes

From code, a **generation scope** turns several calls into one generation. This is how you build a whole level from a
single seed:

```csharp
engine.Randomness.SetFixedSeed(levelSeed); // or UseFixedSeed = false for a new level each time

using (var generation = engine.BeginGeneration())
{
    ObjectPlacement.ClearPlaced(engine);
    TerrainGeneration.Generate(engine);
    ObjectPlacement.PlaceInArea(engine, treePrefab, center, Vector3.up);
    ObjectPlacement.PlaceInArea(engine, rockPrefab, center, Vector3.up);

    // Use the scope's random for your own choices, so they replay too.
    var offset = generation.Random.InsideUnitCircle() * 50f;
    var chestPosition = center + new Vector3(offset.x, 0f, offset.y);
    if (ObjectPlacement.TryGetSurfacePoint(engine, new Ray(chestPosition + Vector3.up * 500f, Vector3.down), out var hit))
        ObjectPlacement.Place(engine, chestPrefab, hit.point, hit.normal);

    Debug.Log($"Level seed: {generation.Seed}"); // replay it with SetFixedSeed
}
```

Inside a scope:

- the seed is chosen once, when the scope begins;
- calls continue one random sequence, so two calls at the same spot don't repeat the same points;
- [count limits](palettes.md#count-limits-area-mode) add up over the whole scope;
- in edit mode, everything is a single Undo step;
- calling `BeginGeneration` again joins the open scope.

The same seed with the same calls in the same order rebuilds the same level.

## SeededRandom

`SeededRandom` is the deterministic generator the package uses instead of `UnityEngine.Random`. You can create your own,
`new SeededRandom(seed)`, and use `NextFloat()`, `Range(min, max)`, `NextUInt()` and `InsideUnitCircle()`.
