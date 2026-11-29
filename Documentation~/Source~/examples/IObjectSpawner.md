## IObjectSpawner

```csharp
public sealed class InactiveSpawner : IObjectSpawner
{
    public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        var instance = UnityEngine.Object.Instantiate(prefab, position, rotation, parent);
        instance.SetActive(false);
        return instance;
    }
}
```
