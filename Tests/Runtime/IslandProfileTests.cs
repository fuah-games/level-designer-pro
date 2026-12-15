using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class IslandProfileTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(1000f, 100f, 1000f);
        private const float SeaLevel = 0.15f;

        private static float[,] Flat(float height)
        {
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = height;
            return heights;
        }

        private static HeightContext Context() => new HeightContext(Resolution, Size, SeaLevel);

        // The cell's position across the terrain, -1 to 1.
        private static float Normalized(int index) => index / (Resolution - 1f) * 2f - 1f;

        [Test]
        public void TheDefaultProfile_IsADome_SoOldProfilesKeepTheirLook()
        {
            Assert.That(new IslandMaskLayer().Profile, Is.EqualTo(IslandProfile.Dome));
            Assert.That(new ArchipelagoMaskLayer().Profile, Is.EqualTo(IslandProfile.Dome));

            // A layer saved before the profile existed has none of its fields, and loads as a dome too.
            var archipelago = JsonUtility.FromJson<ArchipelagoMaskLayer>("{\"count\":3}");
            var island = JsonUtility.FromJson<IslandMaskLayer>("{\"radius\":0.5}");
            Assert.That(archipelago.Profile, Is.EqualTo(IslandProfile.Dome));
            Assert.That(island.Profile, Is.EqualTo(IslandProfile.Dome));
        }

        [Test]
        public void ADome_IgnoresTheConeCurve()
        {
            var a = new ArchipelagoMaskLayer { Count = 3, ConeCurve = 0.5f };
            var b = new ArchipelagoMaskLayer { Count = 3, ConeCurve = 3f };
            var heightsA = Flat(0.7f);
            var heightsB = Flat(0.7f);
            a.Apply(heightsA, Context(), new SeededRandom(8));
            b.Apply(heightsB, Context(), new SeededRandom(8));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heightsB[y, x], Is.EqualTo(heightsA[y, x]));
        }

        [Test]
        public void ConeCurve_IsClamped()
        {
            var layer = new ArchipelagoMaskLayer { ConeCurve = 100f };
            Assert.That(layer.ConeCurve, Is.EqualTo(4f));
            layer.ConeCurve = 0f;
            Assert.That(layer.ConeCurve, Is.EqualTo(0.3f));
        }

        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(0.5f)]
        public void AConeIslandMask_RisesInOneSlopeFromTheCoastToTheMiddle(float curve)
        {
            var layer = new IslandMaskLayer { Profile = IslandProfile.Cone, ConeCurve = curve, Radius = 0.5f, CoastNoise = 0f };
            var heights = Flat(0.8f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            var middle = Resolution / 2;
            for (var x = 0; x < Resolution; x++)
            {
                var distance = Mathf.Abs(Normalized(x));
                var expected = 0.8f * Mathf.Pow(Mathf.Clamp01(1f - distance / 0.5f), curve);
                Assert.That(heights[middle, x], Is.EqualTo(expected).Within(1e-4f), $"column {x}");
            }
        }

        [Test]
        public void AConeIslandMask_NeverRisesGoingOutward()
        {
            var layer = new IslandMaskLayer { Profile = IslandProfile.Cone, ConeCurve = 1.5f, Radius = 0.7f, CoastNoise = 0f };
            var heights = Flat(0.9f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            var middle = Resolution / 2;
            for (var x = middle; x < Resolution - 1; x++)
                Assert.That(heights[middle, x + 1], Is.LessThanOrEqualTo(heights[middle, x] + 1e-6f), $"column {x}");
        }

        [Test]
        public void ASquareCone_IsAPyramid()
        {
            var layer = new IslandMaskLayer { Shape = IslandShape.Square, Profile = IslandProfile.Cone, ConeCurve = 1f, Radius = 0.5f, CoastNoise = 0f };
            var heights = Flat(0.8f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            // A corner of the pyramid's base is as far out as the middle of its side: both are at the same distance.
            var middle = Resolution / 2;
            var side = middle + Mathf.RoundToInt(0.25f * (Resolution - 1) / 2f);
            Assert.That(heights[side, side], Is.EqualTo(heights[middle, side]).Within(1e-4f));
        }

        [Test]
        public void AConeIslandMask_WithNoStrength_ChangesNothing()
        {
            var layer = new IslandMaskLayer { Profile = IslandProfile.Cone, Strength = 0f };
            var heights = Flat(0.8f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heights[y, x], Is.EqualTo(0.8f).Within(1e-6f));
        }

        [Test]
        public void TheCone_IgnoresTheFalloff()
        {
            var steep = new IslandMaskLayer { Profile = IslandProfile.Cone, Radius = 0.6f, Falloff = 0.02f };
            var wide = new IslandMaskLayer { Profile = IslandProfile.Cone, Radius = 0.6f, Falloff = 0.9f };
            var a = Flat(0.8f);
            var b = Flat(0.8f);
            steep.Apply(a, Context(), new SeededRandom(2));
            wide.Apply(b, Context(), new SeededRandom(2));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(b[y, x], Is.EqualTo(a[y, x]));
        }

        [TestCase(1f)]
        [TestCase(1.8f)]
        public void ConeIslands_PeakAtTheirMiddle_AndFollowTheCurveToTheCoast(float curve)
        {
            // One island on flat ground. The layer scales it so its highest grid cell lands on the peak (no cell is exactly
            // at the middle), so every cell inside is the peak times its share of the best cell's share of the cone.
            var layer = new ArchipelagoMaskLayer
            {
                Count = 1, MinRadius = 0.3f, MaxRadius = 0.3f, MinHeight = 0.7f, MaxHeight = 0.7f,
                Profile = IslandProfile.Cone, ConeCurve = curve, CoastNoise = 0f,
            };
            var heights = Flat(0.9f);
            layer.Apply(heights, Context(), new SeededRandom(3));

            Assert.That(layer.LastIslands.Count, Is.EqualTo(1));
            var island = layer.LastIslands[0];
            float Cone(int y, int x)
            {
                var distance = Vector2.Distance(new Vector2(Normalized(x), Normalized(y)), island.Center);
                return Mathf.Pow(Mathf.Clamp01(1f - distance / island.Radius), curve);
            }

            var best = 0f;
            var highest = 0f;
            var covered = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                best = Mathf.Max(best, Cone(y, x));
                highest = Mathf.Max(highest, heights[y, x]);
                if (Cone(y, x) > 0f)
                    covered++;
            }

            Assert.That(highest, Is.EqualTo(island.Peak).Within(1e-4f), "the highest point is the island's peak");
            Assert.That(covered, Is.GreaterThan(500), "the island covers a good part of the grid");
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heights[y, x], Is.EqualTo(island.Peak * Cone(y, x) / best).Within(1e-4f), $"[{y}, {x}]");
        }

        [Test]
        public void ConeIslands_StillNeverMerge()
        {
            for (var seed = 1; seed <= 6; seed++)
            {
                var layer = new ArchipelagoMaskLayer
                {
                    Count = 20, MinRadius = 0.06f, MaxRadius = 0.15f, MinSpacing = 0.06f,
                    MinHeight = 0.6f, MaxHeight = 0.9f, Profile = IslandProfile.Cone, CoastNoise = 1f, CoastScale = 300f,
                };
                var heights = Flat(0.9f);
                layer.Apply(heights, Context(), new SeededRandom(seed));

                Assert.That(layer.LastIslands.Count, Is.GreaterThan(1), $"seed {seed}");
                foreach (var island in layer.LastIslands)
                {
                    var x = Mathf.RoundToInt((island.Center.x * 0.5f + 0.5f) * (Resolution - 1));
                    var y = Mathf.RoundToInt((island.Center.y * 0.5f + 0.5f) * (Resolution - 1));
                    Assert.That(heights[y, x], Is.GreaterThan(SeaLevel), $"seed {seed}: the peak is above the sea");
                }
            }
        }
    }
}
