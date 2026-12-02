using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of energy.ts.</summary>
    public static class Energy
    {
        public const double MinEnergy = Balance.MinEnergyLevel * Balance.EnergyUnit;
        public const double MaxEnergy = Balance.MaxEnergyLevel * Balance.EnergyUnit;

        /// <summary>Spread of the logistic curve that turns a draw into an energy level.</summary>
        private const double EnergySpread = 1.1;
        private const double EnergyCentre = 5.5;
        private const double SeedRange = 4294967296.0;

        /// <summary>
        /// The energy level a person is born with, from the one draw that also picks their name. The log
        /// odds of a uniform draw follow a logistic curve, so levels 5 and 6 are far more likely than 1
        /// or 10 (about 22% each against 3%).
        /// </summary>
        public static double BaseEnergy(double nameSeed)
        {
            var u = (JsMath.ToUint32(nameSeed) + 0.5) / SeedRange;
            var level = JsMath.Round(EnergyCentre + EnergySpread * DetMath.Log(u / (1 - u)));
            return JsMath.Min(Balance.MaxEnergyLevel, JsMath.Max(Balance.MinEnergyLevel, level)) * Balance.EnergyUnit;
        }

        public static double StartingEnergy(string kind, double nameSeed) => BaseEnergy(nameSeed);

        /// <summary>The whole level 1 to 10 the route choice sees.</summary>
        public static double EnergyLevelOf(PersonPool pool, int slot)
        {
            var energy = pool.Energy[slot];
            return JsMath.Min(Balance.MaxEnergyLevel, JsMath.Max(Balance.MinEnergyLevel, JsMath.Round(energy / Balance.EnergyUnit)));
        }

        public static void DrainEnergy(PersonPool pool, int slot, double amount)
        {
            pool.Energy[slot] = JsMath.Max(MinEnergy, pool.Energy[slot] - amount);
        }

        private static double KindCode(string kind) => Array.IndexOf(Shared.People.PersonKinds, kind);

        private static readonly HashSet<double> WorkerKinds = new HashSet<double>
        {
            KindCode("officeWorker"),
            KindCode("staff"),
            KindCode("maid"),
            KindCode("police"),
            KindCode("builder"),
            KindCode("cleaner"),
            KindCode("doctor"),
        };

        private static readonly HashSet<double> RestingKinds = new HashSet<double>
        {
            KindCode("resident"),
            KindCode("hotelGuest"),
        };

        private static readonly double Resident = KindCode("resident");

        /// <summary>What a person of each kind code does at rest: 1 works, 2 rests, 0 neither. Kind codes are small whole numbers.</summary>
        private static readonly byte[] RestRule = RestRuleTable();

        private static byte[] RestRuleTable()
        {
            var table = new byte[Shared.People.PersonKinds.Length];
            for (var code = 0; code < table.Length; code++)
            {
                if (WorkerKinds.Contains(code)) table[code] = 1;
                else if (RestingKinds.Contains(code)) table[code] = 2;
            }
            return table;
        }

        private static byte RestRuleOf(double kind)
        {
            if (kind >= 0 && kind < RestRule.Length && kind == Math.Floor(kind)) return RestRule[(int)kind];
            return WorkerKinds.Contains(kind) ? (byte)1 : RestingKinds.Contains(kind) ? (byte)2 : (byte)0;
        }

        /// <summary>
        /// One step of a person who is not on a trip, so inside a unit. Workers keep losing energy with
        /// the work; residents and guests get it back quickly, up to their own level.
        /// </summary>
        public static void RestEnergy(PersonPool pool, int slot)
        {
            var rule = RestRuleOf(pool.Kind[slot]);
            if (rule == 1)
            {
                DrainEnergy(pool, slot, Balance.EnergyWorkerIdleDrain);
            }
            else if (rule == 2)
            {
                var own = BaseEnergy(pool.NameSeed[slot]);
                var energy = pool.Energy[slot];
                if (energy < own) pool.Energy[slot] = JsMath.Min(own, energy + Balance.EnergyHomeRestore);
            }
        }

        /// <summary>A rested resident steps out of the condo with less energy than their own level.</summary>
        public static void LeaveHome(PersonPool pool, int slot)
        {
            if (pool.Kind[slot] != Resident) return;
            var own = BaseEnergy(pool.NameSeed[slot]);
            if (pool.Energy[slot] >= own)
            {
                pool.Energy[slot] = JsMath.Max(MinEnergy, own - Balance.EnergyResidentExitLoss * Balance.EnergyUnit);
            }
        }

        /// <summary>The 03:00 reset: everybody starts the day with their own level.</summary>
        public static void ResetEnergy(PersonPool pool)
        {
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                pool.Energy[slot] = BaseEnergy(pool.NameSeed[slot]);
            }
        }
    }
}
