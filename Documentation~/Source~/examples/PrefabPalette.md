## Create

```csharp
var palette = PrefabPalette.Create(pinePrefab, birchPrefab);
engine.Palette = palette;
```

## Add

```csharp
var chest = palette.Add(chestPrefab, 0.5f);
chest.LimitCount = true;
chest.MaxCount = 1;
```

## PickWeighted

```csharp
var random = new SeededRandom(7);
var entry = palette.PickWeighted(random);

// Only among the entries you accept; null when there is none.
var upright = palette.PickWeighted(random, e => e.Alignment == EntryAlignment.KeepUpright);
```
