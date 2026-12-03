using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Builds the chunks of a layout and works out which chunks a change touches. Simulation thread
    /// (it reads the engine's unit catalog); each thread reuses its own accumulator.
    /// </summary>
    public static class ChunkBuilder
    {
        [ThreadStatic] static ChunkAccumulator? accumulator;
        [ThreadStatic] static CoveredCache? coveredCache;
        [ThreadStatic] static StateScratch? stateScratch;
        [ThreadStatic] static List<(int from, int to)>[]? slabGaps;
        [ThreadStatic] static List<(int from, int to)>[]? shaftSpans;

        /// <summary>
        /// The set for the current layout, given the set built from an earlier layout. A new layout
        /// version rebuilds the chunks it touches (every chunk when there is no earlier set). A new
        /// layout object with the same version carries new unit and site state for changedIds only:
        /// it rebuilds the chunks StateDirtyChunks marks, and returns chunks itself when there are
        /// none. Nothing is held back here; SimHost goes through ChunkRefresher, which spaces out
        /// the rebuilds for unit state.
        /// </summary>
        public static ChunkSet Update(ChunkSet? chunks, LayoutSnapshot? built, LayoutSnapshot current, IReadOnlyList<string> changedIds, AtlasCatalog catalog)
        {
            if (chunks != null && built != null && current.Version == built.Version)
            {
                var scratch = stateScratch ??= new StateScratch();
                Array.Clear(scratch.Dirty, 0, scratch.Dirty.Length);
                StateDirtyChunks(built, current, changedIds, scratch.Dirty, scratch.Dirty);
                var count = 0;
                for (var chunk = 0; chunk < scratch.Dirty.Length; chunk++)
                {
                    if (scratch.Dirty[chunk]) scratch.Chunks[count++] = chunk;
                }
                return count == 0 ? chunks : Build(current, chunks, new ReadOnlySpan<int>(scratch.Chunks, 0, count), catalog);
            }
            var dirty = new List<int>();
            DirtyChunks(chunks == null ? null : built, current, dirty);
            if (chunks != null && dirty.Count == 0) return chunks;
            return Build(current, chunks, dirty.ToArray(), catalog);
        }

        /// <summary>
        /// The column spans, sorted, where the slabs of each planned level stop: the levels of a unit
        /// above its lowest one, and every level of a shaft. Both are drawn as one box over those
        /// levels, which a slab would cut across. The lists are reused between builds on a thread.
        /// </summary>
        static List<(int from, int to)>[] SlabGaps(LayoutSnapshot layout, bool[] plan)
        {
            var gaps = slabGaps ??= NewGapLists();
            for (var index = 0; index < gaps.Length; index++) gaps[index].Clear();
            foreach (var unit in layout.Units)
            {
                if (unit.Height <= 1 || !UnitPlan.IsPlacedUnit(unit.Type)) continue;
                var bottom = WorldMap.LevelIndex(unit.Level);
                AddGap(gaps, plan, bottom + 1, bottom + unit.Height - 1, unit.X, unit.X + unit.Width);
            }
            foreach (var shaft in layout.Shafts)
            {
                var width = shaft.Type == ShaftGeometry.ExpressType ? ShaftGeometry.ExpressWidth : ShaftGeometry.Width;
                AddGap(gaps, plan, WorldMap.LevelIndex(shaft.Bottom), WorldMap.LevelIndex(shaft.Top), shaft.X, shaft.X + width);
            }
            foreach (var list in gaps)
            {
                if (list.Count > 1) list.Sort(GapOrder.Instance);
            }
            return gaps;
        }

        /// <summary>
        /// The column spans of the shafts on each planned level, from the pit under the bottom level to
        /// the machine room over the top one: the web draws the shaft over the lobby doors and props
        /// and the roof props there. The lists are reused between builds on a thread.
        /// </summary>
        static List<(int from, int to)>[] ShaftSpans(LayoutSnapshot layout, bool[] plan)
        {
            var spans = shaftSpans ??= NewGapLists();
            for (var index = 0; index < spans.Length; index++) spans[index].Clear();
            foreach (var shaft in layout.Shafts)
            {
                AddGap(spans, plan, WorldMap.LevelIndex(shaft.Bottom) - 1, WorldMap.LevelIndex(shaft.Top) + 1, shaft.X, shaft.X + ShaftGeometry.WidthOf(shaft.Type));
            }
            return spans;
        }

        sealed class GapOrder : IComparer<(int from, int to)>
        {
            public static readonly GapOrder Instance = new GapOrder();

            public int Compare((int from, int to) a, (int from, int to) b) => a.from.CompareTo(b.from);
        }

        static void AddGap(List<(int from, int to)>[] gaps, bool[] plan, int firstIndex, int lastIndex, int from, int to)
        {
            for (var index = Math.Max(firstIndex, 0); index <= lastIndex && index < gaps.Length; index++)
            {
                if (plan[index]) gaps[index].Add((from, to));
            }
        }

        static List<(int from, int to)>[] NewGapLists()
        {
            var lists = new List<(int from, int to)>[LayoutSnapshot.LevelCount];
            for (var index = 0; index < lists.Length; index++) lists[index] = new List<(int, int)>();
            return lists;
        }

        /// <summary>
        /// Marks the chunks a state-only refresh touches. A unit that is still there with new state
        /// marks, in deferred, the chunk its box is drawn in: the chunk of its lowest level. A unit or
        /// site that came or went (a finished site turns into a unit with the same id) marks, in
        /// immediate, every level it stands over, since the cells under units changed there. A site
        /// that is still there marks nothing, since sites draw nothing yet. When no unit came or went
        /// the covered rows are the same as before, and the new layout shares them. Both arrays have
        /// ChunkSet.ChunkCount entries and may be the same array; marks are only added.
        /// </summary>
        public static void StateDirtyChunks(LayoutSnapshot built, LayoutSnapshot current, IReadOnlyList<string> changedIds, bool[] deferred, bool[] immediate)
        {
            if (changedIds.Count == 0)
            {
                ShareCovered(built, current);
                return;
            }
            var scratch = stateScratch ??= new StateScratch();
            var ids = scratch.Ids;
            ids.Clear();
            for (var i = 0; i < changedIds.Count; i++) ids.Add(changedIds[i]);

            var before = scratch.Before;
            before.Clear();
            foreach (var unit in built.Units)
            {
                if (ids.Contains(unit.Id)) before[unit.Id] = (unit.Level, unit.Height);
            }
            var unitsCameOrWent = false;
            foreach (var unit in current.Units)
            {
                if (!ids.Contains(unit.Id)) continue;
                if (before.Remove(unit.Id))
                {
                    MarkBottom(unit.Level, deferred);
                }
                else
                {
                    MarkLevels(unit.Level, unit.Height, immediate);
                    unitsCameOrWent = true;
                }
            }
            foreach (var gone in before.Values)
            {
                MarkLevels(gone.level, gone.height, immediate);
                unitsCameOrWent = true;
            }

            // TODO(construction sites task): mark the chunk of a site whose stage changed once sites are drawn.
            before.Clear();
            foreach (var site in built.Sites)
            {
                if (ids.Contains(site.Id)) before[site.Id] = (site.Level, site.Height);
            }
            foreach (var site in current.Sites)
            {
                if (!ids.Contains(site.Id)) continue;
                if (!before.Remove(site.Id)) MarkLevels(site.Level, site.Height, immediate);
            }
            foreach (var gone in before.Values) MarkLevels(gone.level, gone.height, immediate);

            if (!unitsCameOrWent) ShareCovered(built, current);
        }

        /// <summary>What a state-only refresh reuses between calls on one thread.</summary>
        sealed class StateScratch
        {
            public readonly bool[] Dirty = new bool[ChunkSet.ChunkCount];
            public readonly int[] Chunks = new int[ChunkSet.ChunkCount];
            public readonly HashSet<string> Ids = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, (int level, int height)> Before = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
        }

        /// <summary>
        /// A new set with the dirty chunks rebuilt and every other chunk taken from previous. With no
        /// previous set every chunk is built. A rebuilt chunk's Version is one more than before.
        /// </summary>
        public static ChunkSet Build(LayoutSnapshot layout, ChunkSet? previous, ReadOnlySpan<int> dirtyChunks, AtlasCatalog catalog)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var into = accumulator ??= new ChunkAccumulator();
            into.Catalog = catalog;

            var rebuild = new bool[ChunkSet.ChunkCount];
            if (previous == null)
            {
                for (var chunk = 0; chunk < rebuild.Length; chunk++) rebuild[chunk] = true;
            }
            else
            {
                foreach (var chunk in dirtyChunks) rebuild[chunk] = true;
            }

            // A chunk takes the structure of the levels inside it and of the level just under it, whose
            // roof and parapet rise into it. Units and shafts are not tied to rows: a unit goes whole into
            // the chunk of its lowest level, and a shaft is cut into a piece per chunk it crosses.
            var plan = new bool[LayoutSnapshot.LevelCount];
            for (var chunk = 0; chunk < rebuild.Length; chunk++)
            {
                if (!rebuild[chunk]) continue;
                into.Clear(chunk);
                var first = Math.Max(0, chunk * ChunkSet.LevelsPerChunk - 1);
                var last = Math.Min(LayoutSnapshot.LevelCount - 1, chunk * ChunkSet.LevelsPerChunk + ChunkSet.LevelsPerChunk - 1);
                for (var index = first; index <= last; index++) plan[index] = true;
            }

            var source = SourceOf(layout, CoveredOf(layout));
            var gaps = SlabGaps(layout, plan);
            var shafts = ShaftSpans(layout, plan);
            for (var index = 0; index < plan.Length; index++)
            {
                if (!plan[index]) continue;
                var level = WorldMap.LevelOfIndex(index);
                var levelGaps = gaps[index];
                var levelShafts = shafts[index];
                StructureGeometry.AddRow(level, StructurePlan.PlanRow(level, source), into, levelGaps.Count == 0 ? null : levelGaps,
                    levelShafts.Count == 0 ? null : levelShafts);
            }
            foreach (var unit in layout.Units)
            {
                var bottom = WorldMap.LevelIndex(unit.Level);
                if (bottom < 0 || bottom >= LayoutSnapshot.LevelCount || !rebuild[ChunkSet.ChunkOfLevelIndex(bottom)]) continue;
                if (!UnitPlan.IsPlacedUnit(unit.Type)) continue;
                var sprites = UnitPlan.SpritesOf(unit, catalog);
                // The furnished room is found once: its shade goes on the box and its quads beside it.
                var room = PropGeometry.RoomOf(unit, sprites, catalog);
                UnitGeometry.Add(unit, sprites, into, room?.Shade ?? 0u);
                PropGeometry.Add(unit, room, into);
            }
            foreach (var shaft in layout.Shafts)
            {
                // The pit below the bottom level and the machine room above the top one are in the span.
                var first = ChunkSet.ChunkOfLevelIndex(Math.Max(0, WorldMap.LevelIndex(shaft.Bottom) - 1));
                var last = ChunkSet.ChunkOfLevelIndex(Math.Min(LayoutSnapshot.LevelCount - 1, WorldMap.LevelIndex(shaft.Top) + 1));
                for (var chunk = first; chunk <= last; chunk++)
                {
                    if (!rebuild[chunk]) continue;
                    // The accumulator keeps the pieces in the open chunks only.
                    ShaftGeometry.AddDetailed(shaft, layout, into);
                    break;
                }
            }

            foreach (var transport in layout.Transports)
            {
                var bottom = WorldMap.LevelIndex(transport.Level);
                if (bottom < 0 || bottom >= LayoutSnapshot.LevelCount || !rebuild[ChunkSet.ChunkOfLevelIndex(bottom)]) continue;
                TransportGeometry.Add(transport, into);
            }

            var chunks = new ChunkData[ChunkSet.ChunkCount];
            for (var chunk = 0; chunk < chunks.Length; chunk++)
            {
                chunks[chunk] = rebuild[chunk]
                    ? into.Finish(chunk, (previous?.Chunks[chunk].Version ?? 0) + 1)
                    : previous!.Chunks[chunk];
            }
            return new ChunkSet(chunks);
        }

        /// <summary>
        /// Adds to into, in order and once each, the chunks whose drawing differs between two layouts:
        /// the levels whose row changed and the levels that depend on them (StructurePlan.LevelsAffectedBy),
        /// the levels whose cells under units changed, the main lobby rows when its height changed, the
        /// levels of every unit and site that was added, removed or moved or whose state changed, and
        /// the levels of every shaft, stair and escalator that was added, removed or changed. With no
        /// before layout every chunk is added.
        /// </summary>
        public static void DirtyChunks(LayoutSnapshot? before, LayoutSnapshot after, List<int> into)
        {
            var dirty = new bool[ChunkSet.ChunkCount];
            DirtyChunks(before, after, dirty);
            Collect(dirty, into);
        }

        /// <summary>DirtyChunks, marking dirty (ChunkSet.ChunkCount entries) instead of listing the chunks.</summary>
        public static void DirtyChunks(LayoutSnapshot? before, LayoutSnapshot after, bool[] dirty)
        {
            if (before == null)
            {
                for (var chunk = 0; chunk < dirty.Length; chunk++) dirty[chunk] = true;
            }
            else
            {
                for (var index = 0; index < LayoutSnapshot.LevelCount; index++)
                {
                    if (before.Rows[index]?.Cells == after.Rows[index]?.Cells) continue;
                    foreach (var level in StructurePlan.LevelsAffectedBy(WorldMap.LevelOfIndex(index))) MarkLevel(WorldMap.LevelIndex(level), dirty);
                }
                var coveredBefore = CoveredOf(before);
                var coveredAfter = CoveredOf(after);
                for (var index = 0; index < LayoutSnapshot.LevelCount; index++)
                {
                    if (coveredBefore[index] != coveredAfter[index]) MarkLevel(index, dirty);
                }
                if (before.MainLobbyHeight != after.MainLobbyHeight)
                {
                    for (var level = StructurePlan.MainLobbyLevel; level < StructurePlan.MainLobbyLevel + StructurePlan.MaxLobbyHeight; level++)
                    {
                        foreach (var affected in StructurePlan.LevelsAffectedBy(level)) MarkLevel(WorldMap.LevelIndex(affected), dirty);
                    }
                }
                MarkPlacements(Placements(before), Placements(after), dirty);
                MarkPlacements(ShaftPlacements(before), ShaftPlacements(after), dirty);
                MarkStopChanges(before, after, dirty);
                MarkPlacements(TransportPlacements(before), TransportPlacements(after), dirty);
            }
        }

        /// <summary>Where each unit and site stands and the state its drawing depends on, by id: what the chunks will draw for it.</summary>
        static Dictionary<string, (string type, int x, int level, int height, long state)> Placements(LayoutSnapshot layout)
        {
            var placements = new Dictionary<string, (string, int, int, int, long)>(layout.Units.Length + layout.Sites.Length, StringComparer.Ordinal);
            foreach (var unit in layout.Units)
            {
                var state = (long)unit.Variant | (unit.Occupied ? 1L << 8 : 0L) | (unit.Inside ? 1L << 9 : 0L) | (unit.HasInteriorSeed ? 1L << 10 : 0L)
                    | ((long)(uint)unit.InteriorSeed << 16);
                placements[unit.Id] = (unit.Type, unit.X, unit.Level, unit.Height, state);
            }
            // A site and the unit it becomes share an id; the prefix keeps them apart, so finishing a site redraws it.
            foreach (var site in layout.Sites)
            {
                placements["site:" + site.Id] = (site.Type, site.X, site.Level, site.Height, (long)site.Variant | ((long)site.Percent << 8));
            }
            return placements;
        }

        /// <summary>
        /// Where each shaft stands, by id: its type, column, the level of its pit (under the bottom
        /// level) and the levels up to its machine room (over the top level). Stops are compared by MarkStopChanges.
        /// </summary>
        static Dictionary<string, (string type, int x, int level, int height, long state)> ShaftPlacements(LayoutSnapshot layout)
        {
            var placements = new Dictionary<string, (string, int, int, int, long)>(layout.Shafts.Length, StringComparer.Ordinal);
            foreach (var shaft in layout.Shafts)
            {
                var pit = Math.Max(0, WorldMap.LevelIndex(shaft.Bottom) - 1);
                var machineRoom = Math.Min(LayoutSnapshot.LevelCount - 1, WorldMap.LevelIndex(shaft.Top) + 1);
                placements[shaft.Id] = ("shaft", shaft.X, WorldMap.LevelOfIndex(pit), machineRoom - pit + 1, shaft.Type);
            }
            return placements;
        }

        /// <summary>Marks the levels of every shaft that is in both layouts with other stops: its hall door frames moved.</summary>
        static void MarkStopChanges(LayoutSnapshot before, LayoutSnapshot after, bool[] dirty)
        {
            foreach (var shaft in after.Shafts)
            {
                foreach (var old in before.Shafts)
                {
                    if (old.Id != shaft.Id) continue;
                    if (!SameStops(old.Stops, shaft.Stops))
                    {
                        var bottom = WorldMap.LevelIndex(shaft.Bottom);
                        MarkLevels(shaft.Bottom, WorldMap.LevelIndex(shaft.Top) - bottom + 1, dirty);
                    }
                    break;
                }
            }
        }

        static bool SameStops(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        /// <summary>Where each stair and escalator stands, by id: its type, column and lower level, over the two levels it joins.</summary>
        static Dictionary<string, (string type, int x, int level, int height, long state)> TransportPlacements(LayoutSnapshot layout)
        {
            var placements = new Dictionary<string, (string, int, int, int, long)>(layout.Transports.Length, StringComparer.Ordinal);
            foreach (var transport in layout.Transports)
            {
                placements[transport.Id] = ("transport", transport.X, transport.Level, 2, transport.Type);
            }
            return placements;
        }

        /// <summary>Marks the levels of every placement that was added, removed or changed.</summary>
        static void MarkPlacements(
            Dictionary<string, (string type, int x, int level, int height, long state)> before,
            Dictionary<string, (string type, int x, int level, int height, long state)> after,
            bool[] dirty)
        {
            foreach (var entry in after)
            {
                if (before.TryGetValue(entry.Key, out var old) && old == entry.Value) continue;
                MarkLevels(entry.Value.level, entry.Value.height, dirty);
                if (before.ContainsKey(entry.Key)) MarkLevels(old.level, old.height, dirty);
            }
            foreach (var entry in before)
            {
                if (!after.ContainsKey(entry.Key)) MarkLevels(entry.Value.level, entry.Value.height, dirty);
            }
        }

        /// <summary>
        /// The cells under placed units by dense level index, as unitCover.ts marks them: 'u' under a
        /// unit, 'o' under a rooftop unit, null for a level with none. Structure and transport units
        /// and units of a chosen height are not placed units and mark nothing.
        /// </summary>
        public static string?[] CoveredRows(UnitVisual[] units)
        {
            var rows = new char[LayoutSnapshot.LevelCount][];
            foreach (var unit in units)
            {
                if (!Balance.UnitCatalog.TryGetValue(unit.Type, out var definition)) continue;
                if (definition.Category == "structure" || definition.Category == "transport") continue;
                if (!(definition.Height is FixedHeight fixedHeight)) continue;
                var mark = definition.Placement.Zone == "rooftop" ? 'o' : 'u';
                var bottom = WorldMap.LevelIndex(unit.Level);
                var width = (int)definition.Width;
                for (var index = bottom; index < bottom + (int)fixedHeight.Floors && index < rows.Length; index++)
                {
                    if (index < 0) continue;
                    var row = rows[index];
                    if (row == null)
                    {
                        row = new char[WorldMap.Columns];
                        for (var column = 0; column < row.Length; column++) row[column] = '.';
                        rows[index] = row;
                    }
                    for (var column = Math.Max(unit.X, 0); column < unit.X + width && column < row.Length; column++) row[column] = mark;
                }
            }
            var covered = new string?[rows.Length];
            for (var index = 0; index < rows.Length; index++) covered[index] = rows[index] == null ? null : new string(rows[index]);
            return covered;
        }

        /// <summary>
        /// The covered rows of a layout, from a cache of the last two layouts (a diff reads the old and
        /// the new one), keyed by the Units array. Every layout whose units changed has a new Units
        /// array: a new layout version, a finished site, and also a state-only refresh, which shares
        /// the rows of the layout before (ShareCovered) when no unit came or went.
        /// </summary>
        static string?[] CoveredOf(LayoutSnapshot layout)
        {
            var cache = coveredCache ??= new CoveredCache();
            if (cache.KeyA != null && ReferenceEquals(cache.KeyA, layout.Units)) return cache.RowsA!;
            if (cache.KeyB != null && ReferenceEquals(cache.KeyB, layout.Units)) return cache.RowsB!;
            var rows = CoveredRows(layout.Units);
            cache.Push(layout.Units, rows);
            return rows;
        }

        /// <summary>Caches the covered rows of from for to, whose units stand where the units of from do.</summary>
        static void ShareCovered(LayoutSnapshot from, LayoutSnapshot to)
        {
            var rows = CoveredOf(from);
            var cache = coveredCache!;
            if (ReferenceEquals(cache.KeyA, to.Units) || ReferenceEquals(cache.KeyB, to.Units)) return;
            cache.Push(to.Units, rows);
        }

        sealed class CoveredCache
        {
            public UnitVisual[]? KeyA;
            public string?[]? RowsA;
            public UnitVisual[]? KeyB;
            public string?[]? RowsB;

            public void Push(UnitVisual[] key, string?[] rows)
            {
                KeyB = KeyA;
                RowsB = RowsA;
                KeyA = key;
                RowsA = rows;
            }
        }

        static StructureSource SourceOf(LayoutSnapshot layout, string?[] covered) => new StructureSource
        {
            Row = index => layout.Rows[index]?.Cells,
            Covered = index => covered[index],
            MainLobbyHeight = layout.MainLobbyHeight == 0 ? (int?)null : layout.MainLobbyHeight,
        };

        static void MarkLevels(int level, int height, bool[] dirty)
        {
            var bottom = WorldMap.LevelIndex(level);
            for (var index = bottom; index < bottom + Math.Max(height, 1); index++)
            {
                if (index >= 0 && index < LayoutSnapshot.LevelCount) MarkLevel(index, dirty);
            }
        }

        /// <summary>The chunk of a level, where a unit or site standing on it is drawn.</summary>
        static void MarkBottom(int level, bool[] dirty)
        {
            var index = WorldMap.LevelIndex(level);
            if (index >= 0 && index < LayoutSnapshot.LevelCount) dirty[ChunkSet.ChunkOfLevelIndex(index)] = true;
        }

        /// <summary>A level's chunk, and the chunk above when the level is the top of its chunk: its roof and parapet rise into it.</summary>
        static void MarkLevel(int index, bool[] dirty)
        {
            var chunk = ChunkSet.ChunkOfLevelIndex(index);
            dirty[chunk] = true;
            if (index % ChunkSet.LevelsPerChunk == ChunkSet.LevelsPerChunk - 1 && chunk + 1 < dirty.Length) dirty[chunk + 1] = true;
        }

        static void Collect(bool[] dirty, List<int> into)
        {
            for (var chunk = 0; chunk < dirty.Length; chunk++)
            {
                if (dirty[chunk]) into.Add(chunk);
            }
        }
    }
}
