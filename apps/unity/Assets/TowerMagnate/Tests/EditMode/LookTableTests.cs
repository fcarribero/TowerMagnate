using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LookTableTests
    {
        static LookTable NewTable() => new LookTable(TestCatalog.Instance);

        [Test]
        public void SameKeyGivesTheSameIndex()
        {
            var table = NewTable();
            var first = table.IndexOf(7, "resident", false, false);
            var other = table.IndexOf(8, "resident", false, false);
            Assert.AreNotEqual(first, other);
            Assert.AreEqual(first, table.IndexOf(7, "resident", false, false));
            Assert.AreEqual(2, table.Count);
        }

        [Test]
        public void CarryingGivesANewEntry()
        {
            var table = NewTable();
            var plain = table.IndexOf(7, "staff", false, false);
            var carrying = table.IndexOf(7, "staff", true, false);
            var uniform = table.IndexOf(7, "staff", false, true);
            Assert.AreEqual(3, new System.Collections.Generic.HashSet<int> { plain, carrying, uniform }.Count);
            Assert.AreEqual(3, table.Count);
        }

        [Test]
        public void VersionBumpsOnlyOnAppend()
        {
            var table = NewTable();
            Assert.AreEqual(0, table.Version);
            table.IndexOf(1, "maid", false, false);
            var version = table.Version;
            Assert.Greater(version, 0);
            table.IndexOf(1, "maid", false, false);
            Assert.AreEqual(version, table.Version);
            table.IndexOf(2, "maid", false, false);
            Assert.Greater(table.Version, version);
        }

        [Test]
        public void EntryCarriesTheLookAndTheStandFrameOfEachSubject()
        {
            var table = NewTable();
            var catalog = TestCatalog.Instance;
            var index = table.IndexOf(12, "police", false, true);
            var look = PersonLook.Compute("p12", "police", false, true);
            var entry = table.Entries[index];
            Assert.AreEqual(look.Skin, entry.skin);
            Assert.AreEqual(look.Pants, entry.pants);
            Assert.AreEqual(look.ScaleX, entry.scaleX);
            Assert.AreEqual(look.ScaleY, entry.scaleY);
            Assert.AreEqual((uint)catalog.PeopleFrames(look.PantsSubject).Index, entry.pantsFrame);
            Assert.AreEqual((uint)catalog.PeopleFrames(look.FixedSubject).Index, entry.fixedFrame);
        }

        static readonly string[] Kinds = { "officeWorker", "resident", "hotelGuest", "customer", "audience", "partyGuest", "maid", "police", "vip", "weddingGuest", "prospect", "builder", "staff", "courier", "child", "cleaner", "doctor" };

        [Test]
        public void EveryKindCarryingOutfitAndModelResolvesToRealSubjects()
        {
            var catalog = TestCatalog.Instance;
            foreach (var kind in Kinds)
            {
                foreach (var carrying in new[] { false, true })
                {
                    foreach (var uniform in new[] { false, true })
                    {
                        var models = new System.Collections.Generic.HashSet<string>();
                        for (var id = 1; id <= 200; id++)
                        {
                            var look = PersonLook.Compute("p" + id, kind, carrying, uniform);
                            models.Add(look.Model);
                            foreach (var subject in new[] { look.PantsSubject, look.ShirtSubject, look.SkinSubject, look.HairSubject, look.FixedSubject })
                            {
                                Assert.IsFalse(catalog.PeopleFrames(subject).IsNone, subject + " for " + kind + " carrying " + carrying + " uniform " + uniform);
                            }
                        }
                        var expected = kind == "maid" || kind == "cleaner" ? 1 : 2;
                        Assert.AreEqual(expected, models.Count, kind + " models");
                    }
                }
            }
            var table = NewTable();
            for (var id = 1; id <= 40; id++)
            {
                foreach (var kind in Kinds) table.IndexOf(id, kind, id % 2 == 0, id % 3 == 0);
            }
            Assert.AreEqual(0, table.FallbackCount);
            Assert.IsEmpty(table.Problems);
        }

        [Test]
        public void UnknownKindFallsBackToCustomerAndIsCountedOnce()
        {
            var table = NewTable();
            var first = table.IndexOf(1, "alien", false, false);
            table.IndexOf(2, "alien", false, false);
            table.IndexOf(3, "alien", true, false);
            var expected = PersonLook.Compute("p1", "customer", false, false);
            Assert.AreEqual(expected.Shirt, table.Entries[first].shirt);
            Assert.AreEqual(1, table.Problems.Count);
            Assert.AreEqual(3, table.FallbackCount);
        }

        [Test]
        public void ComputeDoesNotThrowOnUnknownKind()
        {
            Assert.DoesNotThrow(() => PersonLook.Compute("p1", "alien", false, false));
            Assert.AreEqual(PersonLook.Compute("p5", "customer", false, false).Shirt, PersonLook.Compute("p5", "alien", false, true).Shirt);
        }

        [Test]
        public void KindChangeOnTheSameIdGivesANewEntry()
        {
            var table = NewTable();
            var prospect = table.IndexOf(9, "prospect", false, false);
            var resident = table.IndexOf(9, "resident", false, false);
            Assert.AreNotEqual(prospect, resident);
            Assert.AreEqual(resident, table.IndexOf(9, "resident", false, false));
        }

        [Test]
        public void GrowthKeepsEarlierEntries()
        {
            var table = NewTable();
            var first = table.IndexOf(1, "resident", false, false);
            var before = table.Entries[first];
            for (var id = 2; id <= 700; id++) table.IndexOf(id, "resident", false, false);
            Assert.AreEqual(700, table.Count);
            Assert.Greater(table.Entries.Length, 256);
            Assert.AreEqual(before.shirt, table.Entries[first].shirt);
            Assert.AreEqual(before.fixedFrame, table.Entries[first].fixedFrame);
            Assert.AreEqual(first, table.IndexOf(1, "resident", false, false));
        }

        [Test]
        public void ResetBumpsGenerationClearsEntriesAndKeepsCapacity()
        {
            var table = NewTable();
            for (var id = 1; id <= 700; id++) table.IndexOf(id, "resident", false, false);
            var capacity = table.Entries.Length;
            Assert.AreEqual(0, table.Generation);
            table.Reset();
            Assert.AreEqual(1, table.Generation);
            Assert.AreEqual(0, table.Count);
            Assert.AreEqual(capacity, table.Entries.Length);
            Assert.AreEqual(0, table.IndexOf(5, "resident", false, false));
            Assert.AreEqual(1, table.Count);
        }

        [Test]
        public void ResetLeavesTheArrayOfEarlierFramesAsItWas()
        {
            var table = NewTable();
            var index = table.IndexOf(7, "resident", false, false);
            var published = table.Entries;
            var before = published[index];
            table.Reset();
            table.IndexOf(9, "maid", false, true);
            Assert.AreNotSame(published, table.Entries);
            Assert.AreEqual(before.shirt, published[index].shirt);
            Assert.AreEqual(before.fixedFrame, published[index].fixedFrame);
        }

        [Test]
        public void ShouldResetPastTheLargerOfFloorAndThreeTimesLivePeople()
        {
            var table = NewTable();
            for (var id = 1; id <= 4096; id++) table.IndexOf(id, "resident", false, false);
            Assert.IsFalse(table.ShouldReset(0));
            Assert.IsFalse(table.ShouldReset(1365));
            table.IndexOf(5000, "resident", false, false);
            Assert.IsTrue(table.ShouldReset(0));
            Assert.IsTrue(table.ShouldReset(1365));
            Assert.IsFalse(table.ShouldReset(1366));
        }

        [Test]
        public void GpuStructIs48Bytes()
        {
            Assert.AreEqual(48, Marshal.SizeOf<PersonLookGpu>());
        }
    }
}
