## Count

```csharp
using (engine.BeginGeneration())
{
    ObjectPlacement.ClearPlaced(engine); // also removes the trees of the previous generation
    TerrainGeneration.Generate(engine);
    ObjectPlacement.PlaceInArea(engine, center, Vector3.up); // entries with PlaceAsTerrainTree become trees
}

Debug.Log($"{TerrainTrees.Count(engine)} trees");
```

## Clear

```csharp
var removed = TerrainTrees.Clear(engine);
```
