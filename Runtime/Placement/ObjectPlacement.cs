using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// Code API for placing objects. The Editor placement tool uses this same API.
    /// </summary>
    public static class ObjectPlacement
    {
        /// <summary>The default length, in world units, of the surface raycasts: 10000.</summary>
        public const float DefaultMaxDistance = 10000f;

        // Kept between plays: in the Editor it holds the Editor's spawner, which EditorObjectSpawner puts back after Play mode.
        [NoAutoStaticsCleanup]
        private static IObjectSpawner spawner = new RuntimeObjectSpawner();

        // Set by the Editor assembly: groups the instances of one area placement into a single Undo step.
        [NoAutoStaticsCleanup]
        internal static Func<string, IDisposable> EditorBeginBatch;

        // Set by the Editor assembly: destroys an object in edit mode with Undo support.
        [NoAutoStaticsCleanup]
        internal static Action<GameObject> EditorDestroy;

        /// <summary>
        /// The strategy that creates instances. By default it calls <c>Object.Instantiate</c>; in the Editor, the package replaces
        /// it so that instances keep their prefab link and support Undo. Replace it to customize spawning, for example with a pool.
        /// </summary>
        /// <exception cref="ArgumentNullException">It is set to null.</exception>
        public static IObjectSpawner Spawner
        {
            get => spawner;
            set => spawner = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>Finds the first collider hit by a ray. Triggers are ignored.</summary>
        /// <param name="ray">The ray to cast, in world space.</param>
        /// <param name="hit">The surface point and normal that were found.</param>
        /// <param name="maxDistance">Length of the ray, in world units.</param>
        /// <param name="layerMask">The layers that can be hit. By default, every layer except Ignore Raycast.</param>
        /// <returns>True when a collider was hit.</returns>
        public static bool TryGetSurfacePoint(Ray ray, out RaycastHit hit, float maxDistance = DefaultMaxDistance, int layerMask = Physics.DefaultRaycastLayers)
        {
            return Physics.Raycast(ray, out hit, maxDistance, layerMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Finds the ground under a ray, as the placement tool and Area mode do: only the engine's
        /// <see cref="PrefabGenerationSettings.SurfaceLayers"/> count, and objects placed under the engine are skipped when
        /// <see cref="PrefabGenerationSettings.IgnorePlacedObjects"/> is set. Triggers are ignored.
        /// </summary>
        /// <param name="engine">The engine whose settings apply.</param>
        /// <param name="ray">The ray to cast, in world space.</param>
        /// <param name="hit">The surface point and normal that were found.</param>
        /// <param name="maxDistance">Length of the ray, in world units.</param>
        /// <param name="layerMask">Narrows the layers further: a layer must be in both this mask and the engine's Surface Layers.</param>
        /// <returns>True when a surface was found.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool TryGetSurfacePoint(LevelDesignerEngine engine, Ray ray, out RaycastHit hit, float maxDistance = DefaultMaxDistance, int layerMask = Physics.DefaultRaycastLayers)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            // The engine's Surface Layers narrow whatever mask the caller passes, so a water plane or a wall can be left out.
            layerMask &= engine.PrefabGeneration.SurfaceLayers.value;

            if (!engine.PrefabGeneration.IgnorePlacedObjects)
                return TryGetSurfacePoint(ray, out hit, maxDistance, layerMask);

            hit = default;
            var found = false;
            foreach (var candidate in Physics.RaycastAll(ray, maxDistance, layerMask, QueryTriggerInteraction.Ignore))
            {
                if (candidate.transform.IsChildOf(engine.transform))
                    continue;
                if (found && candidate.distance >= hit.distance)
                    continue;

                hit = candidate;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// Checks whether <see cref="Generate"/> has something to place with the engine's current palette and mode. It doesn't
        /// check any position, so filters and blocked areas can still reject one.
        /// </summary>
        /// <param name="engine">The engine to check.</param>
        /// <param name="problem">Why nothing can be placed, ready to show to a user; null when something can.</param>
        /// <returns>True when the palette has something to place.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool CanGenerate(LevelDesignerEngine engine, out string problem)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            var palette = engine.Palette;
            var settings = engine.PrefabGeneration;
            if (palette == null)
                problem = "Assign a prefab palette to place prefabs.";
            else if (settings.Mode == PlacementMode.Single && settings.SingleModePick == SingleModePick.SelectedEntry)
                problem = engine.SelectedEntry == null ? "Select a palette entry to place."
                    : !engine.SelectedEntry.IsPlaceable ? "The selected entry is disabled or has no prefab."
                    : null;
            else
                problem = palette.HasPickableEntries ? null : "The palette has no enabled entries with a prefab and a weight above 0.";

            return problem == null;
        }

        /// <summary>
        /// Places prefabs from the engine's palette at a surface point, following the engine's
        /// <see cref="PrefabGenerationSettings.Mode"/>: one instance, or an area around the point. It does what a click with the
        /// placement tool does.
        /// </summary>
        /// <remarks>
        /// One generation: it uses the engine's seed, or joins the open <see cref="LevelDesignerEngine.BeginGeneration"/> scope.
        /// In edit mode it is a single Undo step.
        /// </remarks>
        /// <param name="engine">The engine that supplies the palette, settings and seed, and parents the instances.</param>
        /// <param name="position">The surface point, in world space.</param>
        /// <param name="normal">The surface normal at that point.</param>
        /// <returns>The instances placed. Empty when the point is rejected by a filter or a blocked area.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The engine has no palette, or nothing in it can be placed.</exception>
        public static IReadOnlyList<GameObject> Generate(LevelDesignerEngine engine, Vector3 position, Vector3 normal)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            if (engine.PrefabGeneration.Mode == PlacementMode.Area)
                return PlaceInArea(engine, position, normal);

            var instance = Place(engine, position, normal);
            return instance != null ? new[] { instance } : Array.Empty<GameObject>();
        }

        /// <summary>
        /// Whether a single placement at a surface point would place anything. The entry Single mode places (or, for a weighted
        /// pick, at least one pickable entry) must accept the point's slope, height and tilt, and the point must be outside every
        /// blocked area. The placement tool uses it to show a red disc.
        /// </summary>
        /// <param name="engine">The engine whose palette, settings and blocked areas apply.</param>
        /// <param name="position">The surface point, in world space.</param>
        /// <param name="normal">The surface normal at that point.</param>
        /// <returns>True when something would be placed. False also when the engine has no palette.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool IsAllowedAt(LevelDesignerEngine engine, Vector3 position, Vector3 normal)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            var palette = engine.Palette;
            if (palette == null || engine.IsBlockedAt(position))
                return false;

            var settings = engine.PrefabGeneration;
            if (settings.SingleModePick == SingleModePick.WeightedRandom)
                return palette.Entries.Exists(entry => entry != null && entry.IsPickable && Accepts(engine, entry, position, normal));

            var selected = engine.SelectedEntry;
            return selected != null && selected.IsPlaceable && Accepts(engine, selected, position, normal);
        }

        /// <summary>
        /// Places one palette entry on a flat surface (normal pointing up). The same as
        /// <c>Place(engine, position, Vector3.up)</c>.
        /// </summary>
        /// <remarks>One generation: it uses the engine's seed, or joins an open generation scope. A single Undo step in edit mode.</remarks>
        /// <param name="engine">The engine that supplies the palette, settings and seed, and parents the instance.</param>
        /// <param name="position">Where to place it, in world space.</param>
        /// <returns>The instance, or null when a filter or a blocked area rejects the point, or when the entry placed a
        /// terrain tree (see <see cref="PaletteEntry.PlaceAsTerrainTree"/>).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The engine has no palette, or nothing in it can be placed.</exception>
        public static GameObject Place(LevelDesignerEngine engine, Vector3 position)
        {
            return Place(engine, position, Vector3.up);
        }

        /// <summary>
        /// Places one palette entry at a surface point: the engine's selected entry, or a weighted random one, depending on
        /// <see cref="PrefabGenerationSettings.SingleModePick"/>. A weighted pick only considers entries whose filters accept the
        /// point. The engine's mode doesn't matter.
        /// </summary>
        /// <remarks>
        /// One generation: it uses the engine's seed, or joins an open generation scope. A single Undo step in edit mode. A rejected
        /// point doesn't use the seed or record an Undo step.
        /// </remarks>
        /// <param name="engine">The engine that supplies the palette, settings and seed, and parents the instance.</param>
        /// <param name="position">The surface point, in world space.</param>
        /// <param name="normal">The surface normal at that point.</param>
        /// <returns>The instance, or null when a filter or a blocked area rejects the point, or when the entry placed a
        /// terrain tree (see <see cref="PaletteEntry.PlaceAsTerrainTree"/>).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The engine has no palette, or nothing in it can be placed.</exception>
        public static GameObject Place(LevelDesignerEngine engine, Vector3 position, Vector3 normal)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            var palette = RequirePalette(engine);
            if (engine.PrefabGeneration.SingleModePick == SingleModePick.WeightedRandom)
            {
                RequirePickable(palette);
                if (!IsAllowedAt(engine, position, normal))
                    return null;

                return InGeneration(engine, "Place Prefab", random => PlaceOne(engine,
                    palette.PickWeighted(random, entry => Accepts(engine, entry, position, normal)), position, normal, random));
            }

            var entry = engine.SelectedEntry ?? throw new InvalidOperationException("No palette entry selected to place.");
            return Place(engine, entry, position, normal);
        }

        /// <summary>
        /// Places a prefab at a surface point with the engine's alignment, rotation, scale and filters. No palette is needed.
        /// </summary>
        /// <remarks>
        /// One generation: it uses the engine's seed, or joins an open generation scope. A single Undo step in edit mode. A rejected
        /// point doesn't use the seed or record an Undo step.
        /// </remarks>
        /// <param name="engine">The engine that supplies the settings and seed, and parents the instance.</param>
        /// <param name="prefab">The prefab to place.</param>
        /// <param name="position">The surface point, in world space.</param>
        /// <param name="normal">The surface normal at that point.</param>
        /// <returns>The instance, or null when a filter or a blocked area rejects the point, or when the entry placed a
        /// terrain tree (see <see cref="PaletteEntry.PlaceAsTerrainTree"/>).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> or <paramref name="prefab"/> is null.</exception>
        public static GameObject Place(LevelDesignerEngine engine, GameObject prefab, Vector3 position, Vector3 normal)
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            // An entry without overrides applies exactly the engine's settings.
            return Place(engine, new PaletteEntry(prefab), position, normal);
        }

        /// <summary>
        /// Places a palette entry at a surface point, with the entry's overrides where set and the engine's settings otherwise. The
        /// entry doesn't have to belong to the engine's palette.
        /// </summary>
        /// <remarks>
        /// One generation: it uses the engine's seed, or joins an open generation scope. A single Undo step in edit mode. A rejected
        /// point doesn't use the seed or record an Undo step.
        /// </remarks>
        /// <param name="engine">The engine that supplies the settings and seed, and parents the instance.</param>
        /// <param name="entry">The entry to place. Its weight and count limits are ignored.</param>
        /// <param name="position">The surface point, in world space.</param>
        /// <param name="normal">The surface normal at that point.</param>
        /// <returns>The instance, or null when a filter or a blocked area rejects the point, or when the entry placed a
        /// terrain tree (see <see cref="PaletteEntry.PlaceAsTerrainTree"/>).</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> or <paramref name="entry"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The entry is disabled or has no prefab.</exception>
        public static GameObject Place(LevelDesignerEngine engine, PaletteEntry entry, Vector3 position, Vector3 normal)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            if (entry == null)
                throw new ArgumentNullException(nameof(entry));
            if (!entry.IsPlaceable)
                throw new InvalidOperationException("The palette entry is disabled or has no prefab.");
            // Checked before the generation starts, so a filtered point keeps the seed and records no Undo step.
            if (engine.IsBlockedAt(position) || !Accepts(engine, entry, position, normal))
                return null;

            return InGeneration(engine, $"Place {entry.Prefab.name}", random => PlaceOne(engine, entry, position, normal, random));
        }

        /// <summary>
        /// Scatters instances from the engine's palette within <see cref="PrefabGenerationSettings.AreaRadius"/> of a point, up to
        /// <see cref="PrefabGenerationSettings.Density"/>, using the engine's distribution, noise, filters and count limits. The
        /// engine's mode doesn't matter.
        /// </summary>
        /// <remarks>
        /// Each point is projected onto the ground along <paramref name="normal"/>. Points that miss every collider, that no entry
        /// accepts, or that fall in a blocked area or a noise clearing get no instance. One generation: it uses the engine's seed,
        /// or joins an open generation scope. A single Undo step in edit mode.
        /// </remarks>
        /// <param name="engine">The engine that supplies the palette, settings and seed, and parents the instances.</param>
        /// <param name="center">Center of the area, on or near the surface, in world space.</param>
        /// <param name="normal">Direction the area faces, usually the surface normal at the center.</param>
        /// <param name="layerMask">Narrows the layers that count as ground, together with the engine's Surface Layers.</param>
        /// <returns>The instances placed, possibly none. Terrain trees count toward Density but aren't in the list.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The engine has no palette, or no entry can be picked.</exception>
        public static IReadOnlyList<GameObject> PlaceInArea(LevelDesignerEngine engine, Vector3 center, Vector3 normal, int layerMask = Physics.DefaultRaycastLayers)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            var palette = RequirePalette(engine);
            RequirePickable(palette);

            return InGeneration(engine, $"Place {palette.name} in Area",
                random => Scatter(engine, center, normal, layerMask,
                    palette.Entries.FindAll(entry => entry != null && entry.IsPickable), accepts => palette.PickWeighted(random, accepts), random));
        }

        /// <summary>Scatters instances of one prefab over an area, with the engine's settings. No palette is needed.</summary>
        /// <remarks>
        /// Each point is projected onto the ground along <paramref name="normal"/>. Points that miss every collider, are filtered
        /// out, or fall in a blocked area or a noise clearing get no instance. One generation: it uses the engine's seed, or joins
        /// an open generation scope. A single Undo step in edit mode.
        /// </remarks>
        /// <param name="engine">The engine that supplies the settings and seed, and parents the instances.</param>
        /// <param name="prefab">The prefab to place.</param>
        /// <param name="center">Center of the area, on or near the surface, in world space.</param>
        /// <param name="normal">Direction the area faces, usually the surface normal at the center.</param>
        /// <param name="layerMask">Narrows the layers that count as ground, together with the engine's Surface Layers.</param>
        /// <returns>The instances placed, possibly none.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> or <paramref name="prefab"/> is null.</exception>
        public static IReadOnlyList<GameObject> PlaceInArea(LevelDesignerEngine engine, GameObject prefab, Vector3 center, Vector3 normal, int layerMask = Physics.DefaultRaycastLayers)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            var entry = new PaletteEntry(prefab);
            return InGeneration(engine, $"Place {prefab.name} in Area",
                random => Scatter(engine, center, normal, layerMask,
                    new[] { entry }, accepts => accepts(entry) ? entry : null, random));
        }

        // One generation: a single Undo step in edit mode (including a new seed), and one random
        // sequence started from the engine's seed, so the same seed and inputs give the same result.
        // Inside a LevelDesignerEngine.BeginGeneration scope, the call joins it instead: it continues the scope's
        // sequence and is part of the scope's Undo step.
        internal static T InGeneration<T>(LevelDesignerEngine engine, string undoName, Func<SeededRandom, T> generate)
        {
            var scope = engine.ActiveGeneration;
            if (scope != null)
                return generate(scope.Random);

            using (EditorBeginBatch?.Invoke(undoName))
                return generate(engine.StartGeneration());
        }

        // The entry's surface filters, plus what a terrain tree needs: a spot on the engine's terrain.
        private static bool Accepts(LevelDesignerEngine engine, PaletteEntry entry, Vector3 position, Vector3 normal) =>
            entry.AcceptsSurface(engine.PrefabGeneration, position, normal) && (!entry.PlaceAsTerrainTree || TerrainTrees.CanHost(engine, position));

        private static GameObject PlaceOne(LevelDesignerEngine engine, PaletteEntry entry, Vector3 position, Vector3 normal, SeededRandom random)
        {
            var trees = new TreeBatch(engine);
            var instance = PlaceEntry(engine, entry, position, normal, random, trees);
            trees.Write();
            return instance;
        }

        // Places one instance: a GameObject, returned, or a terrain tree added to the batch (null).
        private static GameObject PlaceEntry(LevelDesignerEngine engine, PaletteEntry entry, Vector3 position, Vector3 normal, SeededRandom random, TreeBatch trees)
        {
            var settings = engine.PrefabGeneration;
            var prefab = entry.Prefab;

            // Follow the ground up to the tilt limit; beyond it, the entry's (or the engine's) On Steeper Ground choice applies.
            var up = Vector3.up;
            if (entry.AlignsToSurface(settings))
            {
                entry.ResolveTilt(settings, out var maxTilt, out var fallback, out var fadeUntil);
                up = SurfaceTilt.Up(normal, maxTilt, fallback, fadeUntil);
            }

            var angle = entry.OverrideRotation
                ? RandomInRange(random, entry.MinRotation, entry.MaxRotation)
                : RandomInRange(random, settings.MinRotation, settings.MaxRotation);
            // Spin around world up first, then tilt onto the surface, so the spin ends up around the normal.
            var rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.AngleAxis(angle, Vector3.up) * prefab.transform.rotation;

            Vector3 scale;
            if (entry.OverrideScale && entry.ScalePerAxis)
            {
                scale.x = RandomInRange(random, entry.MinAxisScale.x, entry.MaxAxisScale.x);
                scale.y = RandomInRange(random, entry.MinAxisScale.y, entry.MaxAxisScale.y);
                scale.z = RandomInRange(random, entry.MinAxisScale.z, entry.MaxAxisScale.z);
            }
            else
            {
                scale = Vector3.one * (entry.OverrideScale
                    ? RandomInRange(random, entry.MinScale, entry.MaxScale)
                    : RandomInRange(random, settings.MinScale, settings.MaxScale));
            }

            // Straight down, so the instance stays over the point that passed the filters and the spacing.
            position += Vector3.down * ((entry.OverrideSink ? entry.Sink : settings.Sink) * scale.y);

            if (entry.PlaceAsTerrainTree)
            {
                trees.Add(prefab, position, angle, scale.x, scale.y);
                return null;
            }

            var instance = Spawn(engine, prefab, position, rotation);
            instance.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
            return instance;
        }

        private static IReadOnlyList<GameObject> Scatter(LevelDesignerEngine engine, Vector3 center, Vector3 normal, int layerMask, IReadOnlyList<PaletteEntry> candidates, Func<Predicate<PaletteEntry>, PaletteEntry> pick, SeededRandom random)
        {
            var settings = engine.PrefabGeneration;
            var axis = normal != Vector3.zero ? normal.normalized : Vector3.up;
            var toSurface = Quaternion.FromToRotation(Vector3.up, axis);
            // Start the rays above the area so slopes of up to 45 degrees within the radius are still found.
            var height = settings.AreaRadius + 1f;

            var placed = new List<GameObject>(settings.Density);
            var trees = new TreeBatch(engine);
            // Objects and terrain trees both count toward Density.
            int PlacedCount() => placed.Count + trees.Count;
            // Points dropped by the noise count toward Density, so clearings stay clear instead of being refilled.
            var droppedByNoise = 0;

            // Count limits add up across a generation scope, or apply to this call alone outside one.
            var counts = engine.ActiveGeneration?.EntryCounts ?? new Dictionary<PaletteEntry, int>();
            int CountOf(PaletteEntry entry) => counts.TryGetValue(entry, out var count) ? count : 0;
            bool UnderMax(PaletteEntry entry) => CountOf(entry) < entry.EffectiveMaxCount;

            bool TryHit(Vector2 point, out RaycastHit hit)
            {
                var origin = center + toSurface * new Vector3(point.x, 0f, point.y) + axis * height;
                // A point inside a blocked area is skipped like a miss, before any random number is drawn.
                return TryGetSurfacePoint(engine, new Ray(origin, -axis), out hit, height * 2f, layerMask) && !engine.IsBlockedAt(hit.point);
            }

            bool AcceptsHit(PaletteEntry candidate, RaycastHit hit) =>
                candidate.AcceptsSurface(settings, hit.point, hit.normal)
                && (!candidate.PlaceAsTerrainTree || TerrainTrees.IsOwnTerrain(engine, hit.collider));

            // Spaced Random keeps each point this far from the ones that already got an instance, measured across the disc.
            var spacedRandom = settings.Distribution == AreaDistribution.SpacedRandom;
            var taken = new List<Vector2>();
            bool TooClose(Vector2 point)
            {
                if (!spacedRandom)
                    return false;

                foreach (var other in taken)
                {
                    if ((point - other).sqrMagnitude < settings.MinDistance * settings.MinDistance)
                        return true;
                }

                return false;
            }

            // The points of the distributions that walk a list until Density is reached: Even Spacing's shuffled fill of the
            // whole disc (stopping the fill early would bunch the points around the first one), or plenty of random points
            // for Spaced Random to choose from.
            List<Vector2> FillPoints()
            {
                if (spacedRandom)
                {
                    var drawn = new List<Vector2>(settings.Density * SpacedAttempts);
                    for (var i = 0; i < settings.Density * SpacedAttempts; i++)
                        drawn.Add(random.InsideUnitCircle() * settings.AreaRadius);
                    return drawn;
                }

                var filled = PoissonDisc.SampleDisc(settings.AreaRadius, settings.MinDistance, random);
                PoissonDisc.Shuffle(filled, random);
                return filled;
            }

            void Add(PaletteEntry entry, RaycastHit hit, Vector2 point)
            {
                if (spacedRandom)
                    taken.Add(point);
                var instance = PlaceEntry(engine, entry, hit.point, hit.normal, random, trees);
                if (instance != null)
                    placed.Add(instance);
                if (entry.LimitCount)
                    counts[entry] = CountOf(entry) + 1;
            }

            // Picks among `eligible` entries the ones whose noise keeps the point; null when none does. One random value
            // per point is compared with each entry's noise (its own, or the engine's). The patterns are anchored in the
            // world and shifted by the generation's seed, so overlapping calls with the same seed (or in one generation
            // scope) agree on them.
            PaletteEntry PickKept(RaycastHit hit, Predicate<PaletteEntry> eligible)
            {
                var anyNoise = false;
                foreach (var candidate in candidates)
                    anyNoise |= eligible(candidate) && candidate.UsesNoise(settings);

                var roll = anyNoise ? random.NextFloat() : 0f;
                return pick(candidate => eligible(candidate) && roll < candidate.NoiseKeepChance(settings, hit.point, random.Seed));
            }

            void TryPlace(Vector2 point)
            {
                if (TooClose(point) || !TryHit(point, out var hit))
                    return;

                // No entry accepts this point's slope or height (or has room under its Max Count): skip it
                // (Even Spacing then tries the next point).
                bool Fits(PaletteEntry candidate) => UnderMax(candidate) && AcceptsHit(candidate, hit);
                var anyFits = false;
                foreach (var candidate in candidates)
                    anyFits |= Fits(candidate);
                if (!anyFits)
                    return;

                var entry = PickKept(hit, Fits);
                if (entry == null)
                {
                    // In a clearing for every entry that fits: dropped, and not replaced, so clearings stay clear.
                    droppedByNoise++;
                    return;
                }

                Add(entry, hit, point);
            }

            var outstanding = 0;
            foreach (var candidate in candidates)
                outstanding += Mathf.Max(0, candidate.EffectiveMinCount - CountOf(candidate));

            var hasLimits = false;
            foreach (var candidate in candidates)
                hasLimits |= candidate.LimitCount;

            if (!hasLimits)
            {
                // No count limits: the original sequence, so fixed-seed results stay the same as before limits existed.
                if (settings.Distribution != AreaDistribution.Random)
                {
                    // Points that miss every collider, or that every entry filters out, are replaced by the next ones;
                    // points dropped by the noise are not.
                    var spaced = FillPoints();
                    for (var i = 0; i < spaced.Count && PlacedCount() + droppedByNoise < settings.Density; i++)
                        TryPlace(spaced[i]);
                }
                else
                {
                    for (var i = 0; i < settings.Density; i++)
                        TryPlace(random.InsideUnitCircle() * settings.AreaRadius);
                }

                trees.Write();
                return placed;
            }

            // With count limits, the points are drawn first: the spaced distributions' list, or for Random, Density points plus
            // spares for the minimums (a few tries each).
            List<Vector2> points;
            if (settings.Distribution != AreaDistribution.Random)
            {
                points = FillPoints();
            }
            else
            {
                var total = settings.Density + MinCountAttempts * outstanding;
                points = new List<Vector2>(total);
                for (var i = 0; i < total; i++)
                    points.Add(random.InsideUnitCircle() * settings.AreaRadius);
            }

            // First, the minimums: walk the points and place entries still below their Min Count where they fit.
            // They count toward Density. Points that suit none of them are kept for the second pass.
            var remaining = new List<Vector2>(points.Count);
            foreach (var point in points)
            {
                if (outstanding == 0 || PlacedCount() >= settings.Density)
                {
                    remaining.Add(point);
                    continue;
                }

                if (TooClose(point) || !TryHit(point, out var hit))
                    continue;

                bool NeedsMore(PaletteEntry candidate) =>
                    CountOf(candidate) < candidate.EffectiveMinCount && UnderMax(candidate)
                    && AcceptsHit(candidate, hit);

                var entry = PickKept(hit, NeedsMore);
                if (entry == null)
                {
                    remaining.Add(point);
                    continue;
                }

                Add(entry, hit, point);
                outstanding--;
            }

            // Then the rest by weight, as without limits, skipping entries at their Max Count.
            if (settings.Distribution != AreaDistribution.Random)
            {
                for (var i = 0; i < remaining.Count && PlacedCount() + droppedByNoise < settings.Density; i++)
                    TryPlace(remaining[i]);
            }
            else
            {
                // Random mode makes one attempt per point: Density in all, the minimums included.
                var attempts = Mathf.Max(0, settings.Density - PlacedCount());
                for (var i = 0; i < attempts && i < remaining.Count; i++)
                    TryPlace(remaining[i]);
            }

            trees.Write();
            return placed;
        }

        // Spare random points drawn per missing minimum instance, so a minimum can still be met when some points miss.
        private const int MinCountAttempts = 30;

        // Random points drawn per instance asked for with Spaced Random.
        private const int SpacedAttempts = 100;

        private static PrefabPalette RequirePalette(LevelDesignerEngine engine)
        {
            return engine.Palette != null ? engine.Palette : throw new InvalidOperationException("The engine has no prefab palette assigned.");
        }

        private static void RequirePickable(PrefabPalette palette)
        {
            if (!palette.HasPickableEntries)
                throw new InvalidOperationException($"Palette '{palette.name}' has no enabled entries with a prefab and a weight above 0.");
        }

        // A fixed value (min == max) doesn't consume a random number, so it doesn't shift later random picks.
        private static float RandomInRange(SeededRandom random, float min, float max)
        {
            return Mathf.Approximately(min, max) ? min : random.Range(min, max);
        }

        /// <summary>
        /// Destroys every object placed under the engine, that is, all of its children, and removes the terrain trees it
        /// placed (see <see cref="TerrainTrees.Clear"/>).
        /// </summary>
        /// <remarks>
        /// Not a generation: the seed isn't used. In edit mode it is a single Undo step (part of the scope's step inside a
        /// generation scope). In play mode the objects are destroyed at the end of the frame.
        /// </remarks>
        /// <param name="engine">The engine to clear.</param>
        /// <returns>The number of objects destroyed plus terrain trees removed.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static int ClearPlaced(LevelDesignerEngine engine)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            // Collect first: destroying while iterating the hierarchy would skip children.
            var children = new List<GameObject>(engine.transform.childCount);
            foreach (Transform child in engine.transform)
                children.Add(child.gameObject);

            // Inside a generation scope, the clear is part of the scope's Undo step.
            int treesRemoved;
            using (engine.ActiveGeneration == null ? EditorBeginBatch?.Invoke($"Clear {engine.name}") : null)
            {
                foreach (var child in children)
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(child);
                    else if (EditorDestroy != null)
                        EditorDestroy(child);
                    else
                        UnityEngine.Object.DestroyImmediate(child);
                }

                treesRemoved = TerrainTrees.Clear(engine);
            }

            return children.Count + treesRemoved;
        }

        /// <summary>
        /// Creates an instance under the engine exactly as given, through <see cref="Spawner"/>. No settings, filters, blocked
        /// areas or seed apply.
        /// </summary>
        /// <param name="engine">The engine that parents the instance.</param>
        /// <param name="prefab">The prefab to instantiate.</param>
        /// <param name="position">Position in world space.</param>
        /// <param name="rotation">Rotation in world space.</param>
        /// <returns>The instance.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> or <paramref name="prefab"/> is null.</exception>
        public static GameObject Spawn(LevelDesignerEngine engine, GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            return spawner.Spawn(prefab, position, rotation, engine.transform);
        }
    }
}
