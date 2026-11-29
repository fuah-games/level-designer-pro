## SampleDisc

```csharp
var random = new SeededRandom(1);
foreach (var point in PoissonDisc.SampleDisc(20f, 3f, random))
    Debug.DrawRay(center + new Vector3(point.x, 0f, point.y), Vector3.up, Color.green, 2f);
```

## Shuffle

```csharp
var random = new SeededRandom(1);
var points = PoissonDisc.SampleDisc(20f, 3f, random);
PoissonDisc.Shuffle(points, random);
```
