using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// What an instance that follows the ground does on a surface steeper than its Max Tilt (the angle between the
    /// surface normal and world up).
    /// </summary>
    public enum TiltFallback
    {
        /// <summary>Leans toward the surface by Max Tilt and no more. This is how Max Tilt always worked.</summary>
        [InspectorName("Lean to the limit")]
        LeanToLimit,

        /// <summary>Stands straight, as if it didn't follow the ground.</summary>
        [InspectorName("Stand upright")]
        StandUpright,

        /// <summary>The lean fades from Max Tilt down to upright as the surface gets steeper, reaching upright at Fade Until.</summary>
        [InspectorName("Fade to upright")]
        FadeToUpright,

        /// <summary>Isn't placed there: the entry doesn't accept the spot, so another entry can take it, or it is skipped.</summary>
        [InspectorName("Don't place")]
        DontPlace,
    }

    /// <summary>The tilt maths shared by placement and the surface filters.</summary>
    internal static class SurfaceTilt
    {
        // Keeps a limit like "25 degrees" from rejecting a surface that is 25 degrees up to floating-point error.
        private const float Margin = 1e-3f;

        /// <summary>Angle in degrees between the surface normal and world up (0 for a flat surface or no normal).</summary>
        public static float Angle(Vector3 normal) => normal != Vector3.zero ? Vector3.Angle(normal, Vector3.up) : 0f;

        /// <summary>
        /// Whether an instance may be placed on a surface at <paramref name="angle"/> from flat: always, except with
        /// <see cref="TiltFallback.DontPlace"/> beyond <paramref name="maxTilt"/>.
        /// </summary>
        public static bool Allows(float angle, float maxTilt, TiltFallback fallback)
        {
            return fallback != TiltFallback.DontPlace || angle <= maxTilt + Margin;
        }

        /// <summary>
        /// The direction an instance's up axis takes on a surface with the given normal: the normal itself up to
        /// <paramref name="maxTilt"/> degrees from world up, and beyond that whatever <paramref name="fallback"/> says.
        /// </summary>
        public static Vector3 Up(Vector3 normal, float maxTilt, TiltFallback fallback, float fadeUntil)
        {
            if (normal == Vector3.zero)
                return Vector3.up;

            var n = normal.normalized;
            var angle = Vector3.Angle(Vector3.up, n);
            if (angle <= maxTilt + Margin)
                return n;

            switch (fallback)
            {
                case TiltFallback.StandUpright:
                case TiltFallback.DontPlace:
                    return Vector3.up;

                case TiltFallback.FadeToUpright:
                    if (fadeUntil <= maxTilt)
                        return Vector3.up;
                    // Starts at Max Tilt (where following the ground fully ends, so there is no jump) and eases to 0.
                    var lean = Mathf.SmoothStep(maxTilt, 0f, Mathf.InverseLerp(maxTilt, fadeUntil, angle));
                    return Vector3.RotateTowards(Vector3.up, n, lean * Mathf.Deg2Rad, 0f);

                default:
                    return Vector3.RotateTowards(Vector3.up, n, maxTilt * Mathf.Deg2Rad, 0f);
            }
        }
    }
}
