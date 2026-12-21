# Prefab palettes

A **palette** is a reusable asset that lists the prefabs to place. Create one with **New** in the Prefab Generation
section, or with **Create > FUAH Level Designer Pro > Prefab Palette**. The same editor appears in the engine Inspector
and in the palette asset's own Inspector. Engines that share a palette keep their own selected entry.

![The palette grid and the selected entry with an override on](images/palette.png)

## Entries

Click **+** to add an entry and **-** to remove the selected one. Click a thumbnail to select it.

| Option | Default | Effect |
|---|---|---|
| **Prefab** | None | What the entry places. |
| **Enabled** | On | Disabled entries are never placed. |
| **Weight** | 1 | Relative chance in random picks. Weights 3, 2 and 1 give about 50%, 33% and 17%. 0 excludes the entry from random picks, but you can still place it when selected. |
| **Place as Terrain Tree** | Off | The entry becomes [terrain trees](#terrain-trees) instead of GameObjects. |
| **Limit Count** | Off | Shows **Min Count** and **Max Count**. |

### Count limits (Area mode)

Weight sets proportions on average; counts are hard limits, for pieces such as "at most one chest" or "at least two
shrines".

- The minimum is placed first, where the entry's filters allow it, and counts toward Density. It is best-effort: there
  may not be enough suitable ground.
- Once the maximum is reached, the entry isn't picked again.
- Limits apply to each click or call, or to a whole [generation scope](seeds.md#generation-scopes) from code.
- Single mode ignores them.

## Terrain trees

With **Place as Terrain Tree** on, the entry's instances are drawn by the engine's **Terrain** instead of being
GameObjects, which is much cheaper for forests. The prefab must work as a terrain tree: a mesh on its root, or an LOD
Group.

- Trees only go on the engine's Terrain; a point on a rock or another mesh is skipped.
- Weights, filters, blocked areas, spacing, noise and count limits work as for objects, and trees count toward Density.
- Trees always stand upright, so alignment and tilt don't apply. Rotation turns them, and the scale range is their width and
  height scale (not multiplied by the prefab's). With **Per Axis**, X is the width and Y the height.
- Placing them returns no GameObjects. **Clear Placed Objects** removes every tree of the prefabs this engine has placed
  as trees; trees of other prefabs stay.
- Like **Generate Terrain**, they are one Undo step in edit mode, and in play mode they go into a copy of the terrain data.
- Reshaping the terrain doesn't move them: clear and place again.

## Overrides

Overrides are the exceptions to the engine's [default rules](placement.md#default-rules) for one entry. A group's header
counts the active ones, and an override that is off shows the value it inherits.

| Override | Entry default | Effect |
|---|---|---|
| **Alignment** | Use Engine | Or **Align To Surface Normal**, or **Keep Upright**. |
| **Override Tilt Limit** | Off (30) | Its own **Max Tilt**, **On Steeper Ground** and **Fade Until**, for entries that follow the ground. |
| **Override Rotation** | Off (-180 to 180) | Its own rotation range. |
| **Override Scale** | Off (0.8 to 1.2) | Its own scale range. **Per Axis** picks X, Y and Z separately, between **Min Axis Scale** and **Max Axis Scale**. |
| **Override Sink** | Off (0.2) | Its own **Sink**: how far it is pushed into the ground. |
| **Override Slope** | Off (0 to 30) | Its own allowed slope. |
| **Override Height** | Off (0 to 100) | Its own allowed world height. |
| **Override Noise** | Off (scale 10, coverage 0.5) | Its own patches in Area mode, even when the engine's Noise is off. |

The values in brackets are what an override starts with when you turn it on.

When picking an entry for a point, only the entries that accept that point take part, by weight. This lets one palette
describe a whole biome:

- trees with **Override Slope**, so they stay on gentle ground;
- palms that follow the ground up to 25 degrees (**Override Tilt Limit**, **Stand upright**);
- rocks with **Override Sink**, so no gap shows under them on uneven ground;
- trees with **Override Noise** and grass without it, so trees grow in groves and grass grows everywhere. Entries with the
  same Noise Scale share the same patches.
