## TextureProfile

```csharp
var textures = ScriptableObject.CreateInstance<TextureProfile>();
textures.BaseLayer = grassLayer;
engine.TextureProfile = textures;
```

## Add

```csharp
var rock = textures.Add(rockLayer);
rock.MinSlope = 35f;
```
