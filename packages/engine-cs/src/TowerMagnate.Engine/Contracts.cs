using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of contracts.ts.</summary>
    public static class Contracts
    {
        private const double ContractSalt = 0x636f6e74;

        private static double CountUnits(TowerState state, string type)
        {
            double count = 0;
            foreach (var unit in state.Units.Values) if (unit.Type == type) count += 1;
            return count;
        }

        private static double GoodUnits(TowerState state)
        {
            double count = 0;
            foreach (var unit in state.Units.Values) if (unit.Evaluation == "good") count += 1;
            return count;
        }

        private static double GradedUnits(TowerState state)
        {
            double count = 0;
            foreach (var unit in state.Units.Values) if (unit.Evaluation != null) count += 1;
            return count;
        }

        private static double HotelRooms(TowerState state)
        {
            double count = 0;
            foreach (var unit in state.Units.Values) if (Units.IsHotelRoomType(unit.Type)) count += 1;
            return count;
        }

        /// <summary>Hotel rooms with a stay going on now.</summary>
        private static double RoomsWithGuests(TowerState state)
        {
            double count = 0;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Hotel != null && unit.Hotel.StayEndStep != null) count += 1;
            }
            return count;
        }

        private static double ByStars(double[] table, double stars) =>
            JsMath.IsInteger(stars) && stars >= 0 && stars < table.Length ? table[(int)stars] : 0;

        /// <summary>
        /// Where a contract stands now, in the same unit as its target. Pass the population when it is
        /// already known, so it is not counted again.
        /// </summary>
        public static double ContractProgress(TowerState state, Contract contract, double? population = null)
        {
            switch (contract.Kind)
            {
                case "units":
                    return contract.UnitType == null ? 0 : CountUnits(state, contract.UnitType);
                case "goodGrades":
                    return GoodUnits(state);
                case "population":
                    return population ?? Population.PopulationOf(state).Total;
                case "guests":
                    return RoomsWithGuests(state);
                default:
                    throw new InvalidOperationException("Unknown contract kind " + contract.Kind);
            }
        }

        private static double RoundUp(double value, double step) => Math.Ceiling(value / step) * step;

        /// <summary>The kinds that make sense for this tower now.</summary>
        private static List<string> PossibleKinds(TowerState state)
        {
            var kinds = new List<string> { "units", "population" };
            if (GradedUnits(state) >= 3) kinds.Add("goodGrades");
            if (HotelRooms(state) >= 4) kinds.Add("guests");
            return kinds;
        }

        /// <summary>`roll >>> bits` for a hash value.</summary>
        private static uint Shifted(double roll, int bits) => JsMath.ToUint32(roll) >> bits;

        /// <summary>
        /// A new contract for the tower as it is today, drawn from a hash of the day and the contract
        /// number so it never touches the simulation's random stream. Null when nothing fits.
        /// </summary>
        public static Contract? DrawContract(TowerState state, double id, double day)
        {
            var taken = new HashSet<string>(
                (state.Progress?.Contracts ?? new List<Contract>()).Select(contract => ContractKey(contract.Kind, contract.UnitType)),
                StringComparer.Ordinal);
            var kinds = PossibleKinds(state);
            var unlocked = Shared.Progress.ContractUnitTypes.Where(type => Balance.UnitCatalog[type].UnlockStars <= state.Stars).ToList();
            for (var attempt = 0; attempt < 16; attempt++)
            {
                var roll = Couriers.KeyedHash(ContractSalt, day, id, attempt);
                var kind = kinds[(int)(roll % kinds.Count)];
                var extra = 2 + Shifted(roll, 8) % 4;
                Contract contract;
                if (kind == "units")
                {
                    if (unlocked.Count == 0) continue;
                    var unitType = unlocked[(int)(Shifted(roll, 16) % unlocked.Count)];
                    contract = new Contract
                    {
                        Kind = kind,
                        UnitType = unitType,
                        Target = CountUnits(state, unitType) + extra,
                        Segment = Shared.Progress.ReputationSegmentOf(unitType),
                    };
                }
                else if (kind == "population")
                {
                    var population = Population.PopulationOf(state).Total;
                    contract = new Contract { Kind = kind, Target = RoundUp(population * 1.2 + 50, 50), Segment = null };
                }
                else if (kind == "goodGrades")
                {
                    contract = new Contract { Kind = kind, Target = GoodUnits(state) + extra, Segment = SegmentForGrades(roll) };
                }
                else
                {
                    var target = JsMath.Min(HotelRooms(state), RoomsWithGuests(state) + extra);
                    if (target <= RoomsWithGuests(state)) continue;
                    contract = new Contract { Kind = kind, Target = target, Segment = "hotel" };
                }
                if (taken.Contains(ContractKey(contract.Kind, contract.UnitType))) continue;
                contract.Id = id;
                contract.Reward = ByStars(Shared.Progress.ContractRewardByStars, state.Stars);
                contract.DeadlineStep = (day + Shared.Progress.ContractDays) * Clock.StepsPerDay;
                return contract;
            }
            return null;
        }

        private static readonly string[] GradeSegments = { "business", "residential", "hotel" };

        private static string SegmentForGrades(double roll) => GradeSegments[(int)(Shifted(roll, 24) % GradeSegments.Length)];

        /// <summary>Two contracts with the same key would ask for the same thing.</summary>
        private static string ContractKey(string kind, string? unitType) => kind + ":" + (unitType ?? "");

        /// <summary>
        /// Every day at 00:00 contracts past their deadline end unmet, then empty places fill with new
        /// contracts up to CONTRACTS_ACTIVE.
        /// </summary>
        public static readonly ScheduledHook ContractsHook = new ScheduledHook(
            "contracts",
            HookSchedule.EveryDay(0, 0),
            (context, occurrence) =>
            {
                var state = context.State;
                var progress = Milestones.ProgressOf(state);
                var active = progress.Contracts ?? new List<Contract>();
                var kept = active.Where(contract => contract.DeadlineStep > state.Step).ToList();
                if (kept.Count < active.Count) context.Events.AddRange(News.EmitNews(state, "news.contractFailed"));
                var nextId = progress.NextContractId ?? 1;
                double added = 0;
                progress.Contracts = kept;
                while (progress.Contracts.Count < Shared.Progress.ContractsActive)
                {
                    var contract = DrawContract(state, nextId, occurrence.DayNumber);
                    if (contract == null) break;
                    nextId += 1;
                    added += 1;
                    progress.Contracts = new List<Contract>(progress.Contracts) { contract };
                }
                progress.NextContractId = nextId;
                if (added > 0)
                {
                    context.Events.AddRange(News.EmitNews(state, "news.contractNew", new NewsTarget { Params = new NoticeParams { N = added } }));
                }
            });

        /// <summary>Pays every met contract and says so in one notice with the total.</summary>
        private static void Complete(StepContext context, List<Contract> met)
        {
            var state = context.State;
            double paid = 0;
            foreach (var contract in met)
            {
                paid += Money.CreditMoney(state, "events", contract.Reward);
                if (contract.Segment != null) Reputation.AddReputation(state, contract.Segment, Shared.Progress.ContractReputation);
            }
            var progress = Milestones.ProgressOf(state);
            progress.ContractsDone = (progress.ContractsDone ?? 0) + met.Count;
            context.Events.AddRange(News.EmitNews(state, "news.contractDone", new NewsTarget
            {
                Params = new NoticeParams { Amount = paid, N = met.Count },
            }));
        }

        /// <summary>Once a game hour, a contract whose target is met pays its reward and leaves the list.</summary>
        public static void ContractSystem(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerHour != 0) return;
            var contracts = state.Progress?.Contracts;
            if (contracts == null || contracts.Count == 0) return;
            var met = contracts.Where(contract => ContractProgress(state, contract) >= contract.Target).ToList();
            if (met.Count == 0) return;
            Milestones.ProgressOf(state).Contracts = contracts.Where(contract => !met.Contains(contract)).ToList();
            Complete(context, met);
        }
    }
}
