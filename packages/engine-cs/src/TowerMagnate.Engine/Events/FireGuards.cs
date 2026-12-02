using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/fire-guards.ts.</summary>
    public static class FireGuards
    {
        private static readonly string[] Sides = { "left", "right" };

        private static string Key(double number) => JsNumber.ToJsString(number);

        private static double NumberOf(string key) => double.Parse(key, CultureInfo.InvariantCulture);

        private static FireFront FrontOf(BurningLevel burning, string side) => side == "left" ? burning.Left : burning.Right;

        public static bool IsBurning(BurningLevel level) => !level.Left.Out || !level.Right.Out;

        public static List<double> BurningLevels(Shared.Fire fire)
        {
            var levels = fire.Levels.Entries.Where(entry => IsBurning(entry.Value)).Select(entry => NumberOf(entry.Key)).ToList();
            JsArray.StableSort(levels, (a, b) => a.CompareTo(b));
            return levels;
        }

        private static List<double> GuardNumbers(Shared.Fire fire)
        {
            var numbers = fire.Guards.Keys.Select(NumberOf).ToList();
            JsArray.StableSort(numbers, (a, b) => a.CompareTo(b));
            return numbers;
        }

        private static double GuardsOnLevel(Shared.Fire fire, double level) => fire.Guards.Values.Count(guard => guard.Level == level);

        private static List<FireGuard> GuardsOnFront(Shared.Fire fire, double level, string side) =>
            fire.Guards.Values.Where(guard => guard.Level == level && guard.Side == side).ToList();

        /// <summary>The burning level with the fewest guards, the higher level on a tie.</summary>
        private static double? LevelNeedingGuards(Shared.Fire fire)
        {
            double? best = null;
            var fewest = double.PositiveInfinity;
            foreach (var level in BurningLevels(fire))
            {
                var count = GuardsOnLevel(fire, level);
                if (count < fewest || (count == fewest && best != null && level > best.Value))
                {
                    best = level;
                    fewest = count;
                }
            }
            return best;
        }

        /// <summary>
        /// Events 5.7: every guard without a target takes the burning level with the fewest guards and
        /// goes to the walkable cell nearest its ignition column, since burned cells are ruins. A guard
        /// with no route keeps no target until the next pick.
        /// </summary>
        public static void PickFireTargets(StepContext context, Shared.Fire fire)
        {
            var pool = context.State.People;
            foreach (var slot in Guards.GuardSlots(pool))
            {
                var person = pool.Id[slot];
                if (fire.Guards.ContainsKey(Key(person))) continue;
                var level = LevelNeedingGuards(fire);
                if (level == null) return;
                var ignition = fire.Levels[Key(level.Value)].IgnitionColumn;
                var column = FireCells.NearestWalkableColumn(context.State, level.Value, ignition);
                if (column != null && Guards.SendGuard(context, slot, new TrekPlace(level.Value, column.Value)))
                {
                    fire.Guards.Set(Key(person), new FireGuard { Level = level.Value, Side = null, ArrivedStep = null });
                }
            }
        }

        private static string SideWithFewerGuards(Shared.Fire fire, double level)
        {
            var left = GuardsOnFront(fire, level, "left").Count;
            var right = GuardsOnFront(fire, level, "right").Count;
            return right < left ? "right" : "left";
        }

        /// <summary>Guards that finished their trip join a front; guards of a level that went out are freed.</summary>
        private static bool SettleGuards(StepContext context, Shared.Fire fire)
        {
            var pool = context.State.People;
            var freed = false;
            foreach (var person in GuardNumbers(fire))
            {
                var guard = fire.Guards[Key(person)];
                var slot = People.SlotOfPerson(pool, person);
                fire.Levels.TryGetValue(Key(guard.Level), out var burning);
                if (slot < 0 || burning == null || !IsBurning(burning))
                {
                    if (slot >= 0) Trek.CancelTrek(context, slot);
                    Guards.Forget(fire.Guards, person);
                    freed = true;
                }
                else if (guard.Side == null && !Trek.IsOnTrek(pool, slot))
                {
                    if (pool.Level[slot] == guard.Level)
                    {
                        guard.Side = SideWithFewerGuards(fire, guard.Level);
                        guard.ArrivedStep = context.State.Step;
                    }
                    else
                    {
                        Guards.Forget(fire.Guards, person);
                    }
                }
            }
            return freed;
        }

        /// <summary>A front is out: its guards join the other front of the level while that one still burns.</summary>
        private static void MoveGuardsOffFront(Shared.Fire fire, double level, string side)
        {
            var burning = fire.Levels[Key(level)];
            var other = side == "left" ? "right" : "left";
            foreach (var entry in fire.Guards.Entries.ToList())
            {
                var guard = entry.Value;
                if (guard.Level != level || guard.Side != side) continue;
                if (FrontOf(burning, other).Out) fire.Guards.Remove(entry.Key);
                else guard.Side = other;
            }
        }

        private static void SpreadFront(StepContext context, double level, BurningLevel burning, string side, FireDamage damage)
        {
            var front = FrontOf(burning, side);
            var next = side == "left" ? front.X - 1 : front.X + 1;
            if (!Levels.IsColumn(next) || Grid.StructureAt(context.State.Grid, level, next) == null)
            {
                front.Out = true;
            }
            else
            {
                front.X = next;
                FireCells.BurnCell(context.State, level, next, damage);
            }
        }

        private static bool IsMinuteTick(double step, BurningLevel burning)
        {
            var age = step - burning.IgnitionStep;
            return age > 0 && age % Balance.FireSpreadSteps == 0;
        }

        /// <summary>
        /// Events phase item 7, containment and spread: on every minute after a level ignited, each front
        /// that is not out takes the progress of the guards that arrived at an earlier step, and is out at
        /// FIRE_FRONT_CONTAINMENT, plus what the tower's fire system adds (service-units 2.3); otherwise it
        /// moves one column away from the ignition column and burns the cell it reaches into `damage`.
        /// Returns true when a level went out.
        /// </summary>
        public static bool TickFireFronts(StepContext context, Shared.Fire fire, FireDamage? damage = null)
        {
            var hurt = damage ?? FireCells.NoDamage();
            var step = context.State.Step;
            var levelWentOut = false;
            // A fire system works on every front by itself, on top of the guards.
            double? system = null;
            foreach (var level in BurningLevels(fire))
            {
                var burning = fire.Levels[Key(level)];
                if (!IsMinuteTick(step, burning)) continue;
                var wentOut = new List<string>();
                foreach (var side in Sides)
                {
                    var front = FrontOf(burning, side);
                    if (front.Out) continue;
                    var fighting = GuardsOnFront(fire, level, side).Where(guard => guard.ArrivedStep != null && guard.ArrivedStep < step).ToList();
                    system ??= SecurityUpgrades.BestSecurityUpgrade(context.State, "fireSystem") * Balance.SecurityFireSystemProgress;
                    front.Progress += fighting.Count + system.Value;
                    if (front.Progress >= Balance.FireFrontContainment) front.Out = true;
                    else SpreadFront(context, level, burning, side, hurt);
                    if (front.Out) wentOut.Add(side);
                }
                foreach (var side in wentOut) MoveGuardsOffFront(fire, level, side);
                if (!IsBurning(burning)) levelWentOut = true;
            }
            return levelWentOut;
        }

        /// <summary>Events phase item 9: settle arrivals, free guards of levels that went out, then pick again.</summary>
        public static void RunFireGuards(StepContext context, Shared.Fire fire, bool levelWentOut)
        {
            var freed = SettleGuards(context, fire);
            if (freed || levelWentOut) PickFireTargets(context, fire);
        }
    }
}
