# Custom layers

A terrain layer receives the heightmap left by the layers above it and changes it. You can write your own in your project,
without modifying the package.

## Example: terraces

Create `TerraceLayer.cs` in your project, outside any `Editor` folder:

```csharp
using System;
using FuahGames.LevelDesignerPro;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

[Serializable]
public sealed class TerraceLayer : HeightLayer
{
    [SerializeField, Min(0.5f)]
    [Tooltip("Height of each step, in meters.")]
    private float stepHeight = 5f;

    public override string DisplayName => "Terraces";
    public override string Summary => "flat steps";
    public override string SettingsSummary => $"{Short(stepHeight)} m";

    public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
    {
        var step = stepHeight / context.Size.y; // meters to a fraction of the terrain's height

        for (var y = 0; y < context.Resolution; y++)
        for (var x = 0; x < context.Resolution; x++)
        {
            var height = heights[y, x];
            var terraced = Mathf.Floor(height / step) * step;
            heights[y, x] = Mathf.Lerp(height, terraced, Strength);
        }
    }
}
```

After Unity compiles it, **Terraces - flat steps** appears under **Custom** in the profile's **+** menu. There is nothing
to register. If your scripts use an assembly definition, make it reference `FuahGames.LevelDesignerPro`.

![The Add Layer menu showing the Custom group](images/custom-layer.png)

The **Custom Layer** [sample](getting-started.md#samples) has a fuller version with a ramp between steps and its own
warning.

## Rules

| Rule | Why |
|---|---|
| Add `[Serializable]` and keep a constructor without parameters | The profile saves the layer, and the menu creates it |
| `heights` is indexed `[row, column]`, from 0 to 1 | It is a fraction of the terrain's height |
| Apply **Strength** yourself | The package doesn't; without it the slider does nothing |
| Take randomness only from `random` | The same seed then gives the same terrain |
| Don't derive heights from `context.SeaLevel` | The sea level is only the water line and never moves the terrain |

## HeightContext

| Member | Content |
|---|---|
| `Resolution` | Samples per side of the heightmap |
| `Size` | Terrain size in meters; Y is the maximum height |
| `SeaLevel` | The water line, from 0 to 1 |
| `WorldX(x)`, `WorldZ(y)` | Position of a sample, in meters from the terrain's corner |
| `Normalized(index)` | Position of a sample across the terrain, from 0 to 1 |
| `OffsetFromCenter(x, y)` | Position in meters from the terrain's center |
| `BlockedAreas`, `IsBlocked(x, y)` | The engine's [blocked areas](areas.md) |

Use meters, through `WorldX` and `WorldZ`, so your layer looks the same at any heightmap resolution. For seeded noise,
create a `GradientNoise` from `random`.

## What you get without extra code

- Saving in the profile, Undo, **Duplicate** and copying from profiles.
- Your serialized fields in the Inspector, below **Strength**.
- A custom name, the on/off checkbox and an [area of effect](areas.md#area-of-effect-of-a-terrain-layer).
- Blocked area flattening, which runs after all the layers.

## Optional members

| Member | Purpose |
|---|---|
| `DisplayName` | Name in the menu and the layer list |
| `Summary` | A few words next to the name in the menu |
| `Description` | Text under **About this layer** |
| `SettingsSummary` | Main settings on the layer's row |
| `GetInfo(resolution)` | A line of information under the fields |
| `Warning`, `GetWarning(stack, index)` | Warn about the settings or the position in the stack |
| `RaisesHeights` | Return `true` if the layer creates ground, so that masks, erosion and rivers below don't warn that there's nothing to work on |

## Limitations

- **No Burst:** custom layers always run as regular C#, even with **Execution** set to Burst, and can be much slower on
  large terrains.
- **Renaming:** profiles store the class name, namespace and assembly. If you change one, add Unity's
  `[UnityEngine.Scripting.APIUpdating.MovedFrom]` attribute, or saved layers are lost.
- **Inspector layout:** you can't define your own field headings.
