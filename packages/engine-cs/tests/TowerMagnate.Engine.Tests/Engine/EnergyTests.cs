using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class EnergyTests
    {
        [Fact(DisplayName = "draws levels 5 and 6 much more often than 1 or 10")]
        public void DrawsMiddleLevels()
        {
            var counts = new double[11];
            for (double seed = 0; seed < 20_000; seed++)
            {
                counts[(int)(Energy.BaseEnergy(Math.Floor(seed / 20_000 * 4294967296.0)) / 1_000)] += 1;
            }
            Assert.True(counts[5] + counts[6] > counts[1] * 6);
            Assert.True(counts[5] + counts[6] > counts[10] * 6);
            Assert.True(counts[1] > 0);
            Assert.True(counts[10] > 0);
        }

        [Fact(DisplayName = "keeps createPersonPool empty of energy")]
        public void KeepsPoolEmptyOfEnergy()
        {
            Assert.Empty(People.CreatePersonPool().Energy);
        }

        // The TS tests build a tower and call addPerson (Task 8 and 15). Here the one slot the energy
        // functions read is added by hand, with the starting energy addPerson would give.
        private static (PersonPool Pool, int Slot) Pool(string kind)
        {
            var pool = new PersonPool();
            const double nameSeed = 123456789;
            pool.Id.Add(1);
            pool.Kind.Add(Array.IndexOf(Shared.People.PersonKinds, kind));
            pool.NameSeed.Add(nameSeed);
            pool.Energy.Add(Energy.StartingEnergy(kind, nameSeed));
            return (pool, 0);
        }

        [Fact(DisplayName = "wears down a worker inside a unit")]
        public void WearsDownWorker()
        {
            var (people, slot) = Pool("officeWorker");
            var before = people.Energy[slot];
            Energy.RestEnergy(people, slot);
            Assert.True(people.Energy[slot] <= before);
        }

        [Fact(DisplayName = "restores a resident at home, up to their own level, after stepping out tired")]
        public void RestoresResident()
        {
            var (people, slot) = Pool("resident");
            var own = people.Energy[slot];
            Energy.LeaveHome(people, slot);
            var tired = people.Energy[slot];
            Assert.True(tired <= own);
            for (var step = 0; step < 5_000; step++) Energy.RestEnergy(people, slot);
            Assert.Equal(own, people.Energy[slot]);
        }

        [Fact(DisplayName = "never goes under level 1 and resets at night")]
        public void NeverUnderLevelOne()
        {
            var (people, slot) = Pool("officeWorker");
            Energy.DrainEnergy(people, slot, 1_000_000);
            Assert.Equal(1_000, people.Energy[slot]);
            Energy.ResetEnergy(people);
            Assert.True(people.Energy[slot] >= 1_000);
        }
    }
}
