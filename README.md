# FUAH Games Level Designer PRO

A Unity package that generates game environments: terrain, textures and prefab placement. It is meant for small and
indie games, such as roguelites and survivor-likes, that need many level variations without an open-world toolset.

Everything you can do in the Inspector you can also do from code, in edit mode and in play mode.

![A generated level in the Scene view with the engine selected](Documentation~/images/overview.png)

## Features

- **Prefab placement:** click in the Scene view or call the API. Single or area placement, even spacing, noise patches,
  slope, height and layer filters, tilt limits.
- **Prefab palettes:** reusable weighted lists with per-prefab rules and instance limits.
- **Terrain generation:** a stack of layers (noise, island and archipelago masks, erosion, rivers), templates, and your
  own custom layers.
- **Texture painting:** rules by height, slope, noise and distance to rivers.
- **Blocked areas:** keep parts of the level flat and clear.
- **Seeds:** the same seed and settings rebuild the same level.
- **Performance:** terrain and texture generation run on the Job System with Burst.

## Requirements

- Unity 6 (6000.0 or later). Developed and tested with 6000.6 and the Universal Render Pipeline.
- Burst and Mathematics, installed automatically as dependencies.
- Prefab placement uses physics raycasts, so the surfaces you place on need colliders.

## Installation

1. In Unity, open **Window > Package Manager**.
2. Click **+** and choose **Install package from git URL**.
3. Enter the repository URL: `https://github.com/fuah-games/level-designer-pro.git`

## Samples

Import them from the **Samples** tab of the package in the Package Manager: a **Demo Scene**, **Build a Level**,
**Scatter from Code** and **Custom Layer**. The scene samples use the Universal Render Pipeline.

## Quick start

1. Right-click in the Hierarchy and choose **FUAH Level Designer Pro > Level Designer Engine**.
2. In the **Terrain Generation** section, click **New** next to **Terrain** and next to **Profile**, then
   **Generate Terrain**.
3. In the **Prefab Generation** section, click **New** next to **Palette**, add your prefabs, click **Place in Scene**
   and left-click on the terrain.

The [getting started guide](Documentation~/getting-started.md) explains each step.

## Documentation

The pages below are also available as offline HTML in `Documentation~/html/index.html`, which the **Docs** button in the
engine Inspector opens. After editing a page, rebuild it with `uv run Documentation~/Source~/build_docs.py`.

| Page | Content |
|---|---|
| [Getting started](Documentation~/getting-started.md) | The Inspector and a first level |
| [Prefab placement](Documentation~/placement.md) | Modes, rules and filters |
| [Prefab palettes](Documentation~/palettes.md) | Weights, overrides and limits |
| [Terrain generation](Documentation~/terrain.md) | Profiles, layers, templates and sea level |
| [Erosion](Documentation~/erosion.md) | Hydraulic and thermal erosion |
| [Rivers](Documentation~/rivers.md) | Rivers and lakes |
| [Custom layers](Documentation~/custom-layers.md) | Write your own terrain layer |
| [Texture painting](Documentation~/textures.md) | Texture profiles and rules |
| [Areas](Documentation~/areas.md) | Blocked areas and layer areas of effect |
| [Seeds](Documentation~/seeds.md) | Repeatable generation |
| [Scripting](Documentation~/scripting.md) | A guide to the code API |
| [API reference](Documentation~/html/api.html) (HTML) | Every public type and member |

## License

[MIT](LICENSE.md). Copyright (c) 2026 FUAH Games.

Parts of the code are adapted from other projects: see the [third-party notices](Third%20Party%20Notices.md).
