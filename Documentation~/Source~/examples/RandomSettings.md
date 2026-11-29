## SetFixedSeed

```csharp
engine.Randomness.SetFixedSeed(1234); // every generation repeats from this seed
```

## SetNewSeed

```csharp
var seed = engine.Randomness.SetNewSeed(); // another variation, which you can repeat
PlayerPrefs.SetInt("LevelSeed", seed);
```
