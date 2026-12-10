using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class AtlasCatalogTests
    {
        static readonly string ArtDirectory = Path.GetFullPath("Assets/StreamingAssets/Art");

        static AtlasCatalog catalog = null!;

        [OneTimeSetUp]
        public void LoadCatalog()
        {
            var sources = new List<(string name, string json, int width, int height)>();
            foreach (var png in Directory.GetFiles(ArtDirectory, "*.png").OrderBy(p => p, StringComparer.Ordinal))
            {
                var jsonPath = Path.ChangeExtension(png, ".json");
                if (!File.Exists(jsonPath)) continue;
                // A PNG stores its width and height as big-endian ints at byte 16 and 20.
                var header = File.ReadAllBytes(png).Take(24).ToArray();
                var width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                var height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                sources.Add((Path.GetFileNameWithoutExtension(png), File.ReadAllText(jsonPath), width, height));
            }
            catalog = AtlasCatalog.Parse(sources);
        }

        [Test]
        public void ParsesEveryAtlasFrame()
        {
            Assert.AreEqual(32, catalog.AtlasCount);
            var people = Enumerable.Range(0, catalog.AtlasCount).Single(a => catalog.AtlasName(a) == "people");
            Assert.AreEqual(205, catalog.FrameCount(people));
        }

        [Test]
        public void FindsAPeopleFrame()
        {
            Assert.IsTrue(catalog.TryFind("people/shirt-man-tee/walk_01", out var sprite));
            Assert.IsFalse(sprite.IsNone);
            Assert.AreEqual("people/shirt-man-tee/walk_01", catalog.IdOf(sprite));
            Assert.AreEqual("people", catalog.AtlasName(sprite.Atlas));
            Assert.AreEqual("people", AtlasCatalog.AtlasOf("people/shirt-man-tee/walk_01"));
        }

        [Test]
        public void MissingIdGivesNone()
        {
            Assert.IsFalse(catalog.TryFind("people/nobody/stand", out _));
            Assert.IsTrue(catalog.Find("people/nobody/stand").IsNone);
            Assert.IsTrue(SpriteRef.None.IsNone);
            Assert.IsTrue(catalog.PeopleFrames("people/nobody").IsNone);
        }

        [Test]
        public void UvRectIsInsetHalfATexelAndFlipped()
        {
            // units.png is 1020 x 2875; units/cathedral/empty_day is the frame at (1, 1) of size 336 x 192.
            var sprite = catalog.Find("units/cathedral/empty_day");
            var pixels = catalog.PixelsOf(sprite);
            Assert.AreEqual((1, 1, 336, 192), (pixels.X, pixels.Y, pixels.W, pixels.H));
            var uv = catalog.UvRect(sprite);
            Assert.AreEqual(1.5f / 1020f, uv.U0, 1e-6f);
            Assert.AreEqual(336.5f / 1020f, uv.U1, 1e-6f);
            Assert.AreEqual(1f - 192.5f / 2875f, uv.V0, 1e-6f);
            Assert.AreEqual(1f - 1.5f / 2875f, uv.V1, 1e-6f);
        }

        [Test]
        public void PeopleFramesAreConsecutiveAndOrdered()
        {
            var order = new[] { "stand", "walk_01", "walk_02", "idle_01", "idle_02" };
            var subjects = new HashSet<string>();
            var people = Enumerable.Range(0, catalog.AtlasCount).Single(a => catalog.AtlasName(a) == "people");
            for (var i = 0; i < catalog.FrameCount(people); i++)
            {
                var id = catalog.IdOf(new SpriteRef((ushort)people, (ushort)i));
                subjects.Add(id.Substring(0, id.LastIndexOf('/')));
            }
            Assert.AreEqual(41, subjects.Count);
            foreach (var subject in subjects)
            {
                var stand = catalog.PeopleFrames(subject);
                Assert.IsFalse(stand.IsNone, subject);
                for (var n = 0; n < 5; n++)
                {
                    var frame = new SpriteRef(stand.Atlas, (ushort)(stand.Index + n));
                    Assert.AreEqual(subject + "/" + order[n], catalog.IdOf(frame));
                }
            }
        }
    }
}
