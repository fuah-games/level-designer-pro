using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class SeedTests
    {
        private const float Tolerance = 1e-4f;

        private LevelDesignerEngine engine;
        private GameObject prefabA;
        private GameObject prefabB;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private RandomSettings Randomness => engine.Randomness;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();

            // Kept far away so they never interfere with surface raycasts.
            prefabA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefabA.transform.position = new Vector3(0f, -1000f, 0f);
            prefabB = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            prefabB.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(prefabA, prefabB);
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.Density = 20;
            Settings.MinRotation = -180f;
            Settings.MaxRotation = 180f;
            Settings.MinScale = 0.5f;
            Settings.MaxScale = 2f;

            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(prefabA);
            Object.DestroyImmediate(prefabB);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
        }

        // What makes two generations identical: which prefab, where, and how each instance is turned and scaled.
        private static List<string> Describe(IEnumerable<GameObject> placed)
        {
            return placed.Select(instance =>
            {
                var t = instance.transform;
                return $"{instance.GetComponent<MeshFilter>().sharedMesh.name} {t.position:F4} {t.rotation.eulerAngles:F3} {t.localScale.x:F4}";
            }).ToList();
        }

        [Test]
        public void SeededRandom_SameSeedGivesSameSequence()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            var c = new SeededRandom(43);

            var first = Enumerable.Range(0, 10).Select(_ => a.NextUInt()).ToList();
            Assert.That(Enumerable.Range(0, 10).Select(_ => b.NextUInt()).ToList(), Is.EqualTo(first));
            Assert.That(Enumerable.Range(0, 10).Select(_ => c.NextUInt()).ToList(), Is.Not.EqualTo(first));
        }

        [Test]
        public void SeededRandom_ValuesStayInRange()
        {
            var random = new SeededRandom(7);

            for (var i = 0; i < 1000; i++)
            {
                Assert.That(random.NextFloat(), Is.InRange(0f, 1f - float.Epsilon));
                Assert.That(random.Range(-3f, 5f), Is.InRange(-3f, 5f));
                Assert.That(random.InsideUnitCircle().magnitude, Is.LessThanOrEqualTo(1f + Tolerance));
            }
        }

        [Test]
        public void FixedSeed_RepeatsTheSameGeneration()
        {
            Randomness.SetFixedSeed(1234);

            var first = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));
            var second = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));

            Assert.That(first, Has.Count.EqualTo(20));
            Assert.That(second, Is.EqualTo(first));
            Assert.That(Randomness.Seed, Is.EqualTo(1234));
        }

        [Test]
        public void FixedSeed_DifferentSeedsGiveDifferentGenerations()
        {
            Randomness.SetFixedSeed(1);
            var first = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));

            Randomness.Seed = 2;
            var second = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));

            Assert.That(second, Is.Not.EqualTo(first));
        }

        [Test]
        public void UnfixedSeed_PicksNewSeedThatCanBeRepeated()
        {
            // New seeds are never negative, so this one is always replaced.
            Randomness.UseFixedSeed = false;
            Randomness.Seed = -1;

            var original = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));
            var usedSeed = Randomness.Seed;
            Assert.That(usedSeed, Is.Not.EqualTo(-1));

            Randomness.UseFixedSeed = true;
            var repeated = Describe(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));

            Assert.That(repeated, Is.EqualTo(original));
            Assert.That(Randomness.Seed, Is.EqualTo(usedSeed));
        }

        [Test]
        public void FixedSeed_AppliesToSingleWeightedPicks()
        {
            Settings.Mode = PlacementMode.Single;
            Settings.SingleModePick = SingleModePick.WeightedRandom;
            Randomness.SetFixedSeed(99);

            var first = Describe(new[] { ObjectPlacement.Place(engine, Vector3.zero) });
            var second = Describe(new[] { ObjectPlacement.Place(engine, Vector3.zero) });

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void FailedGeneration_KeepsTheSeed()
        {
            Randomness.UseFixedSeed = false;
            Randomness.Seed = -1;
            engine.Palette = null;

            Assert.Throws<System.InvalidOperationException>(() => ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));
            Assert.That(Randomness.Seed, Is.EqualTo(-1));
        }

        // A small "level": two spawns at the same center, plus a center picked by the script itself.
        private List<string> BuildLevel(out int seed)
        {
            using (var generation = engine.BeginGeneration())
            {
                var trees = ObjectPlacement.PlaceInArea(engine, prefabA, Vector3.zero, Vector3.up);
                var rocks = ObjectPlacement.PlaceInArea(engine, prefabB, Vector3.zero, Vector3.up);
                var point = generation.Random.InsideUnitCircle() * 20f;
                var extra = ObjectPlacement.Place(engine, prefabA, new Vector3(point.x, 0f, point.y), Vector3.up);

                seed = generation.Seed;
                return Describe(trees.Concat(rocks).Append(extra));
            }
        }

        [Test]
        public void Scope_SpawnsContinueTheSequenceInsteadOfRepeating()
        {
            Randomness.SetFixedSeed(1234);

            List<Vector3> trees, rocks;
            using (engine.BeginGeneration())
            {
                trees = ObjectPlacement.PlaceInArea(engine, prefabA, Vector3.zero, Vector3.up).Select(t => t.transform.position).ToList();
                rocks = ObjectPlacement.PlaceInArea(engine, prefabB, Vector3.zero, Vector3.up).Select(t => t.transform.position).ToList();
            }

            Assert.That(rocks, Is.Not.EqualTo(trees));
        }

        [Test]
        public void Scope_FixedSeedRebuildsTheWholeLevel()
        {
            Randomness.SetFixedSeed(1234);

            var first = BuildLevel(out var firstSeed);
            var second = BuildLevel(out var secondSeed);

            Assert.That(first, Has.Count.EqualTo(41));
            Assert.That(second, Is.EqualTo(first));
            Assert.That(firstSeed, Is.EqualTo(1234));
            Assert.That(secondSeed, Is.EqualTo(1234));
        }

        [Test]
        public void Scope_UnfixedSeedPicksOneSeedForTheWholeLevel()
        {
            Randomness.UseFixedSeed = false;
            Randomness.Seed = -1;

            var original = BuildLevel(out var seed);
            Assert.That(seed, Is.Not.EqualTo(-1));
            Assert.That(Randomness.Seed, Is.EqualTo(seed));

            Randomness.SetFixedSeed(seed);
            Assert.That(BuildLevel(out _), Is.EqualTo(original));
        }

        [Test]
        public void Scope_NestedScopeJoinsTheOuterOne()
        {
            Randomness.SetFixedSeed(7);

            using (var outer = engine.BeginGeneration())
            {
                using (var inner = engine.BeginGeneration())
                    Assert.That(inner.Random, Is.SameAs(outer.Random));

                // Disposing the inner scope doesn't end the outer one.
                Assert.That(engine.ActiveGeneration, Is.SameAs(outer));
            }

            Assert.That(engine.ActiveGeneration, Is.Null);
        }

        [Test]
        public void AfterScope_CallsRestartFromTheSeedAgain()
        {
            Randomness.SetFixedSeed(1234);
            using (engine.BeginGeneration())
                ObjectPlacement.PlaceInArea(engine, prefabA, Vector3.zero, Vector3.up);

            var first = Describe(ObjectPlacement.PlaceInArea(engine, prefabA, Vector3.zero, Vector3.up));
            var second = Describe(ObjectPlacement.PlaceInArea(engine, prefabA, Vector3.zero, Vector3.up));

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void PickWeighted_WithSeededRandomIsRepeatable()
        {
            var first = Enumerable.Range(0, 20).Select(_ => palette.PickWeighted(new SeededRandom(5)).Prefab).ToList();

            Assert.That(first.Distinct().Count(), Is.EqualTo(1));
            var sequence = new SeededRandom(5);
            var again = new SeededRandom(5);
            for (var i = 0; i < 20; i++)
                Assert.That(palette.PickWeighted(sequence), Is.SameAs(palette.PickWeighted(again)));
        }
    }
}
