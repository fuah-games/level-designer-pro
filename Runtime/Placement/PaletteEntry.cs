using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// How a <see cref="PaletteEntry"/> orients its instances on the surface.
    /// </summary>
    public enum EntryAlignment
    {
        /// <summary>Follow the engine's <see cref="PrefabGenerationSettings.AlignToSurfaceNormal"/> setting.</summary>
        UseEngine,

        /// <summary>Always tilt the instance's up axis onto the surface normal.</summary>
        AlignToSurfaceNormal,

        /// <summary>Never tilt: the instance keeps the prefab's world up.</summary>
        KeepUpright,
    }

    /// <summary>
    /// A prefab in a <see cref="PrefabPalette"/>, with its weight in random picks and optional
    /// overrides of the engine's <see cref="PrefabGenerationSettings"/>.
    /// </summary>
    [Serializable]
    public sealed class PaletteEntry
    {
        [SerializeField]
        private GameObject prefab;

        [SerializeField]
        [Tooltip("Disabled entries are never placed.")]
        private bool enabled = true;

        [SerializeField]
        [Tooltip("Place this entry as a terrain tree, drawn by the engine's Terrain, instead of a GameObject. The prefab must be usable as a terrain tree (a mesh on its root, or an LOD Group). Trees stand upright and only go on the engine's Terrain.")]
        private bool placeAsTerrainTree;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Relative chance of this entry in weighted random picks. 0 excludes it from random picks.")]
        private float weight = 1f;

        [SerializeField]
        [Tooltip("Use this entry's rotation range instead of the engine's.")]
        private bool overrideRotation;

        [SerializeField]
        [Range(-180f, 180f)]
        [Tooltip("Each instance is rotated around its up axis by a random angle between Min and Max, in degrees. Set both to the same value for a fixed angle.")]
        private float minRotation = -180f;

        [SerializeField]
        [Range(-180f, 180f)]
        [Tooltip("Each instance is rotated around its up axis by a random angle between Min and Max, in degrees. Set both to the same value for a fixed angle.")]
        private float maxRotation = 180f;

        [SerializeField]
        [Tooltip("Use this entry's scale range instead of the engine's.")]
        private bool overrideScale;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Each instance's scale is multiplied by a random uniform factor between Min and Max. Set both to the same value for a fixed factor.")]
        private float minScale = 0.8f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Each instance's scale is multiplied by a random uniform factor between Min and Max. Set both to the same value for a fixed factor.")]
        private float maxScale = 1.2f;

        [SerializeField]
        [Tooltip("Pick a separate random factor for each axis, between Min Axis Scale and Max Axis Scale, instead of one uniform factor. A terrain tree takes X as its width and Y as its height.")]
        private bool scalePerAxis;

        [SerializeField]
        [Tooltip("Lowest scale factor per axis. Each axis is picked on its own; equal values give a fixed factor.")]
        private Vector3 minAxisScale = new Vector3(0.8f, 0.8f, 0.8f);

        [SerializeField]
        [Tooltip("Highest scale factor per axis.")]
        private Vector3 maxAxisScale = new Vector3(1.2f, 1.2f, 1.2f);

        [SerializeField]
        [Tooltip("Use this entry's slope range instead of the engine's, for example to keep trees on fairly flat ground.")]
        private bool overrideSlope;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("This entry is only placed where the surface's slope, in degrees from flat, is between Min and Max.")]
        private float minSlope;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("This entry is only placed where the surface's slope, in degrees from flat, is between Min and Max.")]
        private float maxSlope = 30f;

        [SerializeField]
        [Tooltip("Use this entry's height range instead of the engine's.")]
        private bool overrideHeight;

        [SerializeField]
        [Tooltip("This entry is only placed where the surface's world height (Y) is between Min and Max.")]
        private float minHeight;

        [SerializeField]
        [Tooltip("This entry is only placed where the surface's world height (Y) is between Min and Max.")]
        private float maxHeight = 100f;

        [SerializeField]
        [Tooltip("In Area mode, use this entry's own noise patches instead of the engine's Noise setting (even when the engine's Noise is off), for example trees in patches and grass everywhere.")]
        private bool overrideNoise;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("Size of this entry's noise patches, in world units. Entries with the same scale share the same patches.")]
        private float noiseScale = 10f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much of the ground this entry's patches cover: 0 is nowhere, 1 is everywhere.")]
        private float coverage = 0.5f;

        [SerializeField]
        [Tooltip("In Area mode, limit how many instances of this entry each placement makes (or each generation scope, when building a level from code), for example at most one chest.")]
        private bool limitCount;

        [SerializeField]
        [Min(0)]
        [Tooltip("Instances of this entry placed first in each Area placement, where there are suitable points. They count toward Density.")]
        private int minCount;

        [SerializeField]
        [Min(0)]
        [Tooltip("Most instances of this entry in each Area placement (or generation scope). Once reached, the entry isn't picked again.")]
        private int maxCount = 1;

        [SerializeField]
        [Tooltip("Use the engine's Align to Surface Normal setting, or always align, or always keep instances upright.")]
        private EntryAlignment alignment = EntryAlignment.UseEngine;

        [SerializeField]
        [Tooltip("Give this entry its own tilt limit instead of the engine's, for example palms that follow the ground up to 25 degrees and then stand upright. Only matters when the entry follows the ground.")]
        private bool overrideTilt;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("The most this entry follows the ground, in degrees away from world up.")]
        private float maxTilt = 30f;

        [SerializeField]
        [Tooltip("What happens where the surface is steeper than this entry's Max Tilt. Don't place makes this entry skip the spot, so another entry can take it.")]
        private TiltFallback tiltFallback = TiltFallback.LeanToLimit;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("With Fade to upright, the surface angle in degrees at which this entry stands fully upright.")]
        private float fadeUntil = 45f;

        [SerializeField]
        [Tooltip("Use this entry's sink depth instead of the engine's.")]
        private bool overrideSink;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How far each instance is pushed straight down into the ground, in world units, multiplied by its random scale. Hides the gap under props with a flat base, such as rocks, on uneven ground.")]
        private float sink = 0.2f;

        /// <summary>Creates an enabled entry with no prefab and weight 1.</summary>
        public PaletteEntry()
        {
        }

        /// <summary>Creates an enabled entry without overrides.</summary>
        /// <param name="prefab">What the entry places.</param>
        /// <param name="weight">Relative chance in weighted picks.</param>
        public PaletteEntry(GameObject prefab, float weight = 1f)
        {
            this.prefab = prefab;
            Weight = weight;
        }

        /// <summary>What the entry places.</summary>
        public GameObject Prefab
        {
            get => prefab;
            set => prefab = value;
        }

        /// <summary>Disabled entries are never placed. On by default.</summary>
        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        /// <summary>
        /// Whether the entry is placed as a terrain tree on the engine's <see cref="LevelDesignerEngine.Terrain"/> instead of
        /// as a GameObject (see <see cref="TerrainTrees"/>). Trees stand upright (alignment and tilt are ignored), take the
        /// rotation range and the scale range (as the tree's width and height scale, not multiplied by the prefab's), and
        /// only go on the engine's terrain. Off by default.
        /// </summary>
        public bool PlaceAsTerrainTree
        {
            get => placeAsTerrainTree;
            set => placeAsTerrainTree = value;
        }

        /// <summary>Relative chance in weighted random picks; 0 excludes the entry from them. Negative values become
        /// 0.</summary>
        public float Weight
        {
            get => weight;
            set => weight = Mathf.Max(0f, value);
        }

        /// <summary>Whether this entry can be placed: enabled and with a prefab.</summary>
        public bool IsPlaceable => enabled && prefab != null;

        /// <summary>Whether weighted random picks can choose this entry.</summary>
        public bool IsPickable => IsPlaceable && weight > 0f;

        /// <summary>Whether <see cref="MinRotation"/> and <see cref="MaxRotation"/> replace the engine's rotation range.</summary>
        public bool OverrideRotation
        {
            get => overrideRotation;
            set => overrideRotation = value;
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

        /// <summary>Whether <see cref="MinScale"/> and <see cref="MaxScale"/> replace the engine's scale range.</summary>
        public bool OverrideScale
        {
            get => overrideScale;
            set => overrideScale = value;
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

        /// <summary>
        /// With <see cref="OverrideScale"/>, pick each axis on its own between <see cref="MinAxisScale"/> and
        /// <see cref="MaxAxisScale"/> instead of one uniform factor. A terrain tree takes X as its width and Y as its height.
        /// </summary>
        public bool ScalePerAxis
        {
            get => scalePerAxis;
            set => scalePerAxis = value;
        }

        /// <summary>With <see cref="ScalePerAxis"/>, the lowest factor of each axis (at least 0.01).</summary>
        public Vector3 MinAxisScale
        {
            get => minAxisScale;
            set => minAxisScale = Vector3.Max(value, Vector3.one * 0.01f);
        }

        /// <summary>With <see cref="ScalePerAxis"/>, the highest factor of each axis (at least 0.01).</summary>
        public Vector3 MaxAxisScale
        {
            get => maxAxisScale;
            set => maxAxisScale = Vector3.Max(value, Vector3.one * 0.01f);
        }

        /// <summary>Whether <see cref="MinSlope"/> and <see cref="MaxSlope"/> replace the engine's slope range.</summary>
        public bool OverrideSlope
        {
            get => overrideSlope;
            set => overrideSlope = value;
        }

        /// <summary>With <see cref="OverrideSlope"/>, the smallest slope allowed, in degrees from flat
        /// (0-90).</summary>
        public float MinSlope
        {
            get => minSlope;
            set => minSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>With <see cref="OverrideSlope"/>, the largest slope allowed, in degrees from flat (0-90).</summary>
        public float MaxSlope
        {
            get => maxSlope;
            set => maxSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Whether <see cref="MinHeight"/> and <see cref="MaxHeight"/> replace the engine's height range.</summary>
        public bool OverrideHeight
        {
            get => overrideHeight;
            set => overrideHeight = value;
        }

        /// <summary>With <see cref="OverrideHeight"/>, the lowest world height (Y) allowed.</summary>
        public float MinHeight
        {
            get => minHeight;
            set => minHeight = value;
        }

        /// <summary>With <see cref="OverrideHeight"/>, the highest world height (Y) allowed.</summary>
        public float MaxHeight
        {
            get => maxHeight;
            set => maxHeight = value;
        }

        /// <summary>Whether <see cref="NoiseScale"/> and <see cref="Coverage"/> replace the engine's noise for this entry.</summary>
        public bool OverrideNoise
        {
            get => overrideNoise;
            set => overrideNoise = value;
        }

        /// <summary>With <see cref="OverrideNoise"/>, the size of this entry's noise patches, in world units (at least
        /// 0.1).</summary>
        public float NoiseScale
        {
            get => noiseScale;
            set => noiseScale = Mathf.Max(0.1f, value);
        }

        /// <summary>With <see cref="OverrideNoise"/>, the share of the ground this entry's patches cover, from 0 to
        /// 1.</summary>
        public float Coverage
        {
            get => coverage;
            set => coverage = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Whether <see cref="MinCount"/> and <see cref="MaxCount"/> apply. They count per Area placement call, or across
        /// a whole <see cref="LevelDesignerEngine.BeginGeneration"/> scope inside one. Single mode ignores them.
        /// </summary>
        public bool LimitCount
        {
            get => limitCount;
            set => limitCount = value;
        }

        /// <summary>Instances placed first in each Area placement (or scope), where suitable points exist.</summary>
        public int MinCount
        {
            get => minCount;
            set => minCount = Mathf.Max(0, value);
        }

        /// <summary>Most instances per Area placement (or scope). Never below <see cref="MinCount"/> in effect.</summary>
        public int MaxCount
        {
            get => maxCount;
            set => maxCount = Mathf.Max(0, value);
        }

        // The limits as applied: with Limit Count off, no limits; Max is at least Min.
        internal int EffectiveMinCount => limitCount ? minCount : 0;
        internal int EffectiveMaxCount => limitCount ? Mathf.Max(minCount, maxCount) : int.MaxValue;

        /// <summary>Whether instances follow the surface: the engine's setting, always, or never.</summary>
        public EntryAlignment Alignment
        {
            get => alignment;
            set => alignment = value;
        }

        /// <summary>Whether <see cref="MaxTilt"/>, <see cref="TiltFallback"/> and <see cref="FadeUntil"/> replace the engine's tilt limit for this entry.</summary>
        public bool OverrideTilt
        {
            get => overrideTilt;
            set => overrideTilt = value;
        }

        /// <summary>With <see cref="OverrideTilt"/>, the most this entry follows the ground, in degrees away from world up.</summary>
        public float MaxTilt
        {
            get => maxTilt;
            set => maxTilt = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>With <see cref="OverrideTilt"/>, what this entry does on a surface steeper than <see cref="MaxTilt"/>.</summary>
        public TiltFallback TiltFallback
        {
            get => tiltFallback;
            set => tiltFallback = value;
        }

        /// <summary>With <see cref="TiltFallback.FadeToUpright"/>, the surface angle, in degrees, where this entry stands fully upright.</summary>
        public float FadeUntil
        {
            get => fadeUntil;
            set => fadeUntil = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Whether <see cref="Sink"/> replaces the engine's sink depth for this entry.</summary>
        public bool OverrideSink
        {
            get => overrideSink;
            set => overrideSink = value;
        }

        /// <summary>
        /// With <see cref="OverrideSink"/>, how far instances are pushed straight down into the ground, in world units (at
        /// least 0). It is multiplied by the instance's random scale (its Y factor), so big and small ones sink alike.
        /// </summary>
        public float Sink
        {
            get => sink;
            set => sink = Mathf.Max(0f, value);
        }

        /// <summary>Whether instances of this entry follow the ground: its own <see cref="Alignment"/>, or the engine's setting.</summary>
        internal bool AlignsToSurface(PrefabGenerationSettings settings)
        {
            switch (alignment)
            {
                case EntryAlignment.AlignToSurfaceNormal:
                    return true;
                case EntryAlignment.KeepUpright:
                    return false;
                default:
                    return settings.AlignToSurfaceNormal;
            }
        }

        // The tilt limit this entry follows: its own with Override Tilt, the engine's otherwise.
        internal void ResolveTilt(PrefabGenerationSettings settings, out float limit, out TiltFallback fallback, out float fade)
        {
            if (overrideTilt)
            {
                limit = maxTilt;
                fallback = tiltFallback;
                fade = fadeUntil;
            }
            else
            {
                limit = settings.MaxTilt;
                fallback = settings.TiltFallback;
                fade = settings.FadeUntil;
            }
        }

        /// <summary>Whether Area mode applies a noise pattern to this entry: its own, or the engine's when it has Noise on.</summary>
        /// <param name="settings">The engine's placement settings.</param>
        /// <returns>True when a noise pattern applies.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
        public bool UsesNoise(PrefabGenerationSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            return overrideNoise || settings.UseNoise;
        }

        /// <summary>
        /// The chance, from 0 to 1, that Area mode keeps this entry at <paramref name="point"/>: this entry's noise where
        /// overridden, the engine's when it has Noise on, and 1 when neither applies. See <see cref="DensityNoise.KeepChance"/>.
        /// </summary>
        /// <param name="settings">The engine's placement settings.</param>
        /// <param name="point">World position to test.</param>
        /// <param name="seed">Seed of the noise pattern.</param>
        /// <returns>The chance, from 0 to 1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
        public float NoiseKeepChance(PrefabGenerationSettings settings, Vector3 point, int seed)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            if (overrideNoise)
                return DensityNoise.KeepChance(point, noiseScale, coverage, seed);
            return settings.UseNoise ? DensityNoise.KeepChance(point, settings.NoiseScale, settings.Coverage, seed) : 1f;
        }

        /// <summary>
        /// Whether this entry can be placed on a surface at <paramref name="point"/> with the given <paramref name="normal"/>:
        /// its slope and height are within this entry's ranges where overridden, the engine's <paramref name="settings"/> otherwise.
        /// </summary>
        /// <param name="settings">The engine's placement settings.</param>
        /// <param name="point">Surface point in world space.</param>
        /// <param name="normal">Surface normal at that point.</param>
        /// <returns>True when the entry accepts the surface.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
        public bool AcceptsSurface(PrefabGenerationSettings settings, Vector3 point, Vector3 normal)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var slope = SurfaceTilt.Angle(normal);
            var slopeOk = overrideSlope
                ? InRange(slope, minSlope, maxSlope)
                : InRange(slope, settings.MinSlope, settings.MaxSlope);
            var heightOk = overrideHeight
                ? InRange(point.y, minHeight, maxHeight)
                : InRange(point.y, settings.MinHeight, settings.MaxHeight);
            return slopeOk && heightOk && AcceptsTilt(settings, slope);
        }

        // With Don't place, an entry that follows the ground doesn't accept a surface steeper than its Max Tilt.
        private bool AcceptsTilt(PrefabGenerationSettings settings, float slope)
        {
            if (placeAsTerrainTree || !AlignsToSurface(settings))
                return true;

            ResolveTilt(settings, out var limit, out var fallback, out _);
            return SurfaceTilt.Allows(slope, limit, fallback);
        }

        // Ranges work in either order, like the rotation and scale ranges. The small margin keeps a limit like
        // "max 30 degrees" from rejecting a surface that is 30 degrees up to floating-point error.
        private static bool InRange(float value, float a, float b)
        {
            const float margin = 1e-3f;
            return value >= Mathf.Min(a, b) - margin && value <= Mathf.Max(a, b) + margin;
        }

        /// <summary>Overrides the engine's rotation with a fixed angle for this entry.</summary>
        /// <param name="angle">Degrees around the up axis (-180 to 180).</param>
        public void SetFixedRotation(float angle)
        {
            overrideRotation = true;
            MinRotation = MaxRotation = angle;
        }

        /// <summary>Overrides the engine's scale with a fixed factor for this entry.</summary>
        /// <param name="factor">Factor applied to the prefab's scale.</param>
        public void SetFixedScale(float factor)
        {
            overrideScale = true;
            MinScale = MaxScale = factor;
        }
    }
}
