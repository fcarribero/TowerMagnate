using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The capped people refill of the publish (Task 23, lever b): a publish fills the people only
    /// at PeopleRefill's rate and otherwise copies the last fill, and the frame carries the steps
    /// the people records lerp between.
    /// </summary>
    public sealed class PeopleRefillTests
    {
        const long Second = 1000;

        static RenderFrame Filled(RenderFrame? last, double step)
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var frame = new RenderFrame { Step = step, FromStep = last?.Step ?? step };
            PeopleFrameBuilder.Fill(state, frame, last, new LookTable(TestCatalog.Instance), layout);
            return frame;
        }

        [Test]
        public void FillSpansThePeopleFromTheLastFill()
        {
            var first = Filled(null, 100);
            Assert.AreEqual(100, first.PeopleFromStep);
            Assert.AreEqual(100, first.PeopleStep);

            var copy = new RenderFrame { FromStep = 100, Step = 102 };
            PeopleFrameBuilder.Reuse(copy, first);
            var next = Filled(copy, 105);
            // The records lerp from where the last fill left them (step 100), not from the copy's step.
            Assert.AreEqual(100, next.PeopleFromStep);
            Assert.AreEqual(105, next.PeopleStep);
        }

        [Test]
        public void ReuseCopiesTheLastFillsRecordsLooksAndSpan()
        {
            var first = Filled(null, 100);
            var second = Filled(first, 103);
            var copy = new RenderFrame { FromStep = 103, Step = 104 };
            PeopleFrameBuilder.Reuse(copy, second);

            Assert.AreEqual(second.PeopleCount, copy.PeopleCount);
            Assert.AreNotSame(second.People, copy.People, "each frame keeps its own array");
            for (var index = 0; index < copy.PeopleCount; index++) Assert.AreEqual(second.People[index], copy.People[index]);
            Assert.AreSame(second.Looks, copy.Looks);
            Assert.AreEqual(second.LookCount, copy.LookCount);
            Assert.AreEqual(second.LookGeneration, copy.LookGeneration);
            Assert.AreEqual(100, copy.PeopleFromStep);
            Assert.AreEqual(103, copy.PeopleStep);
            Assert.AreEqual(second.PeopleFill, copy.PeopleFill, "the renderer sees the same fill and skips the upload");
        }

        [Test]
        public void FollowedAndRequesterBitsAreSet()
        {
            var state = MorningStates.Of("vertical-slice");
            var layout = LayoutBuilder.Build(state, 1, null);
            var plain = new RenderFrame { Step = 100, FromStep = 100 };
            PeopleFrameBuilder.Fill(state, plain, null, new LookTable(TestCatalog.Instance), layout);
            Assert.Greater(plain.PeopleCount, 10, "the morning tower has people");
            var both = plain.People[2].id;
            var asking = plain.People[7].id;

            var followed = new FollowedBlock { Version = 4 };
            followed.People.Add(new FollowedEntry { Id = "p" + both, Name = "Ana", Kind = "resident" });
            // A followed person who is not drawn changes nothing.
            followed.People.Add(new FollowedEntry { Id = "p999999", Name = "Nadie", Kind = "resident" });
            var requesters = new RequestersBlock { Version = 9 };
            requesters.PersonIds.Add("p" + asking);
            requesters.PersonIds.Add("p" + both);

            var frame = new RenderFrame { Step = 100, FromStep = 100 };
            PeopleFrameBuilder.Fill(state, frame, null, new LookTable(TestCatalog.Instance), layout, null, followed, requesters);
            Assert.AreEqual(plain.PeopleCount, frame.PeopleCount);
            const uint marks = PersonRecord.FollowedBit | PersonRecord.RequesterBit;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                var record = frame.People[index];
                var expected = record.id == both ? marks : record.id == asking ? (uint)PersonRecord.RequesterBit : 0u;
                Assert.AreEqual(expected, record.bits & marks, "the marks of p" + record.id);
                Assert.AreEqual(plain.People[index].bits, record.bits & ~marks, "the other bits of p" + record.id);
            }

            // Next fill without the people: the marks go.
            followed.People.Clear();
            followed.Version++;
            requesters.PersonIds.Clear();
            requesters.Version++;
            var next = new RenderFrame { Step = 101, FromStep = 100 };
            PeopleFrameBuilder.Fill(state, next, frame, new LookTable(TestCatalog.Instance), layout, null, followed, requesters);
            for (var index = 0; index < next.PeopleCount; index++) Assert.AreEqual(0u, next.People[index].bits & marks, "p" + next.People[index].id);

            // A copy of the last fill (a publish between fills, or one while paused) takes new marks at once.
            followed.People.Add(new FollowedEntry { Id = "p" + asking, Name = "Eva", Kind = "resident" });
            followed.Version++;
            var copy = new RenderFrame { Step = 101, FromStep = 101 };
            PeopleFrameBuilder.Reuse(copy, next, followed, requesters);
            Assert.AreNotEqual(next.PeopleFill, copy.PeopleFill, "the renderer sees new records and uploads them");
            for (var index = 0; index < copy.PeopleCount; index++)
            {
                var record = copy.People[index];
                Assert.AreEqual(record.id == asking ? (uint)PersonRecord.FollowedBit : 0u, record.bits & marks, "the copy's marks of p" + record.id);
                Assert.AreEqual(next.People[index].bits & ~marks, record.bits & ~marks, "the copy's other bits of p" + record.id);
            }
        }

        [Test]
        public void EachFillGetsANewFillNumber()
        {
            var first = Filled(null, 100);
            var second = Filled(first, 101);
            Assert.AreNotEqual(first.PeopleFill, second.PeopleFill);
        }

        [Test]
        public void RefillsEveryThirdPublishWhilePublishesComeFast()
        {
            var refill = new PeopleRefill(Second);
            var fills = 0;
            for (var publish = 0; publish < 30; publish++)
            {
                // 60 publishes a second, all with the same layout.
                if (refill.Due(publish * Second / 60, hasLast: true, layoutChanged: false)) fills++;
            }
            Assert.AreEqual(10, fills);
        }

        [Test]
        public void RefillsEveryPublishOnceTheMaximumWaitPassed()
        {
            var refill = new PeopleRefill(Second);
            var fills = 0;
            for (var publish = 0; publish < 10; publish++)
            {
                // Speed 1: one publish per step, a sixth of a second apart.
                if (refill.Due(publish * Second / 6, hasLast: true, layoutChanged: false)) fills++;
            }
            Assert.AreEqual(10, fills);
        }

        [Test]
        public void RefillsAtOnceWithoutALastFrameOrAfterALayoutChange()
        {
            var refill = new PeopleRefill(Second);
            Assert.IsTrue(refill.Due(0, hasLast: false, layoutChanged: false), "the first publish");
            Assert.IsFalse(refill.Due(1, hasLast: true, layoutChanged: false));
            Assert.IsTrue(refill.Due(2, hasLast: false, layoutChanged: false), "a new tower");
            Assert.IsTrue(refill.Due(3, hasLast: true, layoutChanged: true), "a new layout");
            Assert.IsFalse(refill.Due(4, hasLast: true, layoutChanged: false));
        }
    }
}
