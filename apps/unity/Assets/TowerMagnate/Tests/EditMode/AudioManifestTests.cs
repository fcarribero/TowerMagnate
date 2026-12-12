using System;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class AudioManifestTests
    {
        static string RepoFile(string relative)
        {
            // Application.dataPath is <repo>/apps/unity/Assets.
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            return Path.Combine(root, relative);
        }

        [Test]
        public void ParsesTheRepositoryMusicManifest()
        {
            var tracks = MusicManifest.Parse(File.ReadAllText(RepoFile("assets/music/manifest.json")));
            Assert.AreEqual(12, tracks.Count);
            Assert.AreEqual("track-01", tracks[0].Id);
            Assert.AreEqual("Planta baja", tracks[0].Title);
            Assert.AreEqual("track-01.mp3", tracks[0].File);
            Assert.AreEqual(360.05, tracks[0].DurationSeconds, 1e-9);
            Assert.AreEqual("track-12", tracks[11].Id);
            Assert.AreEqual("Rascacielos", tracks[11].Title);
        }

        [Test]
        public void ParsesTheRepositorySfxManifest()
        {
            var effects = SfxManifest.Parse(File.ReadAllText(RepoFile("assets/sfx/manifest.json")));
            Assert.AreEqual(21, effects.Count);
            var dawn = 0;
            foreach (var effect in effects) if (effect.Trigger == "day.dawn") dawn++;
            Assert.AreEqual(11, dawn);
            var alarm = Find(effects, "bomb-alarm");
            Assert.AreEqual(0.8f, alarm.Volume, 1e-6f);
            Assert.IsTrue(alarm.Loop);
            Assert.AreEqual("event.bomb", alarm.Trigger);
            Assert.AreEqual("event.bomb.end", alarm.StopTrigger);
            Assert.AreEqual(0.5f, alarm.DuckOthers);
            Assert.AreEqual(0.5f, Find(effects, "ui-click").Volume, 1e-6f);
            var notice = Find(effects, "notification");
            Assert.AreEqual(1000, notice.MinIntervalMs);
            Assert.IsNull(notice.StopTrigger);
            Assert.IsNull(notice.DuckOthers);
        }

        static SfxEffect Find(System.Collections.Generic.IReadOnlyList<SfxEffect> effects, string id)
        {
            foreach (var e in effects) if (e.Id == id) return e;
            Assert.Fail("no effect " + id);
            return null!;
        }

        [Test]
        public void SkipsBadEntries()
        {
            var music = MusicManifest.Parse(@"{""tracks"":[
                {""id"":""a"",""title"":""A"",""file"":""a.mp3"",""durationSeconds"":10},
                5,
                {""id"":""b"",""title"":""B"",""file"":""b.mp3""},
                {""id"":""c"",""title"":""C"",""file"":""c.mp3"",""durationSeconds"":""9""},
                {""id"":""d"",""title"":""D"",""file"":""d.mp3"",""durationSeconds"":3.5}]}");
            Assert.AreEqual(2, music.Count);
            Assert.AreEqual("a", music[0].Id);
            Assert.AreEqual("d", music[1].Id);

            const string good = @"{""id"":""ok"",""files"":{""ogg"":""ok.ogg"",""mp3"":""ok.mp3""},""volume"":0.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null}";
            var sfx = SfxManifest.Parse(@"{""version"":1,""effects"":[" + good + @",
                7,
                {""id"":"""",""files"":{""ogg"":""x"",""mp3"":""x""},""volume"":0.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null},
                {""id"":""loud"",""files"":{""ogg"":""x"",""mp3"":""x""},""volume"":1.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null},
                {""id"":""noloop"",""files"":{""ogg"":""x"",""mp3"":""x""},""volume"":0.5,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null},
                {""id"":""duck"",""files"":{""ogg"":""x"",""mp3"":""x""},""volume"":0.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":2},
                {""id"":""nofiles"",""volume"":0.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null},
                {""id"":""ok"",""files"":{""ogg"":""ok.ogg"",""mp3"":""ok.mp3""},""volume"":0.5,""loop"":false,""trigger"":""t"",""stopTrigger"":null,""minIntervalMs"":0,""duckOthers"":null}]}");
            Assert.AreEqual(1, sfx.Count);
            Assert.AreEqual("ok", sfx[0].Id);
        }

        [Test]
        public void ThrowsWithoutAList()
        {
            Assert.Throws<FormatException>(() => MusicManifest.Parse("{}"));
            Assert.Throws<FormatException>(() => MusicManifest.Parse(@"{""tracks"":{}}"));
            Assert.Throws<FormatException>(() => MusicManifest.Parse("[]"));
            Assert.Throws<FormatException>(() => SfxManifest.Parse(@"{""version"":1}"));
            Assert.Throws<FormatException>(() => SfxManifest.Parse(@"{""version"":1,""effects"":""x""}"));
            Assert.Throws<FormatException>(() => SfxManifest.Parse("[]"));
        }
    }
}
