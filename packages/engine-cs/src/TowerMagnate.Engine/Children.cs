using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Who lives in a condo: adults and children, at least one adult, at most 3 people in all.</summary>
    public sealed class CondoHousehold
    {
        public CondoHousehold(double adults, double children)
        {
            Adults = adults;
            Children = children;
        }

        public double Adults { get; }
        public double Children { get; }
    }

    /// <summary>Slots of the adults of each home, by home unit, and of each guardian's children.</summary>
    public sealed class HouseholdIndex
    {
        public HouseholdIndex(
            Dictionary<double, int> guardianOfHome,
            Dictionary<int, List<int>> childrenOfGuardian,
            List<int> guardianOrder,
            List<int> orphans)
        {
            GuardianOfHome = guardianOfHome;
            ChildrenOfGuardian = childrenOfGuardian;
            GuardianOrder = guardianOrder;
            Orphans = orphans;
        }

        /// <summary>The designated guardian of each home: its adult with the lowest id (the first slot). Look-up only.</summary>
        public Dictionary<double, int> GuardianOfHome { get; }

        /// <summary>Slots of the children each guardian slot looks after, in increasing id. Look-up only.</summary>
        public Dictionary<int, List<int>> ChildrenOfGuardian { get; }

        /// <summary>The guardian slots that have children, in the order the TS map was filled; use it to iterate.</summary>
        public List<int> GuardianOrder { get; }

        /// <summary>Children whose home has no adult, who leave with their household.</summary>
        public List<int> Orphans { get; }
    }

    /// <summary>Port of children.ts.</summary>
    public static class Children
    {
        /// <summary>Stored code of the child kind.</summary>
        public static readonly double ChildKind = Array.IndexOf(Shared.People.PersonKinds, "child");
        private static readonly double ResidentKind = Array.IndexOf(Shared.People.PersonKinds, "resident");
        private static readonly double ProspectKind = Array.IndexOf(Shared.People.PersonKinds, "prospect");

        private static uint Mix(double value)
        {
            unchecked
            {
                var hash = JsMath.ToUint32(value);
                hash ^= hash >> 16;
                hash *= 0x85ebca6bu;
                hash ^= hash >> 13;
                hash *= 0xc2b2ae35u;
                hash ^= hash >> 16;
                return hash;
            }
        }

        /// <summary>An independent number in [0, 1) for each (unit, step, trait); it never touches the RNG stream.</summary>
        private static double UnitFloat(double unitNumber, double step, double trait)
        {
            // mix(unitNumber ^ 0x5bd1e995) + Math.imul(step + 1, 0x9e3779b1) + trait, as doubles.
            var inner = Mix(JsMath.ToInt32(unitNumber) ^ 0x5bd1e995);
            var imul = JsMath.Imul(JsMath.ToInt32(step + 1), unchecked((int)0x9e3779b1u));
            var hash = Mix(inner + (double)imul + trait);
            return hash / 4294967296.0;
        }

        /// <summary>
        /// Rolls the household of the condo whose buyers are sent at `step`: 1, 2 or 3 people by
        /// CONDO_HOUSEHOLD_SIZES. One person is an adult, three are two adults and a child, and two are
        /// two adults or, with CONDO_PAIR_CHILD_CHANCE, an adult and a child. Pure: the same unit and step
        /// always give the same household, and the simulation RNG is not drawn from.
        /// </summary>
        public static CondoHousehold RollCondoHousehold(double unitNumber, double step)
        {
            double total = 0;
            foreach (var weight in Balance.CondoHouseholdSizes) total += weight;
            var pick = UnitFloat(unitNumber, step, 1) * total;
            double size = 1;
            for (var index = 0; index < Balance.CondoHouseholdSizes.Length; index++)
            {
                pick -= Balance.CondoHouseholdSizes[index];
                if (pick < 0)
                {
                    size = index + 1;
                    break;
                }
            }
            if (size == 1) return new CondoHousehold(1, 0);
            if (size == 2)
            {
                var withChild = UnitFloat(unitNumber, step, 2) < Balance.CondoPairChildChance;
                return withChild ? new CondoHousehold(1, 1) : new CondoHousehold(2, 0);
            }
            return new CondoHousehold(size - Balance.CondoTrioChildren, Balance.CondoTrioChildren);
        }

        /// <summary>A name seed for a child, derived from the unit and step so no RNG draw is spent.</summary>
        public static double ChildNameSeed(double unitNumber, double step, double index)
        {
            var a = unchecked((int)Mix(unitNumber));
            var b = JsMath.Imul(JsMath.ToInt32(step + 1), unchecked((int)0x85ebca6bu));
            var c = JsMath.Imul(JsMath.ToInt32(index + 1), unchecked((int)0xc2b2ae35u));
            return Mix(a ^ b ^ c);
        }

        public static bool IsChild(PersonPool pool, int slot) => pool.Kind[slot] == ChildKind;

        /// <summary>
        /// Finds every child's guardian in one pass. The guardian is the adult of the child's home with
        /// the lowest person id, a resident or a prospect still walking in; when that adult stays home the
        /// child stays home, and when that adult goes out the child goes too.
        /// </summary>
        public static HouseholdIndex IndexHouseholds(PersonPool pool)
        {
            var guardianOfHome = new Dictionary<double, int>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var kind = pool.Kind[slot];
                if (kind != ResidentKind && kind != ProspectKind) continue;
                var home = pool.HomeUnit[slot];
                if (!guardianOfHome.ContainsKey(home)) guardianOfHome[home] = slot;
            }
            var childrenOfGuardian = new Dictionary<int, List<int>>();
            var guardianOrder = new List<int>();
            var orphans = new List<int>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] != ChildKind) continue;
                if (!guardianOfHome.TryGetValue(pool.HomeUnit[slot], out var guardian))
                {
                    orphans.Add(slot);
                    continue;
                }
                if (childrenOfGuardian.TryGetValue(guardian, out var list))
                {
                    list.Add(slot);
                }
                else
                {
                    childrenOfGuardian[guardian] = new List<int> { slot };
                    guardianOrder.Add(guardian);
                }
            }
            return new HouseholdIndex(guardianOfHome, childrenOfGuardian, guardianOrder, orphans);
        }

        /// <summary>The guardian slot of a child, or -1 when the home has no adult.</summary>
        public static int GuardianSlotOf(PersonPool pool, int slot)
        {
            var home = pool.HomeUnit[slot];
            for (var candidate = 0; candidate < pool.Id.Count; candidate++)
            {
                var kind = pool.Kind[candidate];
                if ((kind == ResidentKind || kind == ProspectKind) && pool.HomeUnit[candidate] == home)
                {
                    return candidate;
                }
            }
            return -1;
        }

        private sealed class CachedIndex
        {
            public CachedIndex(double step, double length, double nextId, HouseholdIndex index)
            {
                Step = step;
                Length = length;
                NextId = nextId;
                Index = index;
            }

            public double Step { get; }
            public double Length { get; }
            public double NextId { get; }
            public HouseholdIndex Index { get; }
        }

        private static readonly ConditionalWeakTable<PersonPool, CachedIndex> Cache = new ConditionalWeakTable<PersonPool, CachedIndex>();

        /// <summary>`IndexHouseholds` kept for the pool of one step; it is rebuilt when anyone is added or removed.</summary>
        public static HouseholdIndex HouseholdIndexOf(PersonPool pool, double step)
        {
            if (Cache.TryGetValue(pool, out var cached) &&
                cached.Step == step &&
                cached.Length == pool.Id.Count &&
                cached.NextId == pool.NextId)
            {
                return cached.Index;
            }
            var index = IndexHouseholds(pool);
            Cache.Remove(pool);
            Cache.Add(pool, new CachedIndex(step, pool.Id.Count, pool.NextId, index));
            return index;
        }
    }
}
