# Getting started

## Install

1. In Unity, open **Window > Package Manager**.
2. Click **+** and choose **Install package from git URL**.
3. Enter the repository URL: `https://github.com/fuah-games/level-designer-pro.git`

Burst and Mathematics are installed with it. The package needs Unity 6000.0 or later.

## Samples

In **Window > Package Manager**, select the package and open the **Samples** tab. Click **Import** on the ones you want;
Unity copies them into your project's `Assets/Samples/` folder.

| Sample | Content |
|---|---|
| **Demo Scene** | A finished island with water and textures. In play mode, **New level** builds another one and shows its seed. |
| **Build a Level** | A script that generates, paints and fills an archipelago from a single seed. |
| **Scatter from Code** | The shortest example of the placement API. |
| **Custom Layer** | A plateau layer, as an example of [custom layers](custom-layers.md). |

The scene samples use the Universal Render Pipeline; their materials appear pink in other render pipelines.

## The Level Designer Engine

Everything starts from one component, the **Level Designer Engine**. Create it by right-clicking in the Hierarchy and
choosing **FUAH Level Designer Pro > Level Designer Engine**.

The engine holds the settings of every feature, references the assets they use (palette, terrain, profiles) and is the
parent of the prefabs it places.

![The engine Inspector: title bar and toolbar](images/inspector-toolbar.png)

## The Inspector

The title bar shows the package version, with **Docs** and **Changelog** links. Under it, a toolbar switches between five
sections:

| Section | What it does | Page |
|---|---|---|
| **Prefab Generation** | Places prefabs on surfaces | [Prefab placement](placement.md) |
| **Terrain Generation** | Shapes a Unity Terrain | [Terrain generation](terrain.md) |
| **Texture Painting** | Paints the terrain's materials | [Texture painting](textures.md) |
| **Blocked Areas** | Keeps parts of the level clear | [Areas](areas.md) |
| **Settings** | Seed and performance, shared by the other sections | [Seeds](seeds.md) |

### Settings

- **Seed** card: the seed, **Fixed** (every generation starts from this seed), **New Seed** (pick another random seed and
  fix it) and **Copy** (put it on the clipboard).
- **Performance** card: **Execution** chooses how terrain generation and texture painting run. **Burst (jobs)**, the
  default, is much faster; **Managed** is plain C#. Prefab placement isn't affected.

## A first level

### 1. Terrain

1. Open **Terrain Generation**.
2. Click **New** next to **Terrain** to create a 1000 x 200 x 1000 m terrain and its data asset, or assign one you have.
3. Click **New** next to **Profile**. The new profile starts from the Island template.
4. Click **Generate Terrain**.

### 2. Textures

1. Open **Texture Painting**.
2. Click **New** next to **Profile** and give it a **Base Layer** (a Unity Terrain Layer).
3. Add rules with **+**, for example a rock layer with **Min Slope** 35.
4. Click **Paint Textures**.

### 3. Prefabs

1. Open **Prefab Generation**.
2. Set **Mode** to **Area** under **How to Place**.
3. Click **New** next to **Palette**, click **+** and choose a **Prefab** for the entry.
4. Click **Place in Scene** and left-click on the terrain.

To keep trees out of the water, set **Min Height** under **Surface Filters** to the sea level height shown in the Terrain
Generation section.

### 4. Repeat a result

In **Settings**, tick **Fixed**: the same seed and settings now give the same result. See [Seeds](seeds.md).

## Starting over

| Action | Where | Effect |
|---|---|---|
| **Clear Placed Objects** | The engine component's context menu (the ⋮ button) | Deletes every child of the engine |
| **Reset Terrain** | Terrain Generation, or the context menu | Flattens the terrain to height 0 |
| **Reset Textures** | Texture Painting | Covers the terrain with the Base Layer only |

Each one is a single Undo step.
