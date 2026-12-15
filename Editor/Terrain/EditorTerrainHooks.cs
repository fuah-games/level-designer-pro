using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>
    /// Plugs the Editor's Undo into terrain generation, so generating from code in edit mode behaves like the Inspector button.
    /// </summary>
    [InitializeOnLoad]
    internal static class EditorTerrainHooks
    {
        static EditorTerrainHooks()
        {
            TerrainGeneration.EditorRecordTerrain = (data, name) => Undo.RegisterCompleteObjectUndo(data, name);
            TerrainGeneration.EditorRegisterCreated = (created, name) => Undo.RegisterCreatedObjectUndo(created, name);
            TerrainGeneration.EditorDestroy = Undo.DestroyObjectImmediate;
            TerrainTexturing.EditorRecordTextures = (data, name) =>
            {
                // The splatmaps are textures kept next to the data, so they need recording too.
                var objects = new System.Collections.Generic.List<Object> { data };
                objects.AddRange(data.alphamapTextures);
                Undo.RegisterCompleteObjectUndo(objects.ToArray(), name);
            };
        }
    }
}
