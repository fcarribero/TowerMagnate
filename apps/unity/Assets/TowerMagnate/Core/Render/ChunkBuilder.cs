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

        /// <summary>
        /// The set for the current layout, given the set built from an earlier layout. A new layout
        /// version rebuilds the chunks it touches (every chunk when there is no earlier set). A new
        /// layout object with the same version carries only new unit state for the units with
        /// changedIds. The structure draws no unit state: covered cells come from placements, which
        /// change only with the version. So a state-only refresh returns chunks itself and nothing is
        /// rebuilt or uploaded. A task that draws unit state rebuilds the chunks of changedIds here.
        /// </summary>
        public static ChunkSet Update(ChunkSet? chunks, LayoutSnapshot? built, LayoutSnapshot current, IReadOnlyList<string> changedIds, AtlasCatalog catalog)
        {
            if (chunks != null && built != null && current.Version == built.Version) return chunks;
            var dirty = new List<int>();
            DirtyChunks(chunks == null ? null : built, current, dirty);
            if (chunks != null && dirty.Count == 0) return chunks;
            return Build(current, chunks, dirty.ToArray(), catalog);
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

            // A chunk takes the levels inside it and the level just under it, whose roof and parapet rise
            // into it. A box that rises more than one level above its row would lose its piece in a chunk
            // rebuilt without its row: geometry like that (shafts, tall rooms in later tasks) must be
            // added per chunk or widen this range.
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
            for (var index = 0; index < plan.Length; index++)
            {
                if (!plan[index]) continue;
                var level = WorldMap.LevelOfIndex(index);
                StructureGeometry.AddRow(level, StructurePlan.PlanRow(level, source), into);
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
        /// the levels whose cells under units changed, the main lobby rows when its height changed, and
        /// the levels of every unit and site that was added, removed or moved. With no before layout
        /// every chunk is added.
        /// </summary>
        public static void DirtyChunks(LayoutSnapshot? before, LayoutSnapshot after, List<int> into)
        {
            var dirty = new bool[ChunkSet.ChunkCount];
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
            }
            Collect(dirty, into);
        }

        /// <summary>Where each unit and site stands, by id: what the chunks will draw for it.</summary>
        static Dictionary<string, (string type, int x, int level, int height)> Placements(LayoutSnapshot layout)
        {
            var placements = new Dictionary<string, (string, int, int, int)>(layout.Units.Length + layout.Sites.Length, StringComparer.Ordinal);
            foreach (var unit in layout.Units) placements[unit.Id] = (unit.Type, unit.X, unit.Level, unit.Height);
            // A site and the unit it becomes share an id; the prefix keeps them apart, so finishing a site redraws it.
            foreach (var site in layout.Sites) placements["site:" + site.Id] = (site.Type, site.X, site.Level, site.Height);
            return placements;
        }

        /// <summary>Marks the levels of every unit or site that was added, removed or moved.</summary>
        static void MarkPlacements(
            Dictionary<string, (string type, int x, int level, int height)> before,
            Dictionary<string, (string type, int x, int level, int height)> after,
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
        /// the new one). Placements change only with the layout version, and the unit state tracker
        /// keeps the same Rows array for a state-only refresh, so the Rows array identifies them.
        /// </summary>
        static string?[] CoveredOf(LayoutSnapshot layout)
        {
            var cache = coveredCache ??= new CoveredCache();
            if (ReferenceEquals(cache.KeyA, layout.Rows) && cache.KeyA != null) return cache.RowsA!;
            if (ReferenceEquals(cache.KeyB, layout.Rows) && cache.KeyB != null) return cache.RowsB!;
            var rows = CoveredRows(layout.Units);
            cache.KeyB = cache.KeyA;
            cache.RowsB = cache.RowsA;
            cache.KeyA = layout.Rows;
            cache.RowsA = rows;
            return rows;
        }

        sealed class CoveredCache
        {
            public StructureRow?[]? KeyA;
            public string?[]? RowsA;
            public StructureRow?[]? KeyB;
            public string?[]? RowsB;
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
