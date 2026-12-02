using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/fire.ts. The state class of the same name is Shared.Fire.</summary>
    public static class Fire
    {
        private const double RollStepOfDay = Balance.FireRollHour * Calendar.StepsPerHour;

        private static string Key(double number) => JsNumber.ToJsString(number);

        /// <summary>
        /// Units a fire can start in, in increasing unit id: every unit but lobbies and the cathedral
        /// whose bottom level is from 2 to 100 and has enough structure columns.
        /// </summary>
        public static List<Unit> FireCandidates(TowerState state)
        {
            // Only looked up by level, never enumerated.
            var wideLevels = new Dictionary<double, bool>();
            bool IsWide(double level)
            {
                if (!wideLevels.TryGetValue(level, out var wide))
                {
                    wide = Guards.StructureOfLevel(state.Grid, level).Columns >= Balance.FireMinFloorColumns;
                    wideLevels[level] = wide;
                }
                return wide;
            }
            var candidates = state.Units.Values.Where(unit =>
                unit.Type != "lobby" &&
                unit.Type != "cathedral" &&
                unit.Level >= Balance.FireLowestLevel &&
                unit.Level <= Levels.TopFloorLevel &&
                IsWide(unit.Level)).ToList();
            JsArray.StableSort(candidates, (a, b) => Bomb.UnitNumber(a).CompareTo(Bomb.UnitNumber(b)));
            return candidates;
        }

        /// <summary>Lights a level of the fire at `column` (events 5.4) and burns that cell.</summary>
        public static void IgniteLevel(StepContext context, Shared.Fire fire, double level, double column, FireDamage damage)
        {
            fire.Levels.Set(Key(level), new BurningLevel
            {
                IgnitionStep = context.State.Step,
                IgnitionColumn = column,
                Left = new FireFront { X = column, Progress = 0, Out = false },
                Right = new FireFront { X = column, Progress = 0, Out = false },
            });
            FireCells.BurnCell(context.State, level, column, damage);
        }

        private static void ReportDamage(StepContext context, FireDamage damage)
        {
            if (damage.Cells.Count == 0) return;
            if (damage.DestroyedUnit) context.Graph?.Rebuild(context.State);
            context.Events.Add(new DisasterEvent { Step = context.State.Step, Kind = "fire", Cells = damage.Cells.ToList() });
        }

        /// <summary>
        /// Starts a fire without the daily roll: draws a candidate unit and a column of it, opens the
        /// decision, emits the alert and lights the unit's bottom level at that column. Null while a
        /// disaster is active or with no candidate.
        /// </summary>
        public static Shared.Fire? OpenRandomFire(StepContext context)
        {
            var state = context.State;
            if (Decisions.HasActiveDisaster(state)) return null;
            var candidates = FireCandidates(state);
            if (candidates.Count == 0) return null;
            var unit = candidates[(int)Rng.NextInt(state.Rng, 0, candidates.Count - 1)];
            var column = Rng.NextInt(state.Rng, unit.X, unit.X + Balance.UnitCatalog[unit.Type].Width - 1);
            var fire = Decisions.OpenFire(context, unit.Level)!;
            context.Events.AddRange(News.EmitNews(state, "news.fire", new NewsTarget
            {
                EventId = fire.Id,
                Params = new NoticeParams { Level = unit.Level },
            }));
            var damage = FireCells.NoDamage();
            IgniteLevel(context, fire, unit.Level, column, damage);
            ReportDamage(context, damage);
            return fire;
        }

        /// <summary>The attempt's guests leave at 15:00 before this roll, so the recorded day is what counts.</summary>
        private static bool WeddingAttemptedToday(TowerState state) =>
            state.LastWeddingDay == Math.Floor(state.Step / Clock.StepsPerDay);

        /// <summary>Events phase item 5: the 15:00 roll, made only when every condition holds.</summary>
        public static void RunFireRoll(StepContext context)
        {
            var state = context.State;
            if (state.Step % Clock.StepsPerDay != RollStepOfDay) return;
            var canRoll = state.Stars >= Balance.FireMinStars &&
                !Decisions.HasActiveDisaster(state) &&
                !WeddingAttemptedToday(state) &&
                FireCandidates(state).Count > 0;
            if (!canRoll) return;
            if (Rng.NextInt(state.Rng, 0, Balance.FireDailyOdds - 1) != 0) return;
            OpenRandomFire(context);
        }

        /// <summary>The burned-span column nearest the ignition column with structure above, the lower on a tie.</summary>
        private static double? ClimbColumn(TowerState state, BurningLevel burning, double above)
        {
            var ignition = burning.IgnitionColumn;
            var reach = JsMath.Max(ignition - burning.Left.X, burning.Right.X - ignition);
            for (double distance = 0; distance <= reach; distance++)
            {
                foreach (var x in new[] { ignition - distance, ignition + distance })
                {
                    var inSpan = x >= burning.Left.X && x <= burning.Right.X;
                    if (inSpan && Grid.StructureAt(state.Grid, above, x) != null) return x;
                }
            }
            return null;
        }

        /// <summary>Events 5.6: a level still burning 30 minutes after it ignited lights the level above.</summary>
        private static void ClimbFire(StepContext context, Shared.Fire fire, FireDamage damage)
        {
            var state = context.State;
            foreach (var level in FireGuards.BurningLevels(fire))
            {
                var burning = fire.Levels[Key(level)];
                if (state.Step != burning.IgnitionStep + Balance.FireClimbSteps) continue;
                var above = Levels.LevelAbove(level);
                if (above == null || above > Levels.TopFloorLevel || fire.Levels.ContainsKey(Key(above.Value))) continue;
                var column = ClimbColumn(state, burning, above.Value);
                if (column != null) IgniteLevel(context, fire, above.Value, column.Value, damage);
            }
        }

        private static void PutOut(Shared.Fire fire)
        {
            foreach (var burning in fire.Levels.Values)
            {
                if (burning == null) continue;
                burning.Left.Out = true;
                burning.Right.Out = true;
            }
        }

        private static void Finish(StepContext context, Shared.Fire fire, string key)
        {
            PutOut(fire);
            context.Events.AddRange(News.EmitNews(context.State, key, new NewsTarget { EventId = fire.Id }));
            Decisions.EndDisaster(context, fire.Id);
        }

        private static bool HasBurnedOut(Shared.Fire fire) => fire.Levels.Count > 0 && FireGuards.BurningLevels(fire).Count == 0;

        private static bool IgnitedAt(Shared.Fire fire, double step) => fire.Levels.Values.Any(burning => burning?.IgnitionStep == step);

        /// <summary>
        /// The fire's work of one step: the helicopter, the 19:00 burn-out, minute ticks and climbs, the
        /// end once every level is out, and guard picks (events phase items 6, 7 and 9).
        /// </summary>
        public static void RunFire(StepContext context, Shared.Fire fire)
        {
            var step = context.State.Step;
            if (fire.Decision.Choice == "helicopter")
            {
                Finish(context, fire, "news.fireHelicopter");
                return;
            }
            if (step >= fire.StartStep + Balance.FireMaxSteps)
            {
                Finish(context, fire, "news.fireOut");
                return;
            }
            var damage = FireCells.NoDamage();
            var levelWentOut = FireGuards.TickFireFronts(context, fire, damage);
            ClimbFire(context, fire, damage);
            ReportDamage(context, damage);
            if (HasBurnedOut(fire))
            {
                Finish(context, fire, "news.fireOut");
                return;
            }
            FireGuards.RunFireGuards(context, fire, levelWentOut || IgnitedAt(fire, step));
        }
    }
}
