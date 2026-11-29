using NUnit.Framework;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class LevelDesignerProTests
    {
        [Test]
        public void Version_IsSet()
        {
            Assert.That(LevelDesignerPro.Version, Is.Not.Empty);
        }
    }
}
