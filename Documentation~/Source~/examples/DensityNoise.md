## KeepChance

```csharp
var chance = DensityNoise.KeepChance(transform.position, 25f, 0.5f, engine.Randomness.Seed);
if (chance > 0.5f)
    Debug.Log("Inside a patch");
```
