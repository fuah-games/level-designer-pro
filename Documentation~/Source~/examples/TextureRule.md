## TextureRule

```csharp
var sand = textures.Add(sandLayer);
sand.HeightReference = HeightReference.SeaLevel;
sand.MinHeight = -5f;
sand.MaxHeight = 2f;

// Lava in the hollows: ground at least half a meter below its surroundings within 6 m.
var lava = textures.Add(lavaLayer);
lava.MaxCurvature = -0.5f;
lava.CurvatureRadius = 6f;
```
