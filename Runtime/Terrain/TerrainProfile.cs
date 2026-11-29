using System;
using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Ready-made layer stacks to start a <see cref="TerrainProfile"/> from. A template is only a starting point: once
    /// applied, the profile is just its own layers, and changing it doesn't change the template.
    /// </summary>
    public enum TerrainTemplate
    {
        /// <summary>Hills and a mountain core, fading to the sea on every side.</summary>
        Island,

        /// <summary>Several separate islands of different sizes in open sea.</summary>
        Archipelago,

        /// <summary>Tall ridged ranges over rolling ground.</summary>
        Mountains,

        /// <summary>Gentle rolling hills.</summary>
        Hills,
    }

    /// <summary>What <see cref="TerrainProfile.ApplyTemplate(TerrainTemplate, TemplateMode)"/> does with the layers already in the profile.</summary>
    public enum TemplateMode
    {
        /// <summary>Removes the profile's layers and takes the template's layers and sea level.</summary>
        Replace,

        /// <summary>Keeps the profile's layers and sea level, and adds the template's layers after them.</summary>
        Append,
    }

    /// <summary>
    /// A reusable description of a terrain: an ordered stack of <see cref="HeightLayer"/>s plus the sea level. Engines
    /// reference a profile; <see cref="TerrainGeneration"/> applies it to their terrain.
    /// </summary>
    [CreateAssetMenu(menuName = "FUAH Level Designer Pro/Terrain Profile", fileName = "TerrainProfile")]
    public sealed class TerrainProfile : ScriptableObject
    {
        [SerializeReference]
        private List<HeightLayer> layers = new List<HeightLayer>();

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Height of the water, as a fraction of the terrain's height. It only decides what is under water: raising it floods more of the same terrain and never changes the heights.")]
        private float seaLevel = 0.15f;

        /// <summary>The layers, applied in order. Changes from code are not recorded for Undo.</summary>
        public List<HeightLayer> Layers => layers;

        /// <summary>Height of the sea, as a fraction (0-1) of the terrain's height.</summary>
        public float SeaLevel
        {
            get => seaLevel;
            set => seaLevel = Mathf.Clamp01(value);
        }

        /// <summary>Whether any layer is enabled.</summary>
        public bool HasEnabledLayers
        {
            get
            {
                foreach (var layer in layers)
                {
                    if (layer != null && layer.Enabled)
                        return true;
                }

                return false;
            }
        }

        /// <summary>Adds a layer at the end of the stack and returns it.</summary>
        /// <returns>The new layer.</returns>
        public T Add<T>() where T : HeightLayer, new()
        {
            var layer = new T();
            layers.Add(layer);
            return layer;
        }

        /// <summary>Creates a profile in memory, filled with <paramref name="template"/>. Save it with <c>AssetDatabase.CreateAsset</c> to reuse it.</summary>
        /// <param name="template">The template to start from.</param>
        /// <returns>The new profile.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The template doesn't exist.</exception>
        public static TerrainProfile Create(TerrainTemplate template = TerrainTemplate.Island)
        {
            var profile = CreateInstance<TerrainProfile>();
            profile.ApplyTemplate(template);
            return profile;
        }

        /// <summary>
        /// Fills the profile from <paramref name="template"/>. With <see cref="TemplateMode.Replace"/> (the default) the
        /// existing layers and the sea level are replaced; with <see cref="TemplateMode.Append"/> the template's layers
        /// are added after the existing ones and the sea level is kept. The profile doesn't remember the template.
        /// Changes from code are not recorded for Undo.
        /// </summary>
        /// <param name="template">The template to copy.</param>
        /// <param name="mode">Replace the layers, or add after them.</param>
        /// <exception cref="ArgumentOutOfRangeException">The template doesn't exist.</exception>
        public void ApplyTemplate(TerrainTemplate template, TemplateMode mode = TemplateMode.Replace)
        {
            var templateLayers = new List<HeightLayer>();
            var templateSeaLevel = BuildTemplate(template, templateLayers);
            Fill(templateLayers, templateSeaLevel, mode);
        }

        /// <summary>
        /// Fills the profile from the layers of another profile, like a template of your own. The layers are copied, so
        /// the two profiles don't affect each other afterwards. <see cref="TemplateMode.Replace"/> also takes
        /// <paramref name="source"/>'s sea level; <see cref="TemplateMode.Append"/> keeps this profile's.
        /// </summary>
        /// <param name="source">The profile to copy.</param>
        /// <param name="mode">Replace the layers, or add after them.</param>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
        public void ApplyTemplate(TerrainProfile source, TemplateMode mode = TemplateMode.Replace)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            // Copy first: the source may be this profile.
            var copies = new List<HeightLayer>();
            foreach (var layer in source.layers)
            {
                if (layer != null)
                    copies.Add(layer.Clone());
            }

            Fill(copies, source.seaLevel, mode);
        }

        private void Fill(List<HeightLayer> newLayers, float newSeaLevel, TemplateMode mode)
        {
            if (mode == TemplateMode.Replace)
            {
                layers.Clear();
                seaLevel = newSeaLevel;
            }

            layers.AddRange(newLayers);
        }

        // Adds the template's layers to the list and returns its sea level.
        private static float BuildTemplate(TerrainTemplate template, List<HeightLayer> result)
        {
            switch (template)
            {
                case TerrainTemplate.Island:
                    result.Add(new NoiseLayer { Height = 0.5f, Scale = 250f, Octaves = 5 });
                    result.Add(new RidgedNoiseLayer { Combine = NoiseCombine.Max, Height = 0.75f, Scale = 350f, Octaves = 6 });
                    result.Add(new HydraulicErosionLayer());
                    result.Add(new IslandMaskLayer { Radius = 0.95f, Falloff = 0.4f });
                    result.Add(new RiverLayer { Count = 3, SourceMinHeight = 0.4f, RiverMouthHeight = 0.15f, Width = 14f, Depth = 6f, MinLength = 100f });
                    return 0.15f;
                case TerrainTemplate.Archipelago:
                    result.Add(new NoiseLayer { Height = 0.5f, Scale = 250f, Octaves = 5 });
                    result.Add(new RidgedNoiseLayer { Combine = NoiseCombine.Max, Height = 0.6f, Scale = 300f, Octaves = 6 });
                    result.Add(new HydraulicErosionLayer());
                    result.Add(new ArchipelagoMaskLayer { Count = 4, MinRadius = 0.22f, MaxRadius = 0.32f, MinSpacing = 0.03f, MinHeight = 0.35f, MaxHeight = 0.7f, Falloff = 0.35f, CoastNoise = 0.3f });
                    result.Add(new RiverLayer { Count = 4, SourceMinHeight = 0.4f, RiverMouthHeight = 0.15f, Width = 14f, Depth = 6f, MinLength = 100f });
                    return 0.15f;
                case TerrainTemplate.Mountains:
                    result.Add(new NoiseLayer { Height = 0.35f, Scale = 400f, Octaves = 5 });
                    result.Add(new RidgedNoiseLayer { Combine = NoiseCombine.Max, Height = 0.8f, Scale = 300f, Octaves = 6 });
                    result.Add(new HydraulicErosionLayer());
                    result.Add(new RiverLayer { Count = 4, SourceMinHeight = 0.4f, RiverMouthHeight = 0.1f, Width = 14f, Depth = 6f, MinLength = 80f });
                    return 0.1f;
                case TerrainTemplate.Hills:
                    result.Add(new NoiseLayer { Height = 0.4f, Scale = 200f, Octaves = 5, Persistence = 0.45f });
                    result.Add(new HydraulicErosionLayer());
                    return 0.1f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(template), template, null);
            }
        }
    }
}
