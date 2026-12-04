using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class TerraceTests
    {
        private TerrainProfile profile;
        private TerraceLayer terrace;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            terrace = profile.Add<TerraceLayer>();
            terrace.StepHeight = 0.2f;
            terrace.BaseHeight = 0.3f;
            terrace.Sharpness = 1f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        // A ramp from 0 to 1 across the columns.
        private float[,] Cut(int size = 101)
        {
            var heights = new float[size, size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                heights[y, x] = x / (size - 1f);
            terrace.Apply(heights, new HeightContext(size, new Vector3(100f, 30f, 100f), 0.3f), new SeededRandom(1));
            return heights;
        }

        [Test]
        public void GroundBelowTheBase_StaysAsItIs()
        {
            var heights = Cut();

            for (var x = 0; x <= 30; x++)
                Assert.That(heights[0, x], Is.EqualTo(x / 100f).Within(1e-5f));
        }

        [Test]
        public void FullSharpness_LeavesLedgesAStepApart()
        {
            var heights = Cut();

            // Just past a ledge and just before the next wall: flat. Past the wall: on the ledge above.
            Assert.That(heights[0, 33], Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(heights[0, 38], Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(heights[0, 42], Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(heights[0, 58], Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(heights[0, 62], Is.EqualTo(0.7f).Within(1e-4f));
        }

        [Test]
        public void NoSharpness_OrNoStrength_ChangesNothing()
        {
            terrace.Sharpness = 0f;
            var soft = Cut();
            terrace.Sharpness = 1f;
            terrace.Strength = 0f;
            var off = Cut();

            for (var x = 0; x <= 100; x++)
            {
                Assert.That(soft[0, x], Is.EqualTo(x / 100f).Within(1e-5f));
                Assert.That(off[0, x], Is.EqualTo(x / 100f).Within(1e-5f));
            }
        }

        [Test]
        public void TheGroundNeverFalls_AndMovesLessThanHalfAStep()
        {
            terrace.Sharpness = 0.6f;

            var heights = Cut();

            for (var x = 1; x <= 100; x++)
            {
                Assert.That(heights[0, x], Is.GreaterThanOrEqualTo(heights[0, x - 1] - 1e-5f));
                Assert.That(Mathf.Abs(heights[0, x] - x / 100f), Is.LessThanOrEqualTo(0.1f + 1e-5f));
            }
        }

        [Test]
        public void WithNoGroundAbove_ItWarns()
        {
            Assert.That(terrace.GetWarning(profile.Layers, 0), Does.Contain("nothing to cut"));

            profile.Layers.Insert(0, new NoiseLayer());

            Assert.That(terrace.GetWarning(profile.Layers, 1), Is.Null);
        }
    }
}
