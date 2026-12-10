using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// The portrait bakes: a baked person has the colors the people shader draws for the same look,
    /// the cache keeps the 64 most recently used portraits, and a change of the UI scale empties it.
    /// </summary>
    public sealed class PortraitBakerTests
    {
        const string PeopleShader = "TowerMagnate/People";
        const string PeopleAtlas = "people";
        /// <summary>Screen pixels per art pixel of the test render of the people shader.</summary>
        const int RenderFactor = 4;
        const int BakeFactor = 3;

        static readonly int BackWallTintId = Shader.PropertyToID("_BackWallTint");

        AtlasLibrary? atlases;
        GameObject? holder;
        readonly List<Object> made = new List<Object>();
        Action<TowerBootstrap>? previousHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            var ui = UiRoot.Current;
            if (ui != null) ui.ScreenSizeOverride = null;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            if (holder != null) Object.Destroy(holder);
            holder = null;
            foreach (var item in made)
            {
                if (item != null) Object.Destroy(item);
            }
            made.Clear();
            atlases?.Dispose();
            atlases = null;
            yield return null;
        }

        PortraitBaker NewBaker()
        {
            atlases = AtlasLibrary.LoadFromStreamingAssets();
            holder = new GameObject("PortraitBakerTest");
            var baker = holder.AddComponent<PortraitBaker>();
            baker.Init(atlases);
            return baker;
        }

        /// <summary>The look of an office worker, at the plain size so the shader's quad covers exactly 12 by 24 art pixels.</summary>
        PersonLookGpu FixedLook(string personId)
        {
            var look = PersonWindowModel.PortraitLook(personId, "officeWorker", atlases!.Catalog);
            look.scaleX = 1f;
            look.scaleY = 1f;
            return look;
        }

        [Test]
        public void BakedPortraitMatchesTheShaderTint()
        {
            var baker = NewBaker();
            const uint id = 42;
            var look = FixedLook("p42");
            var baked = baker.Bake("p42", look, BakeFactor);
            Assert.AreEqual(PersonLook.FrameWidth * BakeFactor, baked.width, "12 art pixels wide");
            Assert.AreEqual(PersonLook.FrameHeight * BakeFactor, baked.height, "24 art pixels tall");
            Assert.AreEqual(FilterMode.Point, baked.filterMode, "point filtered");
            var bakedPixels = ReadBack((RenderTexture)baked);
            var rendered = RenderPeopleShader(id, look);

            // The opaque art pixels of the bake, bottom to top.
            var opaque = new List<Vector2Int>();
            for (var y = 0; y < PersonLook.FrameHeight; y++)
            {
                for (var x = 0; x < PersonLook.FrameWidth; x++)
                {
                    var bakedColor = bakedPixels.GetPixel(x * BakeFactor + BakeFactor / 2, y * BakeFactor + BakeFactor / 2);
                    var renderedColor = rendered.GetPixel(x * RenderFactor + RenderFactor / 2, y * RenderFactor + RenderFactor / 2);
                    if (bakedColor.a < 0.5f)
                    {
                        Assert.Less(renderedColor.a, 0.5f, "art pixel (" + x + ", " + y + ") is clear in the bake and in the people shader's draw");
                        continue;
                    }
                    Assert.Greater(renderedColor.a, 0.5f, "art pixel (" + x + ", " + y + ") is drawn by the people shader too");
                    opaque.Add(new Vector2Int(x, y));
                }
            }
            Assert.Greater(opaque.Count, 20, "the bake shows a person");
            // Three art pixels: low (trousers), middle (shirt) and high (hair or face).
            var points = new[] { opaque[2], opaque[opaque.Count / 2], opaque[opaque.Count - 3] };
            var colors = new HashSet<Color32>();
            foreach (var point in points)
            {
                var bakedColor = (Color32)bakedPixels.GetPixel(point.x * BakeFactor + BakeFactor / 2, point.y * BakeFactor + BakeFactor / 2);
                var renderedColor = (Color32)rendered.GetPixel(point.x * RenderFactor + RenderFactor / 2, point.y * RenderFactor + RenderFactor / 2);
                Assert.AreEqual(renderedColor.r, bakedColor.r, 1, "red at " + point);
                Assert.AreEqual(renderedColor.g, bakedColor.g, 1, "green at " + point);
                Assert.AreEqual(renderedColor.b, bakedColor.b, 1, "blue at " + point);
                colors.Add(bakedColor);
            }
            Assert.GreaterOrEqual(colors.Count, 2, "the three art pixels are not all one color");

            // Every pixel of one art pixel has its color: whole-pixel scaling.
            var corner = bakedPixels.GetPixel(points[1].x * BakeFactor, points[1].y * BakeFactor);
            var center = bakedPixels.GetPixel(points[1].x * BakeFactor + BakeFactor / 2, points[1].y * BakeFactor + BakeFactor / 2);
            Assert.AreEqual((Color32)center, (Color32)corner, "an art pixel is one color");
        }

        [Test]
        public void CacheEvictsTheLeastRecentlyUsed()
        {
            var baker = NewBaker();
            var look = FixedLook("p1");
            var textures = new Texture[PortraitBaker.Capacity + 1];
            for (var index = 0; index < PortraitBaker.Capacity; index++) textures[index] = baker.Bake("p" + index, look, 2);
            Assert.AreEqual(PortraitBaker.Capacity, baker.Count);
            Assert.AreEqual(PortraitBaker.Capacity, baker.Bakes);

            // A bake asked again comes from the cache and becomes the most recently used.
            Assert.AreSame(textures[0], baker.Bake("p0", look, 2), "p0 from the cache");
            Assert.AreEqual(PortraitBaker.Capacity, baker.Bakes, "no new bake");

            textures[PortraitBaker.Capacity] = baker.Bake("p" + PortraitBaker.Capacity, look, 2);
            Assert.AreEqual(PortraitBaker.Capacity, baker.Count, "still 64 entries");
            Assert.AreEqual(PortraitBaker.Capacity + 1, baker.Bakes);
            Assert.IsTrue(baker.Holds(textures[0]), "p0 was used last: kept");
            Assert.IsFalse(baker.Holds(textures[1]), "p1 was the least recently used: out");
            Assert.IsTrue(baker.Holds(textures[2]), "p2 kept");

            // The same person at another size, or with another look, is another bake.
            baker.Bake("p0", look, 3);
            Assert.AreEqual(PortraitBaker.Capacity + 2, baker.Bakes, "another size");
            var other = look;
            other.shirt ^= 0x00ff00u;
            baker.Bake("p0", other, 2);
            Assert.AreEqual(PortraitBaker.Capacity + 3, baker.Bakes, "another look");
        }

        IEnumerator LoadEveryUnit()
        {
            var dev = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                dev?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("every-unit");
                loaded.InitialSpeed = 0;
            };
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var deadline = Time.realtimeSinceStartup + 60f;
            while (bootstrap!.Frame?.Phase != HostPhase.Running && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(UiRoot.Current, "the UI attached");
            UiRoot.Current!.ScreenSizeOverride = new Vector2Int(1920, 1080);
            yield return null;
            Assert.AreEqual(UiScale.Compute(1080, 1.0f), UiRoot.Current.Scale);
        }

        [UnityTest]
        public IEnumerator ScaleChangeClearsTheCache()
        {
            yield return LoadEveryUnit();
            var ui = UiRoot.Current!;
            var baker = bootstrap!.Portraits;
            var look = PersonWindowModel.PortraitLook("p3", "resident", bootstrap.Atlases.Catalog);
            var texture = baker.Bake("p3", look, UiScale.RowFactor(ui.Scale));
            Assert.IsTrue(baker.Holds(texture));
            var generation = baker.Generation;

            // A wider screen at the same scale keeps the cache.
            ui.ScreenSizeOverride = new Vector2Int(2200, 1080);
            yield return null;
            Assert.AreEqual(UiScale.Compute(1080, 1.0f), ui.Scale);
            Assert.IsTrue(baker.Holds(texture), "the same scale keeps the portraits");
            Assert.AreEqual(generation, baker.Generation);

            ui.ScreenSizeOverride = new Vector2Int(2560, 1440);
            yield return null;
            Assert.AreEqual(UiScale.Compute(1440, 1.0f), ui.Scale);
            Assert.AreEqual(0, baker.Count, "a new scale empties the cache");
            Assert.IsFalse(baker.Holds(texture));
            Assert.Greater(baker.Generation, generation, "and tells the portraits to bake again");
        }

        /// <summary>
        /// A people row of more than the cache's 64 portraits, as a full cinema has: every portrait on
        /// screen stays in the cache, no two people share a texture, and the slot refreshes that follow
        /// bake nothing. A person the slot knows as a child is drawn as one.
        /// </summary>
        [UnityTest]
        public IEnumerator RowOfMoreThanSixtyFourKeepsEveryPortrait()
        {
            yield return LoadEveryUnit();
            var ui = UiRoot.Current!;
            var baker = bootstrap!.Portraits;
            var slot = new VisualElement();
            slot.style.width = 280f;
            ui.Layer(UiLayer.Windows).Add(slot);
            var row = new PeopleRow(slot, ui.Portraits, ui.Strings, (_, _) => { });
            var ids = new List<string>();
            for (var index = 0; index < 100; index++) ids.Add("p" + (900000 + index).ToString(System.Globalization.CultureInfo.InvariantCulture));
            var groups = new List<PeopleGroup> { new PeopleGroup("audience", "Público", ids, "audience") };
            var inside = new List<string>(ids);
            // The slot knows one person as a child: drawn at a child's size, not the group's kind.
            var kinds = new Dictionary<string, string> { [ids[1]] = "child" };
            row.Show(groups, inside, kinds);
            for (var frame = 0; frame < 3; frame++)
            {
                row.Refresh();
                yield return null;
            }
            Assert.AreEqual(ids.Count, row.PersonCount);
            var bakes = baker.Bakes;
            // The unit slot moves once a second: the row gets the same people again.
            for (var refresh = 0; refresh < 3; refresh++)
            {
                row.Show(groups, inside, kinds);
                row.Refresh();
                yield return null;
            }
            var seen = new HashSet<Texture>();
            foreach (var id in ids)
            {
                var texture = row.PortraitOf(id)!.Texture;
                Assert.IsTrue(texture != null, id + " shows a portrait");
                Assert.IsTrue(baker.Holds(texture!), id + "'s portrait is still in the cache");
                Assert.IsTrue(seen.Add(texture!), id + " has a texture of its own");
            }
            Assert.AreEqual(bakes, baker.Bakes, "the slot refreshes bake nothing");
            Assert.Less(row.PortraitOf(ids[1])!.Texture!.height, row.PortraitOf(ids[0])!.Texture!.height, "the child is shorter than the adults");
            slot.RemoveFromHierarchy();
        }

        Texture2D ReadBack(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, false);
            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            made.Add(pixels);
            return pixels;
        }

        /// <summary>
        /// One person waiting (the idle_01 frame, facing right) drawn by People.shader into a 12 by 24
        /// art pixel view, RenderFactor screen pixels per art pixel, with the back wall's light at 1 so
        /// TowerLit gives the shader's own color.
        /// </summary>
        Texture2D RenderPeopleShader(uint id, PersonLookGpu look)
        {
            var catalog = atlases!.Catalog;
            var atlas = -1;
            for (var index = 0; index < catalog.AtlasCount; index++)
            {
                if (catalog.AtlasName(index) == PeopleAtlas) atlas = index;
            }
            Assert.GreaterOrEqual(atlas, 0, "the people atlas");
            var animMs = PersonFrames.Frame(false, true, 0, 0, id) == PersonFrames.Idle ? 0f : (float)PersonFrames.IdleFrameMs;
            Assert.AreEqual(PersonFrames.Idle, PersonFrames.Frame(false, true, 0, animMs, id), "the idle_01 frame");

            var shader = Shader.Find(PeopleShader);
            Assert.IsNotNull(shader, PeopleShader);
            var material = new Material(shader);
            made.Add(material);
            var quad = Meshes.UnitQuad();
            made.Add(quad);
            using var people = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<PersonRecord>());
            using var looks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<PersonLookGpu>());
            // Feet at x 0.5: the 12 art pixel frame's left edge lands on x 0.
            people.SetData(new[] { new PersonRecord { fromX = 0.5f, fromY = 0f, toX = 0.5f, toY = 0f, id = id, look = 0, bits = (uint)PeopleViews.ModeWait, span = 0 } });
            looks.SetData(new[] { look });
            var texture = atlases.Texture(atlas);
            material.SetBuffer("_People", people);
            material.SetBuffer("_Looks", looks);
            material.SetBuffer("_UvRects", atlases.UvRects(atlas));
            material.SetTexture("_Atlas", texture);
            material.SetVector("_AtlasTexel", new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            material.SetFloat("_LerpT", 0f);
            material.SetFloat("_AnimMs", animMs);

            var width = PersonLook.FrameWidth * RenderFactor;
            var height = PersonLook.FrameHeight * RenderFactor;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            made.Add(target);
            var previousTint = Shader.GetGlobalVector(BackWallTintId);
            Shader.SetGlobalVector(BackWallTintId, Vector4.one);
            try
            {
                using var command = new CommandBuffer { name = "PortraitBakerTests people" };
                command.SetRenderTarget(target);
                command.ClearRenderTarget(true, true, Color.clear);
                // A camera at z -10 looking down +z at the 1 by 2 world units of the frame.
                var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(new Vector3(0f, 0f, 10f));
                var projection = Matrix4x4.Ortho(0f, PersonLook.FrameWidth * WorldMap.ArtPixel, 0f, PersonLook.FrameHeight * WorldMap.ArtPixel, 0.1f, 100f);
                command.SetViewProjectionMatrices(view, projection);
                command.DrawMeshInstancedProcedural(quad, 0, material, 0, 1);
                Graphics.ExecuteCommandBuffer(command);
            }
            finally
            {
                Shader.SetGlobalVector(BackWallTintId, previousTint);
            }
            return ReadBack(target);
        }
    }
}
