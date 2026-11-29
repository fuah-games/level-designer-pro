using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// A reusable look for a terrain: a base <see cref="TerrainLayer"/> that covers everything and an ordered stack of
    /// <see cref="TextureRule"/>s painted over it. Engines reference a profile next to their <see cref="TerrainProfile"/>,
    /// so one shape can be dressed in several looks; <see cref="TerrainTexturing"/> paints it onto their terrain.
    /// </summary>
    [CreateAssetMenu(menuName = "FUAH Level Designer Pro/Texture Profile", fileName = "TextureProfile")]
    public sealed class TextureProfile : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Painted everywhere first; the rules are painted over it.")]
        private TerrainLayer baseLayer;

        [SerializeField]
        private List<TextureRule> rules = new List<TextureRule>();

        /// <summary>The Terrain Layer painted everywhere before the rules. Required: it covers the ground no rule paints.</summary>
        public TerrainLayer BaseLayer
        {
            get => baseLayer;
            set => baseLayer = value;
        }

        /// <summary>The rules, painted in order, each over the ones before. Changes from code are not recorded for Undo.</summary>
        public List<TextureRule> Rules => rules;

        /// <summary>Adds a rule that paints <paramref name="layer"/> at the end of the stack and returns it.</summary>
        /// <param name="layer">The Terrain Layer the rule paints.</param>
        /// <returns>The new rule.</returns>
        public TextureRule Add(TerrainLayer layer)
        {
            var rule = new TextureRule { Layer = layer };
            rules.Add(rule);
            return rule;
        }

        /// <summary>Whether the profile can paint: it needs a base layer to cover the ground the rules leave bare.</summary>
        public bool CanPaint => baseLayer != null;

        /// <summary>
        /// The rules that paint, in order: enabled and with a layer. Channel 0 of the splatmap is the base layer, and each of
        /// these follows in the same order.
        /// </summary>
        /// <returns>A new list with those rules.</returns>
        public List<TextureRule> PaintingRules()
        {
            var result = new List<TextureRule>();
            foreach (var rule in rules)
            {
                if (IsPainting(rule))
                    result.Add(rule);
            }

            return result;
        }

        /// <summary>The Terrain Layers in splatmap order: the base layer, then each of <see cref="PaintingRules"/>.</summary>
        /// <returns>The layers.</returns>
        public TerrainLayer[] TerrainLayers()
        {
            var painting = PaintingRules();
            var layers = new List<TerrainLayer> { baseLayer };
            foreach (var rule in painting)
                layers.Add(rule.Layer);
            return layers.ToArray();
        }

        internal static bool IsPainting(TextureRule rule) => rule != null && rule.Enabled && rule.Layer != null;
    }
}
