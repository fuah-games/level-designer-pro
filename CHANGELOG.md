# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this package follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.5.1] - 2026-12-28

### Fixed

- A custom `ObjectPlacement.Spawner` set in Play mode no longer stays in use after leaving it, where placing prefabs lost
  Undo and the prefab links.
- Warnings about static fields (UAL0010 and UAL0013) in Unity 6000.7.

## [1.5.0] - 2026-12-21

### Added

- **Sink** in the Orientation rules, and **Override Sink** on palette entries: pushes instances straight down into the
  ground, so props with a flat base (rocks) don't float on slopes and bumps. It grows with each instance's random scale and
  works on terrain trees too. 0 by default, so existing levels don't change.

## [1.4.0] - 2026-12-18

### Added

- **Soft river surfaces**: **Surface Edge Softness**, **Surface Edge Noise** (and its scale), **Surface Edge Foam** and
  **Surface End Fade** on the River layer. The surface fades out towards its banks through the green vertex color, its
  edges wander in and out, the alpha vertex color adds foam along them (a cooled crust on lava), and the last meters fade
  out so a river melts into the sea or lake it flows into. These are Stylized Water's vertex color transparency and
  foam channels; the same settings are on `RiverSurfaceSettings`.

### Changed

- River surface vertex colors are black instead of white when the new edge settings are at 0, as Stylized Water
  recommends for river meshes. Materials that don't use vertex colors look the same.

## [1.3.0] - 2026-12-15

### Added

- **Start At Top** on the River layer: every river is extended uphill from its source to the top of its hill (a peak or
  a crater's rim), so rivers pour from the summit instead of starting somewhere on the slope.
- **River surfaces**: a River layer with a **Surface Material** (and **Surface Width**, **Surface Height** and
  **Surface Follow Ground**, for streams on slopes that the banks would otherwise hide) gets a mesh
  along its rivers under the terrain after every Generate Terrain (water, lava, mud), for a water or river shader. The
  strip lies on the final ground and its UVs run in meters along the river, with the slope in UV0.z (Stylized Water's
  River Mode). Reset Terrain removes it. `RiverSurface.Build` makes the same mesh from code.

## [1.2.0] - 2026-12-15

### Added

- **Curvature** range on texture rules (**Min/Max Curvature**, **Curvature Radius**, **Blend**): paint hollows, crater floors and
  gullies, or ridges and rims, by how far the ground lies below or above its surroundings. The default range is open, so
  existing rules paint as before.
- **Crater** height layer: digs a rimmed bowl into the highest peaks (a volcano's mouth, a caldera), and lists the craters it
  dug in `LastCraters`. A layer limited to an area only digs peaks inside it.
- **Cone** profile for the Island Mask and the Archipelago Mask (**Profile** and **Cone Curve**): each island rises in one
  slope from its coast to its peak, for volcanoes, hills and pyramids. The default, **Dome**, gives the same terrain as before.

## [1.1.0] - 2026-12-04

### Added

- Terrain trees: a palette entry with **Place as Terrain Tree** is drawn by the engine's Terrain instead of becoming a
  GameObject. `TerrainTrees` counts and clears them, and **Clear Placed Objects** removes them.
- **Spaced Random** distribution: random points kept apart by Min Distance, tried until Density is reached, for filters
  that accept little of an area.
- **Terrace** height layer: flat ledges every Step Height above a Base Height, with walls as steep as its Sharpness.
- Per-axis scale: **Override Scale** on a palette entry can pick X, Y and Z separately (**Per Axis**).

### Changed

- The **Custom Layer** sample is now a plateau layer, since terraces are built in.

## [1.0.0] - 2026-11-29

First public release.

### Added

#### Engine and Editor

- Level Designer Engine component, created from the Hierarchy's right-click menu.
- Custom Inspector with five sections: Prefab Generation, Terrain Generation, Texture Painting, Blocked Areas and Settings.
- Editor and runtime parity: every generation feature is also available from code, in edit mode and play mode, with Undo in the Editor.

- Offline documentation with guides and an API reference, opened from the Inspector.
- Samples: a demo scene, building a level from code, scattering from code and a custom terrain layer.

#### Seeds

- Engine-wide seed, fixed or new on each generation: the same seed and inputs give the same result.
- Generation scopes to build a whole level from code with one seed and a single Undo step.

#### Prefab placement

- Scene view tool and code API to place prefabs on any surface with a collider, one at a time or scattered over an area.
- Even spacing (Poisson disc sampling) and noise-driven patches.
- Surface filters by slope, height and layer.
- Alignment to the surface with a tilt limit and a choice of behaviours on steeper ground.
- Random rotation and scale ranges.
- Clear all placed objects.

#### Prefab palettes

- Reusable palette assets with weighted entries.
- Per-prefab overrides for rotation, scale, alignment, tilt, slope, height and noise.
- Minimum and maximum instance counts per prefab.

#### Terrain generation

- Terrain profile assets made of a stack of layers: noise, ridged noise, island mask and archipelago mask.
- Hydraulic and thermal erosion layers.
- River layer that carves rivers ending at the coast, the terrain edge, another river or a lake.
- Island, Archipelago, Mountains and Hills templates, plus copying from your own profiles.
- Optional area of effect per layer, with Scene view handles.
- Sea level shown in the Scene view with a draggable handle; it never changes the terrain heights.
- Reset the terrain to flat.
- Custom layers: write your own terrain layer in your project and add it like the built-in ones.

#### Texture painting

- Rule-based terrain texturing by height (from the terrain base or the sea level), slope, noise and distance to rivers.
- Paint on its own or right after generating the terrain, and reset the textures.

#### Blocked areas

- Circular and rectangular areas, edited in the Scene view, that can flatten the ground and keep islands, rivers and prefabs out.

#### Performance

- Terrain generation and texture painting run on the Job System with Burst, with a managed fallback setting.
- Profiler markers on terrain generation and texture painting.

[Unreleased]: https://github.com/fuah-games/level-designer-pro/compare/v1.5.1...HEAD
[1.5.1]: https://github.com/fuah-games/level-designer-pro/compare/v1.5.0...v1.5.1
[1.5.0]: https://github.com/fuah-games/level-designer-pro/compare/v1.4.0...v1.5.0
[1.4.0]: https://github.com/fuah-games/level-designer-pro/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/fuah-games/level-designer-pro/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/fuah-games/level-designer-pro/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/fuah-games/level-designer-pro/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/fuah-games/level-designer-pro/releases/tag/v1.0.0
