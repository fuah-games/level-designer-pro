using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// How a placement click (or a call to <see cref="ObjectPlacement.Generate"/>) creates instances.
    /// </summary>
    public enum PlacementMode
    {
        /// <summary>One instance at the surface point.</summary>
        Single,

        /// <summary>Several instances scattered in a disc around the surface point.</summary>
        Area,
    }

    /// <summary>
    /// Which palette entry Single mode places.
    /// </summary>
    public enum SingleModePick
    {
        /// <summary>The entry selected on the engine (<see cref="LevelDesignerEngine.SelectedEntry"/>).</summary>
        SelectedEntry,

        /// <summary>A random entry, picked by weight, the same as each instance in Area mode.</summary>
        WeightedRandom,
    }

    /// <summary>
    /// How Area mode spreads its instances over the disc.
    /// </summary>
    public enum AreaDistribution
    {
        /// <summary>Independent random points: fast, but instances can clump or overlap.</summary>
        Random,

        /// <summary>Poisson disc sampling: no two instances closer than <see cref="PrefabGenerationSettings.MinDistance"/>.</summary>
        EvenSpacing,

        /// <summary>
        /// Random points, keeping only those at least <see cref="PrefabGenerationSettings.MinDistance"/> from the instances
        /// already placed, until <see cref="PrefabGenerationSettings.Density"/> are placed or the attempts run out. Unlike
        /// Even Spacing, it keeps looking when the filters accept little of the area, such as a narrow shore band.
        /// </summary>
        SpacedRandom,
    }

    /// <summary>
    /// Options for prefab generation, stored on the <see cref="LevelDesignerEngine"/> and shared by
    /// the Editor placement tool and the <see cref="ObjectPlacement"/> code API.
    /// </summary>
    [Serializable]
    public sealed class PrefabGenerationSettings
    {
        [SerializeField]
        [Tooltip("Single places one instance per click. Area scatters several instances around the click.")]
        private PlacementMode mode = PlacementMode.Single;

        [SerializeField]
        [Tooltip("In Single mode, place the palette entry selected on the engine, or a random entry picked by weight.")]
        private SingleModePick singleModePick = SingleModePick.SelectedEntry;

        [SerializeField]
        [Tooltip("Rotate instances so their up axis follows the surface normal. Otherwise they keep the prefab's world up.")]
        private bool alignToSurfaceNormal;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("With Align to Surface Normal, the most an instance follows the ground, in degrees away from world up. On steeper surfaces, On Steeper Ground decides what happens. 90 follows the normal on any slope.")]
        private float maxTilt = 90f;

        [SerializeField]
        [Tooltip("What happens where the surface is steeper than Max Tilt. Lean to the limit: lean Max Tilt and no more. Stand upright: stand straight. " +
                 "Fade to upright: the lean eases from Max Tilt down to upright at Fade Until. Don't place: nothing is placed there (another palette entry can take the spot).")]
        private TiltFallback tiltFallback = TiltFallback.LeanToLimit;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("With Fade to upright, the surface angle in degrees at which instances stand fully upright. Between Max Tilt and this angle the lean eases out. Set it above Max Tilt.")]
        private float fadeUntil = 45f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How far each instance is pushed straight down into the ground, in world units, multiplied by its random scale. Hides the gap under props with a flat base, such as rocks, on uneven ground.")]
        private float sink;

        [SerializeField]
        [Tooltip("Surface raycasts skip objects already placed under this engine, so new instances land on the ground instead of on earlier ones.")]
        private bool ignorePlacedObjects = true;

        [SerializeField]
        [Tooltip("Only colliders on these layers count as ground when placing. Uncheck the layers of things that should be ignored, such as a water plane, " +
                 "invisible walls or a ceiling, so objects land on the terrain below them instead. Triggers and the Ignore Raycast layer are always ignored.")]
        private LayerMask surfaceLayers = ~0;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("Instances are only placed where the surface's slope, in degrees from flat, is between Min and Max. 0 to 90 allows any slope.")]
        private float minSlope;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("Instances are only placed where the surface's slope, in degrees from flat, is between Min and Max. 0 to 90 allows any slope.")]
        private float maxSlope = 90f;

        [SerializeField]
        [Tooltip("Instances are only placed where the surface's world height (Y) is between Min and Max.")]
        private float minHeight = -1000f;

        [SerializeField]
        [Tooltip("Instances are only placed where the surface's world height (Y) is between Min and Max.")]
        private float maxHeight = 1000f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Radius of the area, in world units, around the clicked point.")]
        private float areaRadius = 5f;

        [SerializeField]
        [Min(1)]
        [Tooltip("Number of instances generated in the area per click. With Even Spacing it's a maximum: fewer are placed when the area can't fit more at the minimum distance.")]
        private int density = 10;

        [SerializeField]
        [Tooltip("Random scatters independent points, which can clump. Even Spacing (Poisson disc sampling) keeps every instance at least Min Distance from the others in the same click. Spaced Random also keeps them apart, and keeps trying until Density are placed, which suits filters that accept little of the area.")]
        private AreaDistribution distribution = AreaDistribution.Random;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("With Even Spacing or Spaced Random, the smallest distance, in world units, between two instances placed in the same click.")]
        private float minDistance = 1f;

        [SerializeField]
        [Tooltip("Vary density with world-space noise: instances only go in patches, leaving clearings between them. The pattern follows the seed, so a fixed seed keeps the same patches across clicks.")]
        private bool useNoise;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("Size of the noise patches, in world units.")]
        private float noiseScale = 10f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much of the ground the patches cover: 0 is all clearing, 1 is everywhere. Points in clearings are dropped, not replaced, so Density is the most a fully covered area gets.")]
        private float coverage = 0.5f;

        [SerializeField]
        [Range(-180f, 180f)]
        [Tooltip("Each instance is rotated around its up axis by a random angle between Min and Max, in degrees. Set both to the same value for a fixed angle.")]
        private float minRotation;

        [SerializeField]
        [Range(-180f, 180f)]
        [Tooltip("Each instance is rotated around its up axis by a random angle between Min and Max, in degrees. Set both to the same value for a fixed angle.")]
        private float maxRotation;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Each instance's scale is multiplied by a random uniform factor between Min and Max. Set both to the same value for a fixed factor.")]
        private float minScale = 1f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Each instance's scale is multiplied by a random uniform factor between Min and Max. Set both to the same value for a fixed factor.")]
        private float maxScale = 1f;

        /// <summary>One instance per placement, or several in an area.</summary>
        public PlacementMode Mode
        {
            get => mode;
            set => mode = value;
        }

        /// <summary>Which entry Single mode places: the selected one, or a weighted random one.</summary>
        public SingleModePick SingleModePick
        {
            get => singleModePick;
            set => singleModePick = value;
        }

        /// <summary>Whether instances follow the surface, unless their entry says otherwise.</summary>
        public bool AlignToSurfaceNormal
        {
            get => alignToSurfaceNormal;
            set => alignToSurfaceNormal = value;
        }

        /// <summary>
        /// With normal alignment, the largest angle, in degrees, between an instance's up axis and world up. 90 follows the normal fully.
        /// </summary>
        public float MaxTilt
        {
            get => maxTilt;
            set => maxTilt = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>What instances that follow the ground do on a surface steeper than <see cref="MaxTilt"/>.</summary>
        public TiltFallback TiltFallback
        {
            get => tiltFallback;
            set => tiltFallback = value;
        }

        /// <summary>With <see cref="TiltFallback.FadeToUpright"/>, the surface angle, in degrees, where instances stand fully upright.</summary>
        public float FadeUntil
        {
            get => fadeUntil;
            set => fadeUntil = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>
        /// How far instances are pushed straight down into the ground, in world units (at least 0), multiplied by their random
        /// scale (its Y factor). 0 by default.
        /// </summary>
        public float Sink
        {
            get => sink;
            set => sink = Mathf.Max(0f, value);
        }

        /// <summary>Whether surface raycasts skip objects already placed under the engine. On by default.</summary>
        public bool IgnorePlacedObjects
        {
            get => ignorePlacedObjects;
            set => ignorePlacedObjects = value;
        }

        /// <summary>
        /// The layers whose colliders count as ground in surface raycasts (the placement tool, Area mode and
        /// <see cref="ObjectPlacement.TryGetSurfacePoint(LevelDesignerEngine, Ray, out RaycastHit, float, int)"/>). Everything by default.
        /// </summary>
        public LayerMask SurfaceLayers
        {
            get => surfaceLayers;
            set => surfaceLayers = value;
        }

        /// <summary>Smallest surface slope, in degrees from flat, where instances are placed.</summary>
        public float MinSlope
        {
            get => minSlope;
            set => minSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Largest surface slope, in degrees from flat, where instances are placed.</summary>
        public float MaxSlope
        {
            get => maxSlope;
            set => maxSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Lowest world height (Y) where instances are placed.</summary>
        public float MinHeight
        {
            get => minHeight;
            set => minHeight = value;
        }

        /// <summary>Highest world height (Y) where instances are placed.</summary>
        public float MaxHeight
        {
            get => maxHeight;
            set => maxHeight = value;
        }

        /// <summary>Radius of Area mode, in world units (at least 0.01).</summary>
        public float AreaRadius
        {
            get => areaRadius;
            set => areaRadius = Mathf.Max(0.01f, value);
        }

        /// <summary>Instances per area placement (at least 1). A maximum with Even Spacing, noise or filters.</summary>
        public int Density
        {
            get => density;
            set => density = Mathf.Max(1, value);
        }

        /// <summary>How Area mode spreads instances: independent random points, or evenly spaced.</summary>
        public AreaDistribution Distribution
        {
            get => distribution;
            set => distribution = value;
        }

        /// <summary>With <see cref="AreaDistribution.EvenSpacing"/> or <see cref="AreaDistribution.SpacedRandom"/>, the smallest distance between two instances of one area placement.</summary>
        public float MinDistance
        {
            get => minDistance;
            set => minDistance = Mathf.Max(0.01f, value);
        }

        /// <summary>Whether Area mode drops points in the clearings of a world-space noise pattern (see <see cref="DensityNoise"/>).</summary>
        public bool UseNoise
        {
            get => useNoise;
            set => useNoise = value;
        }

        /// <summary>Size of the noise patches, in world units.</summary>
        public float NoiseScale
        {
            get => noiseScale;
            set => noiseScale = Mathf.Max(0.1f, value);
        }

        /// <summary>Fraction of the ground, from 0 to 1, that the noise patches cover.</summary>
        public float Coverage
        {
            get => coverage;
            set => coverage = Mathf.Clamp01(value);
        }

        /// <summary>Minimum random angle, in degrees, around the instance's up axis. Equal to <see cref="MaxRotation"/> for a fixed angle.</summary>
        public float MinRotation
        {
            get => minRotation;
            set => minRotation = Mathf.Clamp(value, -180f, 180f);
        }

        /// <summary>Maximum random angle, in degrees, around the instance's up axis.</summary>
        public float MaxRotation
        {
            get => maxRotation;
            set => maxRotation = Mathf.Clamp(value, -180f, 180f);
        }

        /// <summary>Minimum uniform factor applied to the prefab's scale. Equal to <see cref="MaxScale"/> for a fixed factor.</summary>
        public float MinScale
        {
            get => minScale;
            set => minScale = Mathf.Max(0.01f, value);
        }

        /// <summary>Maximum uniform factor applied to the prefab's scale.</summary>
        public float MaxScale
        {
            get => maxScale;
            set => maxScale = Mathf.Max(0.01f, value);
        }

        /// <summary>Sets <see cref="MinRotation"/> and <see cref="MaxRotation"/> to the same angle, so every instance gets it.</summary>
        /// <param name="angle">Degrees around the up axis (-180 to 180).</param>
        public void SetFixedRotation(float angle) => MinRotation = MaxRotation = angle;

        /// <summary>Sets <see cref="MinScale"/> and <see cref="MaxScale"/> to the same factor, so every instance gets it.</summary>
        /// <param name="factor">Factor applied to the prefab's scale.</param>
        public void SetFixedScale(float factor) => MinScale = MaxScale = factor;
    }
}
