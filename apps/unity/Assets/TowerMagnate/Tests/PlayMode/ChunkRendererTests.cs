using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Dev;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class ChunkRendererTests
    {
        Action<TowerBootstrap>? previousHook;
        Action<TowerBootstrap>? previousUiHook;
        TowerBootstrap? bootstrap;

        [SetUp]
        public void SetUp()
        {
            previousHook = TowerBootstrap.StartupHook;
            // The scene alone: the UI would cover the bottom of the view and move the camera limits.
            previousUiHook = TowerBootstrap.UiHook;
            TowerBootstrap.UiHook = null;
            var devHook = previousHook;
            TowerBootstrap.StartupHook = loaded =>
            {
                devHook?.Invoke(loaded);
                loaded.StartSource = DevTowers.Load("hundred-floor");
                loaded.InitialSpeed = 0;
            };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TowerBootstrap.StartupHook = previousHook;
            TowerBootstrap.UiHook = previousUiHook;
            if (bootstrap != null) Object.Destroy(bootstrap.gameObject);
            bootstrap = null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CmdBuildChangesTheLayoutAndTheScene()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            var renderer = tower.ChunkRenderer;
            var before = tower.Frame!;
            var layoutVersion = before.LayoutVersion;
            var versions = Versions(before.Chunks!);

            // Recorded when the frame is taken, after the bootstrap applied it to the renderer.
            RenderFrame? changed = null;
            int[]? changedVersions = null;
            var uploadedInThatFrame = -1;
            var uploadedVersion = -1;
            tower.FrameTaken += frame =>
            {
                if (changed != null || frame.LayoutVersion == layoutVersion) return;
                changed = frame;
                changedVersions = Versions(frame.Chunks!);
                uploadedInThatFrame = renderer.LastAppliedUploads;
                uploadedVersion = renderer.UploadedVersion(1);
            };

            var results = new List<CommandResult>();
            var runner = tower.GetComponent<ConsoleRunner>();
            runner.CommandFinished += results.Add;
            runner.Enqueue("unit office 150 5");
            yield return Until(() => results.Count == 1, 10, "the command result");
            Assert.IsTrue(results[0].Ok, "office: " + results[0].Error);
            yield return Until(() => changed != null, 10, "a frame with the new layout");

            Assert.Greater(changed!.LayoutVersion, layoutVersion, "LayoutVersion is bumped");
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                if (chunk == 1) Assert.Greater(changedVersions![chunk], versions[chunk], "chunk 1 is rebuilt");
                else Assert.AreEqual(versions[chunk], changedVersions![chunk], "chunk " + chunk + " is kept");
            }
            Assert.AreEqual(1, uploadedInThatFrame, "one chunk uploaded");
            Assert.AreEqual(changedVersions![1], uploadedVersion, "the renderer holds the new chunk 1");
        }

        [UnityTest]
        public IEnumerator BackWallMatchesTheAtlasAtNoon()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            yield return RunLine("hour 12");

            // Level 100 has a bare floor across the site. Texel column 3 and row 16 from the bottom of
            // the floor sprite, at column 200, in the middle of the texel.
            const int Column = 200;
            const int TexelX = 3;
            const int TexelRowFromBottom = 16;
            var x = Column + (TexelX + 0.5f) * WorldMap.ArtPixel;
            var y = WorldMap.FloorY(100) + (TexelRowFromBottom + 0.5f) * WorldMap.ArtPixel;
            const int Width = 640;
            const int Height = 360;
            var towerCamera = tower.TowerCamera;
            towerCamera.RenderSize = new Vector2Int(Width, Height);
            towerCamera.SetZoom(4, null);
            towerCamera.Advance(CameraMath.ZoomEaseSeconds);
            towerCamera.CenterOn(x, y);
            Assert.AreEqual(x, towerCamera.Center.X, 1e-4f, "not clamped");
            Assert.AreEqual(y, towerCamera.Center.Y, 1e-4f, "not clamped");
            yield return null;

            var shot = ShotRunner.Render(towerCamera.GetComponent<Camera>(), Width, Height);
            Color32 drawn = shot.GetPixel(Width / 2, Height / 2);
            Object.Destroy(shot);

            var catalog = tower.Atlases.Catalog;
            var frame = catalog.PixelsOf(catalog.Find("structure/floor/day"));
            var atlas = new Texture2D(2, 2);
            Assert.IsTrue(atlas.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Art", "structure.png"))));
            // Texture rows count up from the bottom; the frame rectangle counts down from the top.
            Color32 texel = atlas.GetPixel(frame.X + TexelX, atlas.height - (frame.Y + frame.H) + TexelRowFromBottom);
            Object.Destroy(atlas);

            var message = "drawn " + drawn + ", atlas " + texel;
            Assert.That(Math.Abs(drawn.r - texel.r), Is.LessThanOrEqualTo(2), message);
            Assert.That(Math.Abs(drawn.g - texel.g), Is.LessThanOrEqualTo(2), message);
            Assert.That(Math.Abs(drawn.b - texel.b), Is.LessThanOrEqualTo(2), message);
        }

        [UnityTest]
        public IEnumerator UnderTheIndirectDrawTheBackWallIsTheAtlasTimesTheAmbient()
        {
            yield return LoadTower();
            var tower = bootstrap!;
            yield return RunLine("hour 12");
            // No sun (and so no back-wall floor): only the flat ambient probe lights the wall.
            yield return RunLine("light 0");
            yield return null;
            const float Ambient = 0.5f;
            var probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
            probe.AddAmbientLight(new Color(Ambient, Ambient, Ambient, 1f));
            RenderSettings.ambientProbe = probe;
            // In flat mode Unity rebuilds the probe from ambientLight, so set both as SceneLighting does.
            RenderSettings.ambientLight = new Color(Ambient, Ambient, Ambient, 1f).gamma;

            const int Column = 200;
            const int TexelX = 3;
            const int TexelRowFromBottom = 16;
            var x = Column + (TexelX + 0.5f) * WorldMap.ArtPixel;
            var y = WorldMap.FloorY(100) + (TexelRowFromBottom + 0.5f) * WorldMap.ArtPixel;
            const int Width = 640;
            const int Height = 360;
            var towerCamera = tower.TowerCamera;
            towerCamera.RenderSize = new Vector2Int(Width, Height);
            towerCamera.SetZoom(4, null);
            towerCamera.Advance(CameraMath.ZoomEaseSeconds);
            towerCamera.CenterOn(x, y);
            yield return null;

            var shot = ShotRunner.Render(towerCamera.GetComponent<Camera>(), Width, Height);
            Color32 drawn = shot.GetPixel(Width / 2, Height / 2);
            Object.Destroy(shot);

            var catalog = tower.Atlases.Catalog;
            var frame = catalog.PixelsOf(catalog.Find("structure/floor/day"));
            var atlas = new Texture2D(2, 2);
            Assert.IsTrue(atlas.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Art", "structure.png"))));
            Color32 texel = atlas.GetPixel(frame.X + TexelX, atlas.height - (frame.Y + frame.H) + TexelRowFromBottom);
            Object.Destroy(atlas);

            // The shader multiplies in linear space; the target stores sRGB.
            static int Expected(byte channel) => (int)Math.Round(Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(channel / 255f) * Ambient) * 255f);
            var message = "drawn " + drawn + ", atlas " + texel;
            Assert.That(Math.Abs(drawn.r - Expected(texel.r)), Is.LessThanOrEqualTo(3), message);
            Assert.That(Math.Abs(drawn.g - Expected(texel.g)), Is.LessThanOrEqualTo(3), message);
            Assert.That(Math.Abs(drawn.b - Expected(texel.b)), Is.LessThanOrEqualTo(3), message);
        }

        [UnityTest]
        public IEnumerator DrawsWithoutErrorsAndCullsOffscreenChunks()
        {
            // The load is the only line the run may log.
            LogAssert.Expect(LogType.Log, new Regex("^sim: Loaded dev tower hundred-floor at step "));
            yield return LoadTower();
            var tower = bootstrap!;
            var towerCamera = tower.TowerCamera;
            towerCamera.RenderSize = new Vector2Int(1920, 1080);
            towerCamera.SetZoom(4, null);
            towerCamera.Advance(CameraMath.ZoomEaseSeconds);
            towerCamera.CenterOn(187.5f, WorldMap.FloorY(1) + WorldMap.FloorHeight / 2f);
            yield return null;

            var shot = ShotRunner.Render(towerCamera.GetComponent<Camera>(), 1920, 1080);
            Object.Destroy(shot);
            var drawn = tower.ChunkRenderer.LastDrawnChunks;
            Assert.That(drawn, Is.InRange(1, 4), "chunks drawn at level 1, zoom 4");
            LogAssert.NoUnexpectedReceived();
        }

        static int[] Versions(ChunkSet set)
        {
            var versions = new int[set.Chunks.Length];
            for (var chunk = 0; chunk < versions.Length; chunk++) versions[chunk] = set.Chunks[chunk].Version;
            return versions;
        }

        IEnumerator LoadTower()
        {
            SceneManager.LoadScene("Tower");
            yield return null;
            bootstrap = Object.FindAnyObjectByType<TowerBootstrap>();
            Assert.IsNotNull(bootstrap, "Tower.unity has a TowerBootstrap");
            var tower = bootstrap!;
            yield return Until(() => tower.Frame != null && tower.Frame.Phase == HostPhase.Running && tower.Frame.Chunks != null, 30, "hundred-floor with its chunks");
        }

        IEnumerator RunLine(string line)
        {
            var runner = bootstrap!.GetComponent<ConsoleRunner>();
            var finished = new List<(string message, bool ok)>();
            void Note(string message, bool ok) => finished.Add((message, ok));
            runner.LineFinished += Note;
            runner.Enqueue(line);
            yield return Until(() => finished.Count == 1, 60, "'" + line + "'");
            runner.LineFinished -= Note;
            Assert.IsTrue(finished[0].ok, line + ": " + finished[0].message);
        }

        static IEnumerator Until(Func<bool> condition, double seconds, string what)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out after " + seconds.ToString("0.#") + " s waiting for " + what);
                yield return null;
            }
        }
    }
}
