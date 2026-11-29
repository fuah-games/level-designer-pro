using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class TiltLimitTests
    {
        private LevelDesignerEngine engine;
        private GameObject cube;
        private GameObject sphere;
        private PrefabPalette palette;
        private readonly List<GameObject> grounds = new List<GameObject>();

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        // The "palm": the cube, selected by default.
        private PaletteEntry Palm => palette.Entries[0];
        private PaletteEntry Rock => palette.Entries[1];

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(5);

            // Kept far away so they never interfere with surface raycasts.
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, -1000f, 0f);
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(cube, sphere);
            engine.Palette = palette;

            Settings.AlignToSurfaceNormal = true;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(cube);
            Object.DestroyImmediate(sphere);
            Object.DestroyImmediate(palette);
            foreach (var ground in grounds)
                Object.DestroyImmediate(ground);
            grounds.Clear();
        }

        private static Vector3 Tilted(float degrees) => Quaternion.Euler(0f, 0f, degrees) * Vector3.up;

        // How far the instance leans away from world up, in degrees.
        private static float Lean(GameObject instance) => Vector3.Angle(Vector3.up, instance.transform.up);

        // The lean of the engine's selected entry on a surface `slope` degrees from flat, or null when nothing is placed.
        private float? LeanOn(float slope)
        {
            var placed = ObjectPlacement.Place(engine, Vector3.zero, Tilted(slope));
            if (placed == null)
                return null;

            var lean = Lean(placed);
            Object.DestroyImmediate(placed);
            return lean;
        }

        private void CreateGround(float slope)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.rotation = Quaternion.Euler(0f, 0f, slope);
            ground.transform.position = ground.transform.rotation * new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            grounds.Add(ground);
            Physics.SyncTransforms();
        }

        private static bool IsSphere(GameObject instance) => instance.GetComponent<MeshFilter>().sharedMesh.name == "Sphere";

        [Test]
        public void Defaults_KeepTheOldBehaviour()
        {
            Assert.That(Settings.TiltFallback, Is.EqualTo(TiltFallback.LeanToLimit));
            Assert.That(Settings.FadeUntil, Is.EqualTo(45f));
            Assert.That(Palm.OverrideTilt, Is.False);
            Assert.That(Palm.MaxTilt, Is.EqualTo(30f));
            Assert.That(Palm.TiltFallback, Is.EqualTo(TiltFallback.LeanToLimit));
        }

        [Test]
        public void LeanToLimit_FollowsTheGroundUpToTheLimit_ThenLeansThatMuchAndNoMore()
        {
            Settings.MaxTilt = 25f;
            Settings.TiltFallback = TiltFallback.LeanToLimit;

            Assert.That(LeanOn(20f), Is.EqualTo(20f).Within(0.01f), "within the limit it follows the ground");
            Assert.That(LeanOn(40f), Is.EqualTo(25f).Within(0.01f), "beyond it, it leans the limit");
            Assert.That(LeanOn(80f), Is.EqualTo(25f).Within(0.01f));
        }

        [Test]
        public void StandUpright_FollowsTheGroundUpToTheLimit_ThenStandsStraight()
        {
            Settings.MaxTilt = 25f;
            Settings.TiltFallback = TiltFallback.StandUpright;

            Assert.That(LeanOn(20f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(LeanOn(25f), Is.EqualTo(25f).Within(0.01f), "exactly at the limit still follows");
            Assert.That(LeanOn(26f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(LeanOn(70f), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void FadeToUpright_EasesFromTheLimitDownToUpright_WithoutAJump()
        {
            Settings.MaxTilt = 20f;
            Settings.TiltFallback = TiltFallback.FadeToUpright;
            Settings.FadeUntil = 50f;

            Assert.That(LeanOn(20f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(LeanOn(20.5f), Is.EqualTo(20f).Within(0.5f), "just past the limit it is still almost fully leaning: no jump");
            Assert.That(LeanOn(50f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(LeanOn(75f), Is.EqualTo(0f).Within(0.01f));

            var previous = 20.01f;
            for (var slope = 20f; slope <= 50f; slope += 2.5f)
            {
                var lean = LeanOn(slope).Value;
                Assert.That(lean, Is.LessThanOrEqualTo(previous), $"the lean never grows as the ground gets steeper (slope {slope})");
                previous = lean;
            }

            var middle = LeanOn(35f).Value;
            Assert.That(middle, Is.GreaterThan(1f).And.LessThan(19f), "halfway it leans something in between");
        }

        [Test]
        public void FadeToUpright_WithFadeUntilNotAboveTheLimit_SwitchesToUprightAtOnce()
        {
            Settings.MaxTilt = 30f;
            Settings.TiltFallback = TiltFallback.FadeToUpright;
            Settings.FadeUntil = 30f;

            Assert.That(LeanOn(30f), Is.EqualTo(30f).Within(0.01f));
            Assert.That(LeanOn(31f), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void DontPlace_SkipsSurfacesBeyondTheLimit_AndKeepsTheSeed()
        {
            Settings.MaxTilt = 25f;
            Settings.TiltFallback = TiltFallback.DontPlace;
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = 99;

            Assert.That(ObjectPlacement.IsAllowedAt(engine, Vector3.zero, Tilted(40f)), Is.False);
            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Tilted(40f)), Is.Null);
            Assert.That(engine.transform.childCount, Is.EqualTo(0), "nothing was placed");
            Assert.That(engine.Randomness.Seed, Is.EqualTo(99), "the seed is kept when nothing is placed");

            Assert.That(ObjectPlacement.IsAllowedAt(engine, Vector3.zero, Tilted(20f)), Is.True);
            Assert.That(LeanOn(20f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(LeanOn(25f), Is.Not.Null, "exactly at the limit is accepted");
        }

        [Test]
        public void TheLimitOnlyMattersWhileFollowingTheGround()
        {
            Settings.MaxTilt = 25f;
            Settings.TiltFallback = TiltFallback.DontPlace;

            Settings.AlignToSurfaceNormal = false;
            Assert.That(LeanOn(60f), Is.EqualTo(0f).Within(0.01f), "not following the ground: never rejected, stays upright");

            Settings.AlignToSurfaceNormal = true;
            Palm.Alignment = EntryAlignment.KeepUpright;
            Assert.That(LeanOn(60f), Is.EqualTo(0f).Within(0.01f), "a Keep Upright entry ignores the tilt limit");
        }

        [Test]
        public void EntryOverride_GivesPalmsTheirOwnLimit_WhileOtherEntriesKeepTheEngines()
        {
            Settings.MaxTilt = 90f;
            Settings.TiltFallback = TiltFallback.LeanToLimit;

            Palm.Alignment = EntryAlignment.AlignToSurfaceNormal;
            Palm.OverrideTilt = true;
            Palm.MaxTilt = 25f;
            Palm.TiltFallback = TiltFallback.StandUpright;

            Assert.That(LeanOn(20f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(LeanOn(40f), Is.EqualTo(0f).Within(0.01f), "the palm stands upright on steeper ground");

            engine.SelectedEntryIndex = 1; // the rock keeps the engine's limit (90: always follows)
            Assert.That(LeanOn(40f), Is.EqualTo(40f).Within(0.01f));
        }

        [Test]
        public void WithoutOverrideTilt_TheEntryUsesTheEnginesLimit_EvenIfItsOwnValuesAreSet()
        {
            Settings.MaxTilt = 10f;
            Settings.TiltFallback = TiltFallback.LeanToLimit;
            Palm.MaxTilt = 60f;
            Palm.TiltFallback = TiltFallback.StandUpright;
            Palm.OverrideTilt = false;

            Assert.That(LeanOn(40f), Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void EntryDontPlace_LetsAnotherEntryTakeTheSpot_InSingleMode()
        {
            Palm.Alignment = EntryAlignment.AlignToSurfaceNormal;
            Palm.OverrideTilt = true;
            Palm.MaxTilt = 25f;
            Palm.TiltFallback = TiltFallback.DontPlace;
            Settings.SingleModePick = SingleModePick.WeightedRandom;

            var steep = new List<GameObject>();
            for (var i = 0; i < 12; i++)
            {
                var placed = ObjectPlacement.Place(engine, Vector3.zero, Tilted(40f));
                Assert.That(placed, Is.Not.Null, "the rock still accepts the spot");
                steep.Add(placed);
            }

            Assert.That(steep.All(IsSphere), Is.True, "only the rock can be placed on steep ground");

            var flat = Enumerable.Range(0, 30).Select(_ => ObjectPlacement.Place(engine, Vector3.zero, Vector3.up)).ToList();
            Assert.That(flat.Any(p => !IsSphere(p)), Is.True, "on flat ground the palm is placed too");
        }

        [Test]
        public void EntryDontPlace_AreaMode_PutsOnlyTheOtherEntryOnSteepGround()
        {
            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 3f;
            Settings.Density = 20;
            Palm.Alignment = EntryAlignment.AlignToSurfaceNormal;
            Palm.OverrideTilt = true;
            Palm.MaxTilt = 25f;
            Palm.TiltFallback = TiltFallback.DontPlace;

            CreateGround(40f);
            var steep = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(steep.Count, Is.GreaterThan(0));
            Assert.That(steep.All(IsSphere), Is.True, "no palm on 40 degree ground");

            ObjectPlacement.ClearPlaced(engine);
            Object.DestroyImmediate(grounds[0]);
            grounds.Clear();
            CreateGround(10f);
            var gentle = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(gentle.Any(p => !IsSphere(p)), Is.True, "palms are placed on 10 degree ground");
        }

        [Test]
        public void EntryDontPlace_WhenNoEntryAccepts_NothingIsPlaced()
        {
            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 3f;
            Settings.Density = 10;
            Settings.MaxTilt = 25f;
            Settings.TiltFallback = TiltFallback.DontPlace;

            CreateGround(40f);

            Assert.That(ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up), Is.Empty);
        }

        [Test]
        public void TheNewSettings_ClampTheirValues()
        {
            Settings.FadeUntil = 200f;
            Assert.That(Settings.FadeUntil, Is.EqualTo(90f));
            Settings.FadeUntil = -5f;
            Assert.That(Settings.FadeUntil, Is.EqualTo(0f));

            Palm.MaxTilt = 500f;
            Assert.That(Palm.MaxTilt, Is.EqualTo(90f));
            Palm.FadeUntil = -1f;
            Assert.That(Palm.FadeUntil, Is.EqualTo(0f));
        }

        [Test]
        public void TiltChoices_DontConsumeRandomNumbers_SoTheSameSeedGivesTheSamePositions()
        {
            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 3f;
            Settings.Density = 15;
            Settings.MinRotation = -180f;
            Settings.MaxRotation = 180f;
            CreateGround(10f);

            Vector3[] Positions() => ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).Select(p => p.transform.position).ToArray();

            Settings.TiltFallback = TiltFallback.LeanToLimit;
            var lean = Positions();
            ObjectPlacement.ClearPlaced(engine);
            Settings.TiltFallback = TiltFallback.FadeToUpright;
            var fade = Positions();

            Assert.That(fade, Is.EqualTo(lean));
        }
    }
}
