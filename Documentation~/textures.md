# Texture painting

The **Texture Painting** section paints a terrain's materials from a **Texture Profile**, a reusable asset, so one terrain
shape can have several looks.

![Texture Painting: rule list and selected rule](images/textures-inspector.png)

## Paint a terrain

1. Assign a **Profile**, or click **New**. Profiles are also under **Create > FUAH Level Designer Pro > Texture Profile**.
2. Give it a **Base Layer**: the Unity Terrain Layer painted wherever no rule paints.
3. Add **rules** with **+**.
4. Click **Paint Textures**.

Painting reads the terrain's current heights, replaces the terrain's layers with the profile's, and is one Undo step. It
doesn't change heights or placed objects. The engine's seed only matters for rules with noise.

- **Paint After Generating Terrain** also paints each time you click **Generate Terrain**, in the same Undo step.
- **Reset Textures** covers the terrain with the Base Layer only.

In play mode, painting writes to a copy of the terrain data.

## Rules

Each rule paints one **Layer** where the ground fits its conditions. Rules run from top to bottom, each painting over the
ones above. Reorder them with the arrows, turn them off with the checkbox, copy one with **Duplicate**, and type a
**Name** to tell them apart.

| Option | Default | Effect |
|---|---|---|
| **Strength** | 1 | How much the rule covers what is under it. |
| **Measured From** | Terrain | Heights are measured from the **Terrain** (its bottom) or from the **Sea Level** (negative under water). |
| **Min/Max Height** | -1000 / 1000 | Height range, in meters. |
| Height **Blend** | 2 m | Fade distance outside the height range. 0 gives a hard edge. |
| **Min/Max Slope** | 0 / 90 | Slope range, in degrees from flat. |
| Slope **Blend** | 5 | Fade distance outside the slope range. |
| **Min/Max Curvature** | -1000 / 1000 | Curvature range, in meters (see [Curvature](#curvature)). |
| **Curvature Radius** | 4 m | How far around each point the ground is compared. |
| Curvature **Blend** | 0.5 m | Fade distance outside the curvature range. |
| **Near Rivers** | Off | Paint only close to [rivers](rivers.md). |
| **River Distance** | 30 m | Distance from a river's center line that is painted. |
| **River Blend** | 15 m | Fade distance beyond it. |
| **Noise Amount** | 0 | Breaks the rule into patches. |
| **Noise Scale** | 20 m | Size of the patches. |

The defaults cover every height and slope, so a rule is only restricted by what you narrow.

### Curvature

Curvature tells hollows from ridges. For each point it is how far the ground there lies above the average of the ground
in a ring around it, in meters: positive on ridges, peaks and rims, negative in hollows, crater floors and gullies, and 0 on
flat ground or an even slope. A rule with **Max Curvature** below 0 paints hollows; one with **Min Curvature** above 0 paints
ridges. **Curvature Radius** sets the size of what counts: a small radius picks out small dents, a large one only broad
basins. The default range covers everything, so a rule only looks at curvature when you narrow it.

**Near Rivers** uses the rivers of the last **Generate Terrain**. Without them, the rule paints nothing.

## Examples

| Rule | Settings |
|---|---|
| Beach sand | Measured From Sea Level, Min -5, Max 2 |
| Rock on cliffs | Min Slope 35 |
| Snow on peaks | Min Height near the top of the terrain, Blend 10 |
| River mud | Near Rivers, River Distance 12 |
| Lava or ash in craters | Max Curvature -0.5, Curvature Radius 6 |
| Moss in gullies | Max Curvature -0.3, Min Slope 5 |
| Snow on ridges | Min Curvature 0.5 |

Changing the sea level never moves the terrain, so you can change it and repaint to move the beaches.

## From code

See [Scripting](scripting.md#textures).
