#if !UNITY_6000_6_OR_NEWER
using System;

namespace FuahGames.LevelDesignerPro
{
    /// <summary>
    /// Stands in for Unity's attribute of the same name in versions without it. It marks static members that keep their value
    /// when entering Play mode without a domain reload.
    /// </summary>
    [AttributeUsage(AttributeTargets.All)]
    internal sealed class NoAutoStaticsCleanupAttribute : Attribute
    {
    }
}
#endif
