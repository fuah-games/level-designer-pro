# Prefab placement

The **Prefab Generation** section places prefabs on any surface that has a collider, such as a terrain or a mesh. Placed
instances become children of the engine, keep their prefab link in the Editor and support Undo.

![Prefab Generation: How to Place and Default Rules](images/placement-inspector.png)

## Place in the Scene view

1. Assign a **Palette** (see [Prefab palettes](palettes.md)) or click **New**.
2. Click **Place in Scene**, or choose **Place Prefab** in the Scene view's Tools overlay.
3. Left-click on a surface.

A disc follows the cursor. In Area mode it shows the area's radius. It turns red where a click would place nothing: over a
blocked area, when the palette has nothing to place, or, in Single mode, on a spot the filters reject.

## How to Place

| Option | Default | Effect |
|---|---|---|
| **Mode** | Single | **Single** places one instance per click. **Area** scatters several around it. |
| **Pick** (Single) | Selected Entry | Place the entry selected in the palette, or a **Weighted Random** one. |
| **Radius** (Area) | 5 | Radius of the area, in world units. |
| **Density** (Area) | 10 | Instances per click. |
| **Distribution** (Area) | Random | **Random** points can clump or overlap. **Even Spacing** (Poisson disc sampling) keeps instances apart. **Spaced Random** keeps them apart too, and keeps trying until Density are placed. |
| **Min Distance** (Even Spacing, Spaced Random) | 1 | Smallest distance between two instances of the same click. |

With Even Spacing, **Density** is a maximum: a small area with a large Min Distance places fewer instances. Points that
miss every collider are replaced by others. Spacing applies within one click, not against objects placed earlier.

Even Spacing picks its points from one even fill of the disc, so when the filters accept only a small part of it (a shore
band, a cliff top) few of those points qualify. **Spaced Random** draws random points instead, up to 100 per instance
asked for, and keeps those far enough from the ones already placed, so it fills such bands.

## Default Rules

These apply to every prefab unless its palette entry overrides them.

### Orientation

| Option | Default | Effect |
|---|---|---|
| **Align to Surface Normal** | Off | Tilt instances to follow the surface. |
| **Max Tilt** | 90 | The most an instance follows the ground, in degrees from world up. 90 follows any slope. |
| **On Steeper Ground** | Lean to the limit | What happens on surfaces steeper than Max Tilt (see below). |
| **Fade Until** | 45 | With **Fade to upright**, the surface angle where instances stand fully upright. |
| **Min/Max Rotation** | 0 / 0 | Random angle around the up axis, in degrees. |
| **Min/Max Scale** | 1 / 1 | Random uniform scale factor, applied to the prefab's scale. |
| **Sink** | 0 | How far instances are pushed straight down into the ground, in world units, times their random scale. |

Equal Min and Max give a fixed value.

Use **Sink** for props with a flat base, such as rocks: on a slope or a bump they touch the ground on one side and float on
the other. It doesn't change where they may go (filters and spacing use the point on the ground), and it works on terrain
trees too.

| On Steeper Ground | Result |
|---|---|
| **Lean to the limit** | Lean Max Tilt and no more |
| **Stand upright** | Stand straight |
| **Fade to upright** | The lean eases from Max Tilt to upright at Fade Until |
| **Don't place** | Nothing is placed there; another palette entry can take the spot |

### Surface Filters

| Option | Default | Effect |
|---|---|---|
| **Ignore Placed Objects** | On | New instances land on the ground instead of on objects already placed. Turn it off to stack them. |
| **Surface Layers** | Everything | Which layers count as ground. |
| **Min/Max Slope** | 0 / 90 | Allowed slope, in degrees from flat. |
| **Min/Max Height** | -1000 / 1000 | Allowed world height (Y). |

In Area mode, rejected points are skipped (with Even Spacing or Spaced Random, replaced by others). In Single mode, a click on a rejected
spot places nothing.

**Water planes and invisible walls:** a placement raycast stops at the first collider it meets. Put such objects on their
own layer and uncheck it in **Surface Layers**. Triggers and the Ignore Raycast layer are always skipped, so you can also
make their collider a trigger or remove it.

### Noise (Area mode)

Noise places instances in patches and leaves natural clearings.

| Option | Default | Effect |
|---|---|---|
| **Noise** | Off | Turn the noise pattern on. |
| **Noise Scale** | 10 | Size of the patches, in world units. |
| **Coverage** | 0.5 | Share of the ground the patches cover, from 0 to 1. |

Points in clearings are dropped, not replaced, so Density is what a fully covered area gets. The pattern follows the seed:
with **Fixed** on, overlapping clicks agree on where the patches are; with it off, each click gets a new pattern.

## Blocked areas

Nothing is placed inside a [blocked area](areas.md) that has **Block Prefabs** on.

## Clearing

**Clear Placed Objects**, in the engine component's context menu (⋮), deletes every child of the engine and the
[terrain trees](palettes.md#terrain-trees) it placed, as one Undo step.

## From code

See [Scripting](scripting.md#prefab-placement).
