using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Marks the surface a <see cref="RiverLayer"/> with a <see cref="RiverLayer.SurfaceMaterial"/> left under the terrain.
    /// <see cref="TerrainGeneration.Generate"/> replaces these on every generation and
    /// <see cref="TerrainGeneration.ResetTerrain"/> removes them, so don't put anything of your own on them.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class RiverSurfaceObject : MonoBehaviour
    {
        internal const string DefaultName = "River Surface";

        /// <summary>The surfaces under a terrain.</summary>
        /// <param name="terrain">The terrain.</param>
        /// <returns>The surfaces, empty when there are none.</returns>
        public static RiverSurfaceObject[] Under(Terrain terrain) =>
            terrain == null ? new RiverSurfaceObject[0] : terrain.GetComponentsInChildren<RiverSurfaceObject>(true);

        // Removes the terrain's surfaces, then adds one per enabled River layer with a material and rivers.
        internal static void Rebuild(Terrain terrain, IReadOnlyList<HeightLayer> layers)
        {
            Clear(terrain);
            if (layers == null)
                return;

            var index = 0;
            foreach (var layer in layers)
            {
                if (layer is not RiverLayer rivers || !rivers.Enabled || rivers.SurfaceMaterial == null)
                    continue;

                var mesh = RiverSurface.Build(rivers.LastRivers, terrain.terrainData, rivers.SurfaceSettings);
                if (mesh == null)
                    continue;

                var name = string.IsNullOrEmpty(rivers.CustomName) ? DefaultName : $"{rivers.CustomName} Surface";
                mesh.name = name;
                var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(RiverSurfaceObject));
                surface.transform.SetParent(terrain.transform, false);
                surface.transform.SetSiblingIndex(index++);
                surface.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = surface.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = rivers.SurfaceMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (!Application.isPlaying)
                    TerrainGeneration.EditorRegisterCreated?.Invoke(surface, "Generate Terrain");
            }
        }

        internal static void Clear(Terrain terrain)
        {
            foreach (var surface in Under(terrain))
            {
                if (!Application.isPlaying && TerrainGeneration.EditorDestroy != null)
                {
                    // Undo keeps the mesh, so it can come back with the object.
                    TerrainGeneration.EditorDestroy(surface.gameObject);
                    continue;
                }

                var filter = surface.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    DestroyImmediate(filter.sharedMesh);
                DestroyImmediate(surface.gameObject);
            }
        }
    }
}
