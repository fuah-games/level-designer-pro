using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains;

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>
    /// How the selected layer's fields are grouped in the Inspector: which serialized fields go under which heading, in
    /// which order. Fields no group names (a custom layer's own, say) are shown after the groups.
    /// </summary>
    internal static class LayerFieldLayout
    {
        internal readonly struct Group
        {
            public readonly string Title;
            /// <summary>A closed-by-default foldout for finer settings, rather than an always visible heading.</summary>
            public readonly bool Foldout;
            public readonly string[] Fields;

            public Group(string title, bool foldout, params string[] fields)
            {
                Title = title;
                Foldout = foldout;
                Fields = fields;
            }
        }

        internal static IReadOnlyList<Group> For(HeightLayer layer)
        {
            switch (layer)
            {
                case NoiseLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength", "combine"),
                        new Group("Shape", false, "height", "scale", "sharpness"),
                        new Group("Detail", true, "octaves", "persistence", "lacunarity", "offset"),
                    };
                case TerraceLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Steps", false, "stepHeight", "baseHeight", "sharpness"),
                    };
                case CraterLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Craters", false, "count", "minHeight", "minSeparation", "chance"),
                        new Group("Bowl", false, "minRadius", "maxRadius", "depth", "floorSize"),
                        new Group("Rim", false, "rimHeight", "rimWidth"),
                        new Group("Roughness", true, "floorNoise", "irregularity"),
                    };
                case IslandMaskLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Shape", false, "shape", "profile", "coneCurve", "radius", "falloff", "baseHeight"),
                        new Group("Coast", false, "coastNoise", "coastScale"),
                    };
                case ArchipelagoMaskLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Islands", false, "count", "minRadius", "maxRadius", "minSpacing"),
                        new Group("Shape", false, "profile", "coneCurve", "minHeight", "maxHeight", "falloff", "baseHeight"),
                        new Group("Coast", false, "coastNoise", "coastScale"),
                    };
                case HydraulicErosionLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Erosion", false, "dropletsPer1000Cells", "erosion", "deposition"),
                        new Group("Detail", true, "evaporation", "lifetime", "advanced"),
                    };
                case ThermalErosionLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Erosion", false, "talusAngle", "iterations"),
                    };
                case RiverLayer _:
                    return new[]
                    {
                        new Group("Blend", false, "strength"),
                        new Group("Rivers", false, "count", "sourceMinHeight", "startAtTop", "riverMouthHeight", "minLength"),
                        new Group("Channel", false, "width", "depth", "meander"),
                        new Group("Lakes", false, "minLakeDepth"),
                        new Group("Surface", false, "surfaceMaterial", "surfaceWidth", "surfaceHeight", "surfaceFollowGround",
                            "surfaceEdgeSoftness", "surfaceEdgeNoise", "surfaceEdgeNoiseScale", "surfaceEdgeFoam", "surfaceEndFade"),
                    };
                default:
                    return new[] { new Group("Blend", false, "strength") };
            }
        }
    }
}
