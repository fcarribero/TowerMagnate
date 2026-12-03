using System.Diagnostics;
using NUnit.Framework;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class AtlasLibraryTests
    {
        [Test]
        public void LoadsAll32AtlasesAsNonReadableBilinearTextures()
        {
            using var library = AtlasLibrary.LoadFromStreamingAssets();
            Assert.AreEqual(32, library.Catalog.AtlasCount);
            for (var a = 0; a < library.Catalog.AtlasCount; a++)
            {
                var name = library.Catalog.AtlasName(a);
                var texture = library.Texture(a);
                Assert.IsFalse(texture.isReadable, name);
                Assert.AreEqual(FilterMode.Bilinear, texture.filterMode, name);
                Assert.AreEqual(TextureWrapMode.Clamp, texture.wrapMode, name);
                Assert.AreEqual(1, texture.mipmapCount, name);
                Assert.IsTrue(GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat), name);
                Assert.AreEqual(library.Catalog.FrameCount(a), library.UvRects(a).count, name);
            }
        }

        [Test]
        public void LoadingTakesUnderTwoSeconds()
        {
            var watch = Stopwatch.StartNew();
            using var library = AtlasLibrary.LoadFromStreamingAssets();
            watch.Stop();
            Assert.Less(watch.Elapsed.TotalSeconds, 2.0, "load time " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
