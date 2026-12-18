using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class RiverSurfaceTests
    {
        private TerrainData data;
        private readonly List<Mesh> meshes = new List<Mesh>();

        // A 100 m terrain that slopes down along Z, with a 2 m deep groove along X = 50 m.
        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = 129 };
            data.size = new Vector3(100f, 40f, 100f);
            var heights = new float[129, 129];
            for (var y = 0; y < 129; y++)
            for (var x = 0; x < 129; x++)
            {
                var metersX = x / 128f * 100f;
                var groove = Mathf.Max(0f, 2f - Mathf.Abs(metersX - 50f));
                heights[y, x] = (30f - 0.2f * (y / 128f * 100f) - groove) / 40f;
            }

            data.SetHeights(0, 0, heights);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var mesh in meshes)
                Object.DestroyImmediate(mesh);
            meshes.Clear();
            Object.DestroyImmediate(data);
        }

        private static River Straight(float length = 60f, float width = 4f) =>
            new River(new[] { new Vector3(50f, 0f, 90f), new Vector3(50f, 0f, 90f - length) }, width, RiverEnd.Mouth, length);

        private Mesh Build(RiverSurfaceSettings settings, params River[] rivers)
        {
            var mesh = RiverSurface.Build(rivers, data, settings);
            if (mesh != null)
                meshes.Add(mesh);
            return mesh;
        }

        [Test]
        public void NoRiversGiveNoMesh()
        {
            Assert.IsNull(RiverSurface.Build(new List<River>(), data, RiverSurfaceSettings.Default));
            Assert.IsNull(RiverSurface.Build(null, data, RiverSurfaceSettings.Default));
        }

        [Test]
        public void OneCrossSectionPerSpacingAlongTheRiver()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.Spacing = 2f;
            var mesh = Build(settings, Straight(60f));

            Assert.AreEqual(31 * 5, mesh.vertexCount, "60 m every 2 m is 31 cross-sections of 5 vertices");
            Assert.AreEqual(30 * 4 * 2 * 3, mesh.triangles.Length);
        }

        [Test]
        public void EachRiverIsItsOwnStrip()
        {
            var other = new River(new[] { new Vector3(20f, 0f, 90f), new Vector3(20f, 0f, 50f) }, 4f, RiverEnd.Mouth, 40f);
            var one = Build(RiverSurfaceSettings.Default, Straight(60f));
            var both = Build(RiverSurfaceSettings.Default, Straight(60f), other);

            Assert.AreEqual(one.vertexCount + 41 * 5, both.vertexCount);
        }

        [Test]
        public void LiesOnTheGroundInTheMiddle()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.HeightAboveGround = 0.5f;
            var mesh = Build(settings, Straight());

            var vertices = mesh.vertices;
            for (var i = 2; i < vertices.Length; i += 5)
            {
                var v = vertices[i];
                var ground = data.GetInterpolatedHeight(v.x / 100f, v.z / 100f);
                Assert.AreEqual(ground + 0.5f, v.y, 0.01f, $"middle vertex {i / 5}");
            }
        }

        [Test]
        public void NeverClimbsTheBanks()
        {
            var mesh = Build(RiverSurfaceSettings.Default, Straight(60f, 4f));

            var vertices = mesh.vertices;
            for (var row = 0; row < vertices.Length / 5; row++)
            {
                var middle = vertices[row * 5 + 2].y;
                for (var c = 0; c < 5; c++)
                    Assert.LessOrEqual(vertices[row * 5 + c].y, middle + 0.001f);
            }
        }

        [Test]
        public void FollowGroundLiesOverTheBanks()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.FollowGround = true;
            settings.HeightAboveGround = 0.4f;
            settings.WidthScale = 1f;
            var mesh = Build(settings, Straight(60f, 4f));

            var vertices = mesh.vertices;
            var climbed = false;
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                var ground = data.GetInterpolatedHeight(v.x / 100f, v.z / 100f);
                Assert.AreEqual(ground + 0.4f, v.y, 0.01f, $"vertex {i}");
                climbed |= v.y > vertices[i / 5 * 5 + 2].y + 0.5f;
            }

            Assert.IsTrue(climbed, "the edges sit on the groove's walls, above the middle");
        }

        [Test]
        public void WidthFollowsTheChannelAndStartsNarrow()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.WidthScale = 0.5f;
            settings.SourceWidth = 0.25f;
            settings.SourceTaperLength = 10f;
            var mesh = Build(settings, Straight(60f, 8f));

            var vertices = mesh.vertices;
            float WidthAt(int row) => vertices[row * 5 + 4].x - vertices[row * 5].x;
            Assert.AreEqual(1f, Mathf.Abs(WidthAt(0)), 0.01f, "8 m x 0.5 x 0.25 at the source");
            Assert.AreEqual(4f, Mathf.Abs(WidthAt(vertices.Length / 5 - 1)), 0.01f, "8 m x 0.5 once tapered");
        }

        [Test]
        public void UvsRunAcrossAndAlongInMetersWithTheSlope()
        {
            var mesh = Build(RiverSurfaceSettings.Default, Straight(60f));

            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);
            Assert.AreEqual(0f, uvs[0].y, 0.001f);
            Assert.AreEqual(60f, uvs[uvs.Count - 1].y, 0.01f);
            for (var i = 5; i < uvs.Count; i++)
                Assert.GreaterOrEqual(uvs[i].y, uvs[i - 5].y);

            // The ground drops 0.2 m per meter along the river: atan(0.2) of a right angle.
            var expected = Mathf.Atan(0.2f) / (Mathf.PI * 0.5f);
            Assert.AreEqual(expected, uvs[uvs.Count / 2].z, 0.01f);
            Assert.IsTrue(mesh.colors.All(c => c == new Color(0f, 0f, 0f, 0f)), "black without edge settings, so nothing changes in a water shader");
        }

        [Test]
        public void SoftEdgesFadeOutTowardsTheEdges()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.WidthScale = 1f;
            settings.SourceWidth = 1f;
            settings.EdgeSoftness = 0.4f;
            var mesh = Build(settings, Straight(60f, 4f));

            var vertices = mesh.vertices;
            var colors = mesh.colors;
            for (var row = 0; row < vertices.Length / 5; row++)
            {
                var i = row * 5;
                Assert.AreEqual(1f, colors[i].g, 0.001f, "left edge invisible");
                Assert.AreEqual(1f, colors[i + 4].g, 0.001f, "right edge invisible");
                Assert.AreEqual(0f, colors[i + 1].g, 0.001f, "the fade starts at the second column");
                Assert.AreEqual(0f, colors[i + 2].g, 0.001f, "middle opaque");
                Assert.AreEqual(0f, colors[i + 3].g, 0.001f);
                // The fade covers 40% of each 2 m half: the second column is 1.2 m from the middle.
                Assert.AreEqual(1.2f, Mathf.Abs(vertices[i + 1].x - vertices[i + 2].x), 0.01f);
                Assert.AreEqual(2f, Mathf.Abs(vertices[i].x - vertices[i + 2].x), 0.01f);
            }
        }

        [Test]
        public void EdgeNoiseMakesTheEdgesUneven()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.WidthScale = 1f;
            settings.SourceWidth = 1f;
            settings.EdgeSoftness = 0.5f;
            settings.EdgeNoise = 0.4f;
            settings.EdgeNoiseScale = 3f;
            var mesh = Build(settings, Straight(60f, 4f));
            var again = Build(settings, Straight(60f, 4f));

            var vertices = mesh.vertices;
            var halves = new List<float>();
            for (var row = 0; row < vertices.Length / 5; row++)
            {
                var left = Mathf.Abs(vertices[row * 5].x - vertices[row * 5 + 2].x);
                Assert.That(left, Is.InRange(2f * 0.6f - 0.001f, 2f * 1.4f + 0.001f), $"row {row}");
                halves.Add(left);
                Assert.That(mesh.colors[row * 5 + 1].g, Is.InRange(0f, 0.2f + 0.001f), "uneven fade, at most half the noise");
            }

            Assert.Greater(halves.Max() - halves.Min(), 0.3f, "the edge wanders in and out");
            Assert.AreNotEqual(Mathf.Abs(vertices[5].x - vertices[7].x), Mathf.Abs(vertices[9].x - vertices[7].x), "each edge has its own noise");
            CollectionAssert.AreEqual(mesh.vertices, again.vertices, "the same rivers give the same strip");

            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);
            for (var row = 0; row < vertices.Length / 5; row++)
            {
                Assert.AreEqual(0f, uvs[row * 5].x, 0.001f, "UV0.x starts at the left edge");
                Assert.AreEqual(Mathf.Abs(vertices[row * 5 + 4].x - vertices[row * 5].x), uvs[row * 5 + 4].x, 0.01f, "and ends at the width");
            }
        }

        [Test]
        public void EdgeFoamOnTheEdgesNotInTheMiddle()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.EdgeFoam = 0.6f;
            var mesh = Build(settings, Straight(60f, 4f));

            var colors = mesh.colors;
            for (var i = 0; i < colors.Length; i += 5)
            {
                Assert.AreEqual(0.6f, colors[i].a, 0.001f);
                Assert.AreEqual(0.3f, colors[i + 1].a, 0.001f);
                Assert.AreEqual(0f, colors[i + 2].a, 0.001f);
                Assert.AreEqual(0.3f, colors[i + 3].a, 0.001f);
                Assert.AreEqual(0.6f, colors[i + 4].a, 0.001f);
                Assert.AreEqual(0f, colors[i + 2].g, 0.001f, "foam alone doesn't fade the strip");
            }
        }

        [Test]
        public void EndFadeMeltsTheLastMeters()
        {
            var settings = RiverSurfaceSettings.Default;
            settings.Spacing = 1f;
            settings.EdgeFoam = 0.5f;
            settings.EndFade = 4f;
            var mesh = Build(settings, Straight(60f, 4f));

            var colors = mesh.colors;
            var rows = colors.Length / 5;
            Assert.AreEqual(61, rows);
            for (var c = 0; c < 5; c++)
                Assert.AreEqual(1f, colors[(rows - 1) * 5 + c].g, 0.001f, "gone at the end");
            Assert.AreEqual(0.5f, colors[(rows - 3) * 5 + 2].g, 0.01f, "half way 2 m before the end");
            Assert.AreEqual(0.25f, colors[(rows - 3) * 5 + 2].a, 0.01f, "with half the edge foam in the middle");
            Assert.AreEqual(0f, colors[(rows - 6) * 5 + 2].g, 0.001f, "untouched 5 m before the end");
            Assert.AreEqual(0f, colors[2].g, 0.001f, "and at the source");
        }

        [Test]
        public void TheLayerPassesItsEdgeSettings()
        {
            var layer = new RiverLayer
            {
                SurfaceEdgeSoftness = 0.3f,
                SurfaceEdgeNoise = 0.2f,
                SurfaceEdgeNoiseScale = 5f,
                SurfaceEdgeFoam = 0.4f,
                SurfaceEndFade = 6f,
            };

            var settings = layer.SurfaceSettings;
            Assert.AreEqual(0.3f, settings.EdgeSoftness);
            Assert.AreEqual(0.2f, settings.EdgeNoise);
            Assert.AreEqual(5f, settings.EdgeNoiseScale);
            Assert.AreEqual(0.4f, settings.EdgeFoam);
            Assert.AreEqual(6f, settings.EndFade);

            layer.SurfaceEdgeSoftness = 2f;
            layer.SurfaceEndFade = -1f;
            Assert.AreEqual(1f, layer.SurfaceEdgeSoftness);
            Assert.AreEqual(0f, layer.SurfaceEndFade);
        }
    }
}
