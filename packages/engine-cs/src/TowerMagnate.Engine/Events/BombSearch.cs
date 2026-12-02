using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/bomb-search.ts. The state class of the same name is Shared.BombSearch.</summary>
    public static class BombSearch
    {
        private static string Key(double number) => JsNumber.ToJsString(number);

        private static bool HoldsUnitOtherThanLobby(TowerState state, double level)
        {
            if (!state.Grid.Levels.TryGetValue(Key(level), out var row)) return false;
            return row.Occupants.Any(span =>
                span.Occupant is UnitOccupant unit &&
                !(state.Units.TryGetValue(unit.Id, out var found) && found.Type == "lobby"));
        }

        private static List<double> SearchableLevels(TowerState state, double bombLevel)
        {
            var levels = new List<double>();
            for (var level = Levels.LowestBuildableLevel; level <= Levels.TopFloorLevel; level++)
            {
                if (level == 0) continue;
                if (level == bombLevel || HoldsUnitOtherThanLobby(state, level)) levels.Add(level);
            }
            return levels;
        }

        /// <summary>One game minute for every 4 columns with structure, at least one minute.</summary>
        public static double SearchSteps(GridState grid, double level)
        {
            var columns = Guards.StructureOfLevel(grid, level).Columns;
            return Balance.SearchStepsPerMinute * JsMath.Max(1, Math.Ceiling(columns / Balance.SearchColumnsPerMinute));
        }

        private static double? NearestUnsearched(Shared.BombSearch search, double person, double from)
        {
            var skipped = search.Unreachable.TryGetValue(Key(person), out var list) ? list : new List<double>();
            var origin = Levels.LevelToIndex(from);
            double? best = null;
            var bestDistance = double.PositiveInfinity;
            foreach (var entry in search.Levels.Entries)
            {
                var level = double.Parse(entry.Key, System.Globalization.CultureInfo.InvariantCulture);
                if (entry.Value != "unsearched" || skipped.Contains(level)) continue;
                var distance = Math.Abs(Levels.LevelToIndex(level) - origin);
                var higherOnTie = best != null && level > best.Value;
                if (distance < bestDistance || (distance == bestDistance && higherOnTie))
                {
                    best = level;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static void BeginSearching(StepContext context, Shared.BombSearch search, double person, double level)
        {
            var endStep = context.State.Step + SearchSteps(context.State.Grid, level);
            search.Guards.Set(Key(person), new SearchingGuard { Level = level, EndStep = endStep });
        }

        private static void ReleaseLevel(Shared.BombSearch search, double person, double level, bool unreachable)
        {
            search.Levels.Set(Key(level), "unsearched");
            Guards.Forget(search.Guards, person);
            if (unreachable)
            {
                if (!search.Unreachable.TryGetValue(Key(person), out var list))
                {
                    list = new List<double>();
                    search.Unreachable.Set(Key(person), list);
                }
                list.Add(level);
            }
        }

        /// <summary>
        /// The guard takes the nearest free level and goes there. A level it cannot reach is released and
        /// remembered, and it picks again in the same step. With nothing left it returns to the office.
        /// </summary>
        private static void PickLevel(StepContext context, Shared.BombSearch search, int slot)
        {
            var state = context.State;
            var person = state.People.Id[slot];
            for (;;)
            {
                var next = NearestUnsearched(search, person, state.People.Level[slot]);
                if (next == null)
                {
                    Guards.Forget(search.Guards, person);
                    Guards.SendGuardHome(context, slot);
                    return;
                }
                var level = next.Value;
                search.Levels.Set(Key(level), "taken");
                if (state.People.Level[slot] == level)
                {
                    BeginSearching(context, search, person, level);
                    return;
                }
                var leftmost = Guards.StructureOfLevel(state.Grid, level).Leftmost;
                if (leftmost != null && Guards.SendGuard(context, slot, new TrekPlace(level, leftmost.Value)))
                {
                    search.Guards.Set(Key(person), new SearchingGuard { Level = level, EndStep = null });
                    return;
                }
                ReleaseLevel(search, person, level, true);
            }
        }

        /// <summary>Starts the search after the player refuses or the decision times out (events 4.4).</summary>
        public static void StartBombSearch(StepContext context, BombThreat bomb, double bombLevel)
        {
            var levels = new JsRecord<string>();
            foreach (var level in SearchableLevels(context.State, bombLevel)) levels.Set(Key(level), "unsearched");
            var search = new Shared.BombSearch
            {
                BombLevel = bombLevel,
                Levels = levels,
                Guards = new JsRecord<SearchingGuard>(),
                Unreachable = new JsRecord<List<double>>(),
            };
            bomb.Search = search;
            foreach (var slot in Guards.GuardSlots(context.State.People)) PickLevel(context, search, slot);
        }

        private static List<double> GuardNumbers(Shared.BombSearch search)
        {
            var numbers = search.Guards.Keys.Select(key => double.Parse(key, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            JsArray.StableSort(numbers, (a, b) => a.CompareTo(b));
            return numbers;
        }

        /// <summary>Starts the search of guards that have arrived; a guard whose trip failed picks again.</summary>
        private static void SettleArrivals(StepContext context, Shared.BombSearch search)
        {
            var pool = context.State.People;
            foreach (var person in GuardNumbers(search))
            {
                if (!search.Guards.TryGetValue(Key(person), out var guard) || guard.EndStep != null) continue;
                var slot = People.SlotOfPerson(pool, person);
                if (slot < 0)
                {
                    ReleaseLevel(search, person, guard.Level, false);
                }
                else if (Guards.IsStandingOn(pool, slot, guard.Level))
                {
                    BeginSearching(context, search, person, guard.Level);
                }
                else if (!Trek.IsOnTrek(pool, slot))
                {
                    ReleaseLevel(search, person, guard.Level, true);
                    PickLevel(context, search, slot);
                }
            }
        }

        /// <summary>Events phase item 8: levels whose search ends at this step, guards in increasing id.</summary>
        public static void RunBombSearch(StepContext context, BombThreat bomb)
        {
            var search = bomb.Search;
            if (search == null) return;
            SettleArrivals(context, search);
            foreach (var person in GuardNumbers(search))
            {
                if (!search.Guards.TryGetValue(Key(person), out var guard) || guard.EndStep != context.State.Step) continue;
                search.Levels.Set(Key(guard.Level), "searched");
                Guards.Forget(search.Guards, person);
                if (guard.Level == search.BombLevel)
                {
                    context.Events.AddRange(News.EmitNews(context.State, "news.bombFound", new NewsTarget { EventId = bomb.Id }));
                    Decisions.EndDisaster(context, bomb.Id);
                    return;
                }
                var slot = People.SlotOfPerson(context.State.People, person);
                if (slot >= 0) PickLevel(context, search, slot);
            }
        }
    }
}
