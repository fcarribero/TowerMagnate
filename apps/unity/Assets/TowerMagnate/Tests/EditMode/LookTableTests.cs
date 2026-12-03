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

        [Test]
        public void EveryKindFindsItsSubjectsInThePeopleAtlas()
        {
            var table = NewTable();
            foreach (var kind in new[] { "officeWorker", "resident", "hotelGuest", "customer", "audience", "partyGuest", "maid", "police", "vip", "weddingGuest", "prospect", "builder", "staff", "courier", "child", "cleaner", "doctor" })
            {
                for (var id = 1; id <= 40; id++)
                {
                    table.IndexOf(id, kind, id % 2 == 0, id % 3 == 0);
                }
            }
            Assert.Greater(table.Count, 0);
        }

        [Test]
        public void GpuStructIs48Bytes()
        {
            Assert.AreEqual(48, Marshal.SizeOf<PersonLookGpu>());
        }
    }
}
