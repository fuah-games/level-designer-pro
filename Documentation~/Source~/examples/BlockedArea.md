## BlockedArea

```csharp
var camp = new BlockedArea("Camp", Area.Circle(new Vector2(200f, 0f), 30f))
{
    FlattensTerrain = false,
    BlocksRivers = false,
};
engine.BlockedAreas.Add(camp);
```
