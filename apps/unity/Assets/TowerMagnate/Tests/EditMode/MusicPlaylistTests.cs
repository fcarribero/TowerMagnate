using System;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>MusicPlaylist: every track once per round, no track twice in a row.</summary>
    public sealed class MusicPlaylistTests
    {
        [Test]
        public void ARoundPlaysEveryTrackOnce()
        {
            var playlist = new MusicPlaylist(12, new Random(7));
            var seen = new HashSet<int> { playlist.Current };
            for (var i = 0; i < 11; i++) seen.Add(playlist.Next());
            Assert.AreEqual(12, seen.Count);
            for (var i = 0; i < 12; i++) Assert.IsTrue(seen.Contains(i));
        }

        [Test]
        public void ANewRoundNeverStartsWithTheLastTrack()
        {
            for (var seed = 0; seed < 1000; seed++)
            {
                var playlist = new MusicPlaylist(5, new Random(seed));
                for (var i = 0; i < 4; i++) playlist.Next();
                var last = playlist.Current;
                Assert.AreNotEqual(last, playlist.Next(), "seed " + seed);
            }
        }

        [Test]
        public void PreviousOnTheFirstTrackOfARoundStays()
        {
            var playlist = new MusicPlaylist(4, new Random(3));
            var first = playlist.Current;
            Assert.AreEqual(first, playlist.Previous());
            Assert.AreEqual(first, playlist.Current);
        }

        [Test]
        public void PreviousGoesBackInsideARound()
        {
            var playlist = new MusicPlaylist(6, new Random(11));
            var first = playlist.Current;
            var second = playlist.Next();
            playlist.Next();
            Assert.AreEqual(second, playlist.Previous());
            Assert.AreEqual(first, playlist.Previous());
        }

        [Test]
        public void EmptyPlaylistHasNoCurrent()
        {
            var playlist = new MusicPlaylist(0, new Random(1));
            Assert.AreEqual(0, playlist.Count);
            Assert.AreEqual(-1, playlist.Current);
            Assert.AreEqual(-1, playlist.Next());
            Assert.AreEqual(-1, playlist.Previous());
        }

        [Test]
        public void OneTrackRepeats()
        {
            var playlist = new MusicPlaylist(1, new Random(1));
            Assert.AreEqual(0, playlist.Current);
            Assert.AreEqual(0, playlist.Next());
            Assert.AreEqual(0, playlist.Next());
            Assert.AreEqual(0, playlist.Previous());
        }
    }
}
