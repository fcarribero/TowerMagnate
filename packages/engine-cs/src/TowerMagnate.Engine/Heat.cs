using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of heat.ts: the noise and dirt maps of the tower and the stress they give. The built-cell
    /// flags are the TS `Built` map (a `Uint8Array` per level) as a dictionary of byte arrays; it is only
    /// looked up, never enumerated.
    /// </summary>
    public static class Heat
    {
        private static readonly int Columns = (int)Levels.LastColumn + 1;
        private static readonly double Last = Levels.LastColumn;
        private const double StepsPerMinute = 6;
        /// <summary>Values below this are cleared to 0, so rows that went quiet can be dropped.</summary>
        private const double Empty = 0.001;

        public static HeatMaps EmptyHeat() => new HeatMaps();

        /// <summary>The heat maps of the tower, made on first use.</summary>
        public static HeatMaps HeatOf(TowerState state)
        {
            if (state.Heat == null) state.Heat = EmptyHeat();
            return state.Heat;
        }

        private sealed class BuiltMemo
        {
            public BuiltMemo(TowerState state, double step, uint signature, double[] spans, Dictionary<double, byte[]> built)
            {
                State = state;
                Step = step;
                Signature = signature;
                Spans = spans;
                Built = built;
            }

            /// <summary>The tower and step the layout was last checked for.</summary>
            public TowerState State { get; set; }
            public double Step { get; set; }
            public uint Signature { get; }
            public double[] Spans { get; }
            public Dictionary<double, byte[]> Built { get; }
        }

        // Per thread, so towers stepped on two threads (the client, parallel tests) never share the memo.
        /// <summary>The last built cells worked out, with the floor layout they were made from.</summary>
        [ThreadStatic] private static BuiltMemo? _builtMemo;
        /// <summary>The flat `level, x0, x1` list of the last layout looked at, refilled on every check.</summary>
        [ThreadStatic] private static List<double>? _layoutSpans;

        /// <summary>
        /// FNV-1a over the level and the span ends of every level with structure, in record order. It also
        /// refills `_layoutSpans` with the same values, so a match can be checked span by span.
        /// </summary>
        private static uint StructureSignature(JsRecord<LevelRow?> levels)
        {
            unchecked
            {
                var hash = 2166136261u;
                void Fold(double value) => hash = (hash ^ (uint)JsMath.ToInt32(value)) * 16777619u;
                var spans = _layoutSpans ??= new List<double>();
                spans.Clear();
                foreach (var entry in levels.Entries)
                {
                    var row = entry.Value;
                    if (row == null || row.Structure.Count == 0) continue;
                    var level = double.Parse(entry.Key, System.Globalization.CultureInfo.InvariantCulture);
                    Fold(level);
                    spans.Add(level);
                    foreach (var span in row.Structure)
                    {
                        Fold(span.X0);
                        Fold(span.X1);
                        spans.Add(span.X0);
                        spans.Add(span.X1);
                    }
                }
                return hash;
            }
        }

        private static bool SameSpans(double[] kept, List<double> current)
        {
            if (kept.Length != current.Count) return false;
            for (var at = 0; at < kept.Length; at++)
            {
                if (kept[at] != current[at]) return false;
            }
            return true;
        }

        /// <summary>
        /// The built cells of the tower. The floor layout is checked on the first call of each step, span by
        /// span, and the cells are worked out again only when it changed. A floor placed during a step, in a
        /// record that was already copied, is seen from the next step, whatever the save timing.
        /// </summary>
        private static Dictionary<double, byte[]> BuiltOf(TowerState state)
        {
            var kept = _builtMemo;
            if (kept != null && ReferenceEquals(kept.State, state) && kept.Step == state.Step) return kept.Built;
            var signature = StructureSignature(state.Grid.Levels);
            var spans = _layoutSpans!;
            if (kept != null && kept.Signature == signature && SameSpans(kept.Spans, spans))
            {
                kept.State = state;
                kept.Step = state.Step;
                return kept.Built;
            }
            var built = new Dictionary<double, byte[]>();
            foreach (var entry in state.Grid.Levels.Entries)
            {
                var row = entry.Value;
                if (row == null || row.Structure.Count == 0) continue;
                var flags = new byte[Columns];
                foreach (var span in row.Structure)
                {
                    var from = (int)JsMath.Max(0, span.X0);
                    var to = (int)JsMath.Min(span.X1 + 1, Columns);
                    for (var column = from; column < to; column++) flags[column] = 1;
                }
                built[double.Parse(entry.Key, System.Globalization.CultureInfo.InvariantCulture)] = flags;
            }
            _builtMemo = new BuiltMemo(state, state.Step, signature, spans.ToArray(), built);
            return built;
        }

        private static bool IsBuilt(Dictionary<double, byte[]> built, double level, double column) =>
            built.TryGetValue(level, out var flags) && column >= 0 && column < flags.Length && flags[(int)column] == 1;

        private static List<double> RowOf(JsRecord<List<double>> rows, double level)
        {
            var key = JsNumber.ToJsString(level);
            if (!rows.TryGetValue(key, out var row))
            {
                row = new List<double>(new double[Columns]);
                rows.Set(key, row);
            }
            return row;
        }

        public static void AddToCell(JsRecord<List<double>> rows, double level, double column, double amount, Dictionary<double, byte[]>? built = null)
        {
            if (column < 0 || column > Last) return;
            if (built != null && !IsBuilt(built, level, column)) return;
            var row = RowOf(rows, level);
            row[(int)column] += amount;
        }

        /// <summary>
        /// Adds `amount` on every column from `from` to `to` and, on each side, `fade` more columns whose
        /// share falls in a straight line from the edge: distance d gets `amount * (1 - d / (fade + 1))`.
        /// With `built`, a side stops at the first cell with no floor: heat never crosses a gap.
        /// </summary>
        public static void AddWithFade(JsRecord<List<double>> rows, double level, double from, double to, double amount, double fade, Dictionary<double, byte[]>? built = null)
        {
            // Adds to a cell; false when the cell is off the grid or has no floor.
            bool Add(double column, double value)
            {
                if (column < 0 || column > Last) return false;
                if (built != null && !IsBuilt(built, level, column)) return false;
                var row = RowOf(rows, level);
                row[(int)column] += value;
                return true;
            }

            for (var column = from; column <= to; column++) Add(column, amount);
            var left = true;
            var right = true;
            for (double d = 1; d <= fade && (left || right); d++)
            {
                var share = amount * (1 - d / (fade + 1));
                if (left) left = Add(from - d, share);
                if (right) right = Add(to + d, share);
            }
        }

        public static double ValueAt(JsRecord<List<double>> rows, double level, double column)
        {
            if (!rows.TryGetValue(JsNumber.ToJsString(level), out var row)) return 0;
            return JsMath.IsInteger(column) && column >= 0 && column < row.Count ? row[(int)column] : 0;
        }

        /// <summary>Fades noise by `factor` (1 leaves dirt as it is) and clears cells that are no longer built.</summary>
        private static void DecayRows(JsRecord<List<double>> rows, double factor, Dictionary<double, byte[]> built)
        {
            foreach (var key in rows.Keys.ToList())
            {
                var row = rows[key];
                var level = double.Parse(key, System.Globalization.CultureInfo.InvariantCulture);
                var alive = false;
                for (var column = 0; column < row.Count; column++)
                {
                    var value = row[column] * factor;
                    if (value < Empty || !IsBuilt(built, level, column)) value = 0;
                    row[column] = value;
                    if (value != 0) alive = true;
                }
                if (!alive) rows.Remove(key);
            }
        }

        private static double FloorsOf(Unit unit)
        {
            var height = Balance.UnitCatalog[unit.Type].Height;
            return height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
        }

        private static double PileColumn(Unit unit) =>
            unit.X + Math.Floor(Balance.UnitCatalog[unit.Type].Width * PeopleSchedules.GarbagePilePosition);

        /// <summary>
        /// The sites that have a builder working on them this minute, with the share of the construction
        /// noise they make: 1, less for a crew whose obrador has quiet equipment.
        /// </summary>
        private static Dictionary<double, double> SitesBeingBuilt(TowerState state)
        {
            var working = new Dictionary<double, double>();
            if (state.Sites.Count == 0) return working;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!Construction.IsBuilder(pool, slot)) continue;
                var task = Construction.DecodeBuilderTask(pool.Trip[slot]);
                if (task != null && task.Phase == "working" && !working.ContainsKey(task.Site))
                {
                    working[task.Site] = Construction.CrewNoiseFactor(state, Construction.CrewOf(pool, slot));
                }
            }
            return working;
        }

        /// <summary>
        /// What the units in use and the garbage piles put into the maps in one game minute. Bags being
        /// carried add no dirt.
        /// </summary>
        private static void EmitMinute(TowerState state, Dictionary<double, byte[]> built)
        {
            var heat = HeatOf(state);
            var homes = UnitUse.HomesInUse(state);
            foreach (var unit in state.Units.Values)
            {
                if (Balance.UnitNoise.TryGetValue(unit.Type, out var noise) && UnitUse.IsUnitInUse(state, unit, homes))
                {
                    var last = unit.X + Balance.UnitCatalog[unit.Type].Width - 1;
                    for (var level = unit.Level; level < unit.Level + FloorsOf(unit); level++)
                    {
                        AddWithFade(heat.Noise, level, unit.X, last, noise, Balance.HeatNoiseCells, built);
                    }
                }
                if (unit.Venue != null && unit.Venue.Garbage > 0)
                {
                    var column = PileColumn(unit);
                    AddWithFade(heat.Dirt, unit.Level, column, column, Balance.BagDirtMinute, Balance.HeatBagDirtCells, built);
                }
            }
            var working = SitesBeingBuilt(state);
            foreach (var site in state.Sites.Values)
            {
                if (!working.TryGetValue(Units.UnitNumber(site.Id), out var share) || share <= 0) continue;
                var definition = Balance.UnitCatalog[site.Type];
                var floors = definition.Height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
                var bottom = Levels.LevelToIndex(site.Level);
                var last = site.X + definition.Width - 1;
                for (var index = bottom - 1; index <= bottom + floors; index++)
                {
                    if (index < 0) continue;
                    var level = Levels.IndexToLevel(index);
                    if (level > 104) continue;
                    var inside = index >= bottom && index < bottom + floors;
                    var amount = (inside ? Balance.ConstructionNoise : Balance.ConstructionNoiseAdjacent) * share;
                    AddWithFade(heat.Noise, level, site.X, last, amount, Balance.HeatNoiseCells, built);
                }
            }
        }

        private static void DecayAll(TowerState state, Dictionary<double, byte[]> built)
        {
            var heat = HeatOf(state);
            DecayRows(heat.Noise, Balance.HeatNoiseDecayMinute, built);
            DecayRows(heat.Dirt, 1, built);
            foreach (var pair in heat.Cars.Values)
            {
                for (var at = 0; at < pair.Count; at += 2)
                {
                    pair[at] = pair[at] * Balance.HeatNoiseDecayMinute;
                    pair[at + 1] = pair[at + 1] * Balance.CarDirtDecayMinute;
                }
            }
        }

        /// <summary>Once a game minute units and bags speak, then the maps fade a little and libraries take some noise.</summary>
        public static void HeatSystem(StepContext context)
        {
            var state = context.State;
            if (state.Step % StepsPerMinute != 0) return;
            var built = BuiltOf(state);
            EmitMinute(state, built);
            DecayAll(state, built);
            ComfortUnits.AbsorbNoise(state, HeatOf(state).Noise);
        }

        /// <summary>A person walked into a cell: a little noise and a little dirt, with one lookup of the cell.</summary>
        public static void AddPersonTrail(TowerState state, double level, double column, double noise, double dirt)
        {
            if (column < 0 || column > Last || !IsBuilt(BuiltOf(state), level, column)) return;
            var heat = HeatOf(state);
            var noiseRow = RowOf(heat.Noise, level);
            noiseRow[(int)column] += noise;
            var dirtRow = RowOf(heat.Dirt, level);
            dirtRow[(int)column] += dirt;
        }

        /// <summary>A person crossed a cell, or stood in it for a minute.</summary>
        public static void AddPersonNoise(TowerState state, double level, double column, double amount) =>
            AddToCell(HeatOf(state).Noise, level, column, amount, BuiltOf(state));

        public static void AddPersonDirt(TowerState state, double level, double column, double amount) =>
            AddToCell(HeatOf(state).Dirt, level, column, amount, BuiltOf(state));

        /// <summary>
        /// A rider boarded the car. `worker` is true for a worker in a standard or express car, who adds
        /// more noise than a plain rider. A bag being carried adds no dirt.
        /// </summary>
        public static void AddCarRider(TowerState state, string shaftId, double car, bool worker = false)
        {
            var cars = HeatOf(state).Cars;
            if (!cars.TryGetValue(shaftId, out var pair))
            {
                pair = new List<double>();
                cars.Set(shaftId, pair);
            }
            while (pair.Count < (car + 1) * 2) pair.Add(0);
            var noise = Balance.CarNoiseRider + (worker ? Balance.CarNoiseWorker : 0);
            pair[(int)(car * 2)] += noise;
            pair[(int)(car * 2 + 1)] += Balance.CarDirtRider;
        }

        public static (double Noise, double Dirt) CarLevels(TowerState state, string shaftId, double car)
        {
            if (state.Heat == null || !state.Heat.Cars.TryGetValue(shaftId, out var pair)) return (0, 0);
            var noiseAt = (int)(car * 2);
            return (
                noiseAt < pair.Count ? pair[noiseAt] : 0,
                noiseAt + 1 < pair.Count ? pair[noiseAt + 1] : 0);
        }

        /// <summary>Stress steps per game minute for a level of noise and of dirt; dirt up to DIRT_TOLERANCE gives none.</summary>
        public static double StressPerMinute(double noise, double dirt) =>
            noise * Balance.NoiseStressPerLevel + JsMath.Max(0, dirt - Balance.DirtTolerance) * Balance.DirtStressPerLevel;

        /// <summary>A number in [0, 1) that is the same for the same person and minute, whatever order things run in.</summary>
        public static double Dither(double id, double minute)
        {
            var h = JsMath.Imul(JsMath.ToInt32(id + 0x9e3779b9), unchecked((int)0x85ebca6bu))
                ^ JsMath.Imul(JsMath.ToInt32(minute + 0x7f4a7c15), unchecked((int)0xc2b2ae35u));
            h = JsMath.Imul(h ^ (int)((uint)h >> 15), 0x2c1b3c6d);
            h ^= (int)((uint)h >> 13);
            return (uint)h / 4294967296.0;
        }

        /// <summary>
        /// The whole steps felt in `minutes` of a cell that gives `perMinute` stress a minute. The part
        /// below one step is rounded up or down by the dither, so small amounts still add up over many
        /// minutes. A calm cell gives back 1 step on about one minute in CALM_EVERY.
        /// </summary>
        public static double StepsFelt(double perMinute, double minutes, double id, double minute)
        {
            if (minutes <= 0) return 0;
            if (perMinute < Balance.CalmBelow)
            {
                return -Math.Floor((minutes + Dither(id, minute) * Balance.CalmOneIn) / Balance.CalmOneIn);
            }
            var exact = perMinute * minutes;
            var whole = Math.Floor(exact);
            return whole + (Dither(id, minute) < exact - whole ? 1 : 0);
        }

        public static readonly double StayMaxMinutes = Balance.AmbientStayMaxSteps / StepsPerMinute;
    }
}
