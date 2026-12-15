using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class RiverSurfaceObjectTests
    {
        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private TerrainProfile profile;
        private RiverLayer rivers;
        private Material material;

        // The river tests' cone: rivers run from the peak down to the coast all round.
        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = 129, size = new Vector3(600f, 120f, 600f) };
            terrainObject = Terrain.CreateTerrainGameObject(data);
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<RiverTests.ConeLayer>();
            rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 3;
            rivers.MinLength = 100f;
            material = new Material(Shader.Find("Hidden/InternalErrorShader"));

            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = profile;
            engine.Execution = ExecutionMode.Managed;
        }

        [TearDown]
        public void TearDown()
        {
            var current = engine.Terrain != null ? engine.Terrain.terrainData : null;
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(terrainObject);
            if (current != null && current != data)
                Object.DestroyImmediate(current);
            Object.DestroyImmediate(data);
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(material);
        }

        private RiverSurfaceObject[] Surfaces => RiverSurfaceObject.Under(engine.Terrain);

        [Test]
        public void NoMaterial_NoSurface()
        {
            TerrainGeneration.Generate(engine);

            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0));
            Assert.That(Surfaces, Is.Empty);
        }

        [Test]
        public void WithAMaterial_GenerateLeavesOneSurfaceUnderTheTerrain()
        {
            rivers.SurfaceMaterial = material;
            rivers.CustomName = "Lava";
            TerrainGeneration.Generate(engine);

            Assert.That(Surfaces.Length, Is.EqualTo(1));
            var surface = Surfaces[0];
            Assert.That(surface.name, Is.EqualTo("Lava Surface"));
            Assert.That(surface.transform.parent, Is.EqualTo(engine.Terrain.transform));
            Assert.That(surface.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(surface.GetComponent<MeshRenderer>().sharedMaterial, Is.EqualTo(material));
            Assert.That(surface.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(0));
        }

        [Test]
        public void GeneratingAgain_ReplacesTheSurface()
        {
            rivers.SurfaceMaterial = material;
            TerrainGeneration.Generate(engine);
            var first = Surfaces[0];
            TerrainGeneration.Generate(engine);

            Assert.That(Surfaces.Length, Is.EqualTo(1));
            Assert.That(Surfaces[0], Is.Not.EqualTo(first));
        }

        [Test]
        public void ADisabledLayer_LeavesNoSurface()
        {
            rivers.SurfaceMaterial = material;
            TerrainGeneration.Generate(engine);
            rivers.Enabled = false;
            TerrainGeneration.Generate(engine);

            Assert.That(Surfaces, Is.Empty);
        }

        [Test]
        public void ResetTerrain_RemovesTheSurface()
        {
            rivers.SurfaceMaterial = material;
            TerrainGeneration.Generate(engine);
            TerrainGeneration.ResetTerrain(engine);

            Assert.That(Surfaces, Is.Empty);
        }

        [Test]
        public void TheLayerPassesItsSurfaceOptions()
        {
            rivers.SurfaceWidth = 1.2f;
            rivers.SurfaceHeight = 0.45f;
            rivers.SurfaceFollowGround = true;

            var settings = rivers.SurfaceSettings;
            Assert.That(settings.WidthScale, Is.EqualTo(1.2f));
            Assert.That(settings.HeightAboveGround, Is.EqualTo(0.45f));
            Assert.That(settings.FollowGround, Is.True);
        }

        [Test]
        public void TheSurfaceLiesOnTheFinalGround()
        {
            rivers.SurfaceMaterial = material;
            rivers.SurfaceHeight = 0.5f;
            TerrainGeneration.Generate(engine);

            var current = engine.Terrain.terrainData;
            var vertices = Surfaces[0].GetComponent<MeshFilter>().sharedMesh.vertices;
            for (var i = 2; i < vertices.Length; i += 5)
            {
                var v = vertices[i];
                var ground = current.GetInterpolatedHeight(v.x / current.size.x, v.z / current.size.z);
                Assert.That(v.y, Is.EqualTo(ground + 0.5f).Within(0.01f));
            }
        }
    }
}
