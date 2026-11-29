using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class GradientNoiseTests
    {
        [Test]
        public void Values_StayInRange()
        {
            var noise = new GradientNoise(new SeededRandom(1));
            for (var i = 0; i < 2000; i++)
            {
                var x = i * 0.37f;
                var y = i * 0.11f;
                Assert.That(noise.Sample(x, y), Is.InRange(0f, 1f));
                Assert.That(noise.Fbm(x, y, 5, 0.5f, 2f), Is.InRange(0f, 1f));
                Assert.That(noise.Ridged(x, y, 5, 0.5f, 2f, 2f), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void SameSeed_GivesSameNoise_AndDifferentSeedDiffers()
        {
            var a = new GradientNoise(new SeededRandom(7));
            var b = new GradientNoise(new SeededRandom(7));
            var c = new GradientNoise(new SeededRandom(8));

            var different = false;
            for (var i = 0; i < 100; i++)
            {
                var x = i * 0.73f + 0.2f;
                var y = i * 0.41f + 0.6f;
                Assert.That(a.Fbm(x, y, 4, 0.5f, 2f), Is.EqualTo(b.Fbm(x, y, 4, 0.5f, 2f)));
                different |= a.Sample(x, y) != c.Sample(x, y);
            }

            Assert.That(different, Is.True);
        }

        [Test]
        public void Noise_IsContinuous()
        {
            var noise = new GradientNoise(new SeededRandom(3));
            for (var i = 0; i < 500; i++)
            {
                var x = i * 0.5f;
                Assert.That(noise.Sample(x + 0.001f, 1.3f), Is.EqualTo(noise.Sample(x, 1.3f)).Within(0.02f));
            }
        }
    }
}
