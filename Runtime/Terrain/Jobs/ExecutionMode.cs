namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>How terrain generation and texture painting run their per-cell loops.</summary>
    public enum ExecutionMode
    {
        /// <summary>Plain C# on the calling thread. The reference implementation the Burst path is tested against.</summary>
        Managed,

        /// <summary>Burst-compiled jobs spread over the worker threads. Same result as Managed within a tiny tolerance, much faster.</summary>
        [UnityEngine.InspectorName("Burst (jobs)")]
        Burst,
    }
}
