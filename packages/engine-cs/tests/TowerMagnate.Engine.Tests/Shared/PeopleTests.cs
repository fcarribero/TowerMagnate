using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class PeopleTests
    {
        [Fact(DisplayName = "is stored after every older kind, so stored codes stay valid")]
        public void ChildKindIsStoredLast()
        {
            var kinds = Shared.People.PersonKinds;
            // The cleaner and then the doctor came after the child; kinds are only ever added at the end.
            Assert.Equal(kinds.Length - 3, Array.IndexOf(kinds, "child"));
            Assert.Equal(kinds.Length - 2, Array.IndexOf(kinds, "cleaner"));
            Assert.Equal(kinds.Length - 1, Array.IndexOf(kinds, "doctor"));
            Assert.True(Array.IndexOf(kinds, "child") > Array.IndexOf(kinds, "courier"));
            Assert.Equal(0, Array.IndexOf(kinds, "officeWorker"));
            Assert.Equal(1, Array.IndexOf(kinds, "resident"));
        }

        // Dropped from people.test.ts: "is accepted by the protocol schema and packs and unpacks"
        // and the packed uniform outfit part of the police test. They exercise protocol/ (schemas
        // and packed people), which is UI transport and is not ported.

        [Fact(DisplayName = "keeps police in the stored slot of the old guard kind")]
        public void PoliceKeepsGuardSlot()
        {
            Assert.Equal(7, Array.IndexOf(Shared.People.PersonKinds, "police"));
        }

        [Fact(DisplayName = "has household constants that give 1 to 3 people")]
        public void HouseholdConstants()
        {
            Assert.Equal(3, Balance.CondoHouseholdSizes.Length);
            Assert.Equal(1, Balance.CondoTrioChildren);
            Assert.True(System.Math.Abs(0.3 - Balance.CondoPairChildChance) < 0.005);
        }
    }
}
