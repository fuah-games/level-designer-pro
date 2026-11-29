using UnityEditor;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor
{
    internal static class LevelDesignerProMenu
    {
        [MenuItem("Tools/FUAH Games/Level Designer PRO/About")]
        private static void About()
        {
            Debug.Log($"FUAH Games Level Designer PRO {LevelDesignerPro.Version}");
        }
    }
}
