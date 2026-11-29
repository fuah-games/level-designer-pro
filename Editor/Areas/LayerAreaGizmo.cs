using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Areas
{
    /// <summary>
    /// Draws the area of effect of the terrain layer selected in the Terrain Generation section, in blue, with the same
    /// handles as the blocked areas. The area belongs to the layer, so a drag is recorded for Undo on the profile asset.
    /// </summary>
    internal static class LayerAreaGizmo
    {
        /// <summary>
        /// The layer whose area is shown: the one at <paramref name="layerIndex"/> of the engine's profile, when the layer
        /// is limited to an area and there is a terrain to measure from. Null otherwise.
        /// </summary>
        internal static HeightLayer ShownLayer(LevelDesignerEngine engine, int layerIndex)
        {
            var profile = engine != null ? engine.TerrainProfile : null;
            if (profile == null || layerIndex < 0 || layerIndex >= profile.Layers.Count)
                return null;

            var layer = profile.Layers[layerIndex];
            if (layer == null || !layer.AreaOfEffect.Limit || !AreaGizmo.TryGetOrigin(engine, out _, out _))
                return null;
            return layer;
        }

        /// <summary>World Y the area is drawn at: the height of the terrain under its center.</summary>
        internal static float PlaneY(LevelDesignerEngine engine, Area area)
        {
            var terrain = engine.Terrain;
            var middle = terrain.transform.position + terrain.terrainData.size * 0.5f;
            return terrain.transform.position.y + terrain.SampleHeight(new Vector3(middle.x + area.Center.x, 0f, middle.z + area.Center.y));
        }

        internal static string Label(HeightLayer layer) =>
            layer.AreaOfEffect.Invert ? $"{layer.DisplayName}: everywhere except here" : $"{layer.DisplayName}: area of effect";

        public static void Draw(LevelDesignerEngine engine, int layerIndex, bool editable)
        {
            var layer = ShownLayer(engine, layerIndex);
            if (layer == null)
                return;

            AreaGizmo.TryGetOrigin(engine, out var origin, out _);
            var area = layer.AreaOfEffect.Area;
            var y = PlaneY(engine, area);
            AreaGizmo.DrawArea(area, origin, y, AreaGizmo.LayerPalette, Label(layer), true);
            if (editable && AreaGizmo.HandlesVisible)
                AreaGizmo.DrawAreaHandles(area, origin, y, engine.TerrainProfile, "Layer Area of Effect");
        }
    }
}
