using System;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class PersonFramesTests
    {
        /// <summary>floorSprite's frame (1 or 2) for a column, as elevatorPlan.ts computes it.</summary>
        static int WebWalkFrame(double column) => (int)(Math.Floor(column * 2) % 2) + 1;

        /// <summary>idlePhase of peopleLayer.ts.</summary>
        static int WebIdlePhase(string id)
        {
            var hash = 0;
            foreach (var character in id) hash = (hash * 31 + character) % 1009;
            return hash;
        }

        [Test]
        public void BuildersStandOffTheirColumnByTheirId()
        {
            foreach (var id in new uint[] { 0, 7, 12, 99, 1009, 54321, 4_000_000_000, uint.MaxValue })
            {
                // crewShift of peopleLayer.ts.
                var web = ((WebIdlePhase("p" + id) % 5) - 2) * 0.3;
                Assert.AreEqual(web, PeopleFrameBuilder.CrewShift("builder", id), 1e-6, "p" + id);
                Assert.AreEqual(0f, PeopleFrameBuilder.CrewShift("customer", id), "p" + id);
            }
        }

        [Test]
        public void WalkFrameFollowsTheDrawnColumn()
        {
            for (var column = 0.0; column < 300; column += 0.0625)
            {
                // The animation clock and the id do not change a walk frame.
                foreach (var ms in new[] { 0.0, 199.0, 777.5, 4_000_000.0 })
                {
                    Assert.AreEqual(PersonFrames.Walk + WebWalkFrame(column) - 1, PersonFrames.Frame(true, false, column, ms, 17), "column " + column + " at " + ms);
                }
            }
            Assert.AreEqual(PersonFrames.Walk, PersonFrames.Frame(true, false, 12.0, 0, 1));
            Assert.AreEqual(PersonFrames.Walk + 1, PersonFrames.Frame(true, false, 12.5, 0, 1));
            Assert.AreEqual(PersonFrames.Walk + 1, PersonFrames.Frame(true, false, 12.99, 0, 1));
            Assert.AreEqual(PersonFrames.Walk, PersonFrames.Frame(true, false, 13.0, 0, 1));
        }

        [Test]
        public void IdleFramesAlternateFromEachPersonsPhase()
        {
            foreach (var id in new uint[] { 0, 7, 12, 99, 1009, 54321, 4_000_000_000 })
            {
                var phase = WebIdlePhase("p" + id);
                Assert.AreEqual(phase, PersonFrames.IdlePhase(id), "p" + id);
                for (var ms = 0.0; ms < 3000; ms += 125)
                {
                    var tick = (long)Math.Floor(ms / PersonFrames.IdleFrameMs) + phase;
                    Assert.AreEqual(PersonFrames.Idle + (int)(tick % 2), PersonFrames.Frame(false, true, 40.25, ms, id), "p" + id + " at " + ms);
                }
            }
            // p7: (112 * 31 + 55) % 1009.
            Assert.AreEqual(500, PersonFrames.IdlePhase(7));
        }

        [Test]
        public void StillPeopleWhoAreNotIdleStand()
        {
            Assert.AreEqual(PersonFrames.Stand, PersonFrames.Frame(false, false, 40.5, 1234, 3));
        }
    }
}
