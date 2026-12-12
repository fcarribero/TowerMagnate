using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SfxCuesTests
    {
        sealed class Recorder : SfxSink
        {
            public readonly List<string> Log = new List<string>();
            public void PlayOnce(SfxEffect e) => Log.Add("play " + e.Id);
            public void StartLoop(SfxEffect e) => Log.Add("start " + e.Id);
            public void StopLoop(SfxEffect e) => Log.Add("stop " + e.Id);
        }

        static readonly SfxEffect Ding = new SfxEffect("elevator-ding", 0.7f, false, "elevator.arrive", null, 500, null);
        static readonly SfxEffect Notice = new SfxEffect("notification", 0.7f, false, "notice.show", null, 1000, null);
        static readonly SfxEffect Build = new SfxEffect("construction", 0.8f, false, "build.place", null, 0, null);
        static readonly SfxEffect Bomb = new SfxEffect("bomb-alarm", 0.8f, true, "event.bomb", "event.bomb.end", 0, 0.5f);
        static readonly SfxEffect Fire = new SfxEffect("fire-alarm", 0.8f, true, "event.fire", "event.fire.end", 0, 0.5f);

        static SfxCues Make() => new SfxCues(new[] { Ding, Notice, Build, Bomb, Fire });

        static void Batch(SfxCues cues, double now, SfxSink sink, params string[] triggers)
        {
            foreach (var t in triggers) cues.Add(t);
            cues.Flush(now, sink);
        }

        [Test]
        public void OneShotsOnTheSameTriggerAreVariantsPickedAtRandom()
        {
            var variants = new[]
            {
                new SfxEffect("dawn-01", 0.7f, false, "day.dawn", null, 0, null),
                new SfxEffect("dawn-02", 0.7f, false, "day.dawn", null, 0, null),
                new SfxEffect("dawn-03", 0.7f, false, "day.dawn", null, 0, null),
            };
            var cues = new SfxCues(variants, new System.Random(4));
            var sink = new Recorder();
            for (var day = 0; day < 60; day++) Batch(cues, day * 1000, sink, "day.dawn", "day.dawn");
            Assert.AreEqual(60, sink.Log.Count);
            foreach (var effect in variants) CollectionAssert.Contains(sink.Log, "play " + effect.Id);
        }

        [Test]
        public void EachTriggerSoundsOncePerBatch()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "build.place", "build.place", "build.place");
            CollectionAssert.AreEqual(new[] { "play construction" }, sink.Log);
        }

        [Test]
        public void AlarmReplacesTheNoticeInItsBatch()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "notice.show", "event.bomb");
            CollectionAssert.AreEqual(new[] { "start bomb-alarm" }, sink.Log);
            sink.Log.Clear();
            Batch(cues, 5000, sink, "notice.show", "event.fire");
            CollectionAssert.AreEqual(new[] { "start fire-alarm" }, sink.Log);
        }

        [Test]
        public void AlarmAndNoticeInSeparateBatchesBothSound()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "event.bomb");
            Batch(cues, 10, sink, "notice.show");
            CollectionAssert.AreEqual(new[] { "start bomb-alarm", "play notification" }, sink.Log);
        }

        [Test]
        public void MinIntervalHoldsOneShots()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 1000, sink, "elevator.arrive");
            Batch(cues, 1400, sink, "elevator.arrive");
            Batch(cues, 1600, sink, "elevator.arrive");
            CollectionAssert.AreEqual(new[] { "play elevator-ding", "play elevator-ding" }, sink.Log);
        }

        [Test]
        public void ASkippedOneShotDoesNotRestartTheInterval()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "elevator.arrive");
            Batch(cues, 400, sink, "elevator.arrive");
            Batch(cues, 500, sink, "elevator.arrive");
            Assert.AreEqual(2, sink.Log.Count);
        }

        [Test]
        public void LoopsStartOnceAndStopOnTheirEndTrigger()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "event.bomb");
            Batch(cues, 10, sink, "event.bomb");
            Batch(cues, 20, sink, "event.bomb.end");
            Batch(cues, 30, sink, "event.bomb.end");
            Batch(cues, 40, sink, "event.bomb");
            CollectionAssert.AreEqual(new[] { "start bomb-alarm", "stop bomb-alarm", "start bomb-alarm" }, sink.Log);
        }

        [Test]
        public void ClearLoopsStopsEveryLoop()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "event.bomb", "event.fire");
            sink.Log.Clear();
            cues.ClearLoops(sink);
            CollectionAssert.AreEquivalent(new[] { "stop bomb-alarm", "stop fire-alarm" }, sink.Log);
            sink.Log.Clear();
            cues.ClearLoops(sink);
            CollectionAssert.IsEmpty(sink.Log);
            Batch(cues, 10, sink, "event.bomb");
            CollectionAssert.AreEqual(new[] { "start bomb-alarm" }, sink.Log);
        }

        [Test]
        public void UnknownTriggersAreIgnored()
        {
            var cues = Make();
            var sink = new Recorder();
            Batch(cues, 0, sink, "hotel.morning");
            CollectionAssert.IsEmpty(sink.Log);
        }
    }

    public sealed class SfxGainTests
    {
        [Test]
        public void MasterIsZeroWhenMuted() => Assert.AreEqual(0f, SfxGain.Master(true, 70));

        [Test]
        public void MasterIsTheVolumeOverAHundred() => Assert.AreEqual(0.7f, SfxGain.Master(false, 70), 1e-6f);

        [Test]
        public void DuckTakesTheLowestLevel() => Assert.AreEqual(0.3f, SfxGain.Duck(new[] { 0.5f, 0.3f, 0.8f }), 1e-6f);

        [Test]
        public void DuckIsOneWithNoActiveLevels() => Assert.AreEqual(1f, SfxGain.Duck(new float[0]));
    }
}
