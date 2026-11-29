## HeightLayer

```csharp
[Serializable]
public sealed class RaiseLayer : HeightLayer
{
    public override string DisplayName => "Raise";

    public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
    {
        for (var y = 0; y < context.Resolution; y++)
        for (var x = 0; x < context.Resolution; x++)
            heights[y, x] = Mathf.Clamp01(heights[y, x] + 0.1f * Strength);
    }
}
```
