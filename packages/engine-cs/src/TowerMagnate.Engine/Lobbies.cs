using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// A lobby: one run of lobby cells on the base level of the main lobby or of a sky lobby, with the
    /// rows above it that a tall lobby takes. Its id is its base level and first column (service-units 2.4).
    /// </summary>
    public sealed class Lobby
    {
        public string Id { get; set; } = "";
        public double Level { get; set; }
        public double Height { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    /// <summary>How much of the noise, the dirt and the stress a person feels in one lobby cell.</summary>
    public sealed class LobbyComfort
    {
        public double Noise { get; set; }
        public double Dirt { get; set; }
        public double Stress { get; set; }
    }

    /// <summary>What the person feels of a cell: its noise, its dirt, or both.</summary>
    public sealed class Felt
    {
        public Felt(bool noise, bool dirt)
        {
            Noise = noise;
            Dirt = dirt;
        }

        public bool Noise { get; }
        public bool Dirt { get; }

        private static readonly Felt[] Kinds = { new Felt(false, false), new Felt(false, true), new Felt(true, false), new Felt(true, true) };

        /// <summary>The shared instance for these two answers: a Felt never changes, so travellers need not make new ones.</summary>
        public static Felt Of(bool noise, bool dirt) => Kinds[(noise ? 2 : 0) + (dirt ? 1 : 0)];
    }

    /// <summary>Port of lobbies.ts. This module is Task 9's; the trip ledger needs it, so it is ported with Task 8.</summary>
    public static class Lobbies
    {
        public static string LobbyId(double level, double x0) =>
            "l" + JsNumber.ToJsString(level) + "x" + JsNumber.ToJsString(x0);

        /// <summary>Every lobby of the tower, by base level and then by column.</summary>
        public static List<Lobby> LobbiesOf(GridState grid)
        {
            var lobbies = new List<Lobby>();
            foreach (var (level, height) in TripLedger.LobbyBases(grid))
            {
                if (!grid.Levels.TryGetValue(JsNumber.ToJsString(level), out var row) || row == null) continue;
                foreach (var span in row.Structure)
                {
                    if (span.Kind != "lobby") continue;
                    lobbies.Add(new Lobby { Id = LobbyId(level, span.X0), Level = level, Height = height, X0 = span.X0, X1 = span.X1 });
                }
            }
            return lobbies;
        }

        public static Lobby? FindLobby(GridState grid, string id)
        {
            foreach (var lobby in LobbiesOf(grid))
            {
                if (lobby.Id == id) return lobby;
            }
            return null;
        }

        /// <summary>The cells a lobby takes: its columns on every one of its rows.</summary>
        public static double LobbyCells(Lobby lobby) =>
            (lobby.X1 - lobby.X0 + 1) * BuildLobby.LobbyRows(lobby.Level, lobby.Height).Count;

        private static bool Overlaps(LobbyUpgrades entry, Lobby lobby) =>
            entry.Level == lobby.Level && entry.X0 <= lobby.X1 && lobby.X0 <= entry.X1;

        /// <summary>
        /// The upgrade levels of a lobby. Stored entries are matched by the columns they had when written,
        /// so a lobby that joined two upgraded lobbies has the higher level of each upgrade, and both parts
        /// of a lobby that was cut in two keep the levels it had.
        /// </summary>
        public static JsRecord<double> LobbyUpgradesOf(TowerState state, Lobby lobby)
        {
            var levels = new JsRecord<double>();
            if (state.Lobbies == null) return levels;
            foreach (var entry in state.Lobbies.Values)
            {
                if (!Overlaps(entry, lobby)) continue;
                foreach (var pair in entry.Upgrades.Entries)
                {
                    levels.TryGetValue(pair.Key, out var current);
                    levels.Set(pair.Key, JsMath.Max(current, pair.Value));
                }
            }
            return levels;
        }

        /// <summary>
        /// Sets one upgrade level on a lobby. All the entries of the lobby's base level are written again
        /// for the lobbies there now, so no other lobby on that level loses or gains a level; entries for
        /// columns that are no longer lobby are dropped.
        /// </summary>
        public static void SetLobbyUpgrade(TowerState state, Lobby lobby, string upgradeId, double level)
        {
            var next = new JsRecord<LobbyUpgrades>();
            if (state.Lobbies != null)
            {
                foreach (var entry in state.Lobbies.Entries)
                {
                    if (entry.Value.Level != lobby.Level) next.Set(entry.Key, entry.Value);
                }
            }
            foreach (var other in LobbiesOf(state.Grid))
            {
                if (other.Level != lobby.Level) continue;
                var upgrades = LobbyUpgradesOf(state, other);
                if (other.Id == lobby.Id) upgrades.Set(upgradeId, level);
                if (upgrades.Count == 0) continue;
                next.Set(other.Id, new LobbyUpgrades { Level = other.Level, X0 = other.X0, X1 = other.X1, Upgrades = upgrades });
            }
            state.Lobbies = next;
        }

        /// <summary>Comfort per cell, by level: 0 is a cell outside any upgraded lobby, n is `table[n - 1]`.</summary>
        private sealed class ComfortMap
        {
            public Dictionary<double, byte[]> Cells { get; } = new Dictionary<double, byte[]>();
            public List<LobbyComfort> Table { get; } = new List<LobbyComfort>();
        }

        private sealed class ComfortMemo
        {
            public ComfortMemo(GridState grid, ComfortMap map)
            {
                Grid = grid;
                Map = map;
            }

            public GridState Grid { get; }
            public ComfortMap Map { get; }
        }

        private static readonly ConditionalWeakTable<JsRecord<LobbyUpgrades>, ComfortMemo> ComfortCache =
            new ConditionalWeakTable<JsRecord<LobbyUpgrades>, ComfortMemo>();
        private static readonly ComfortMap NoComfort = new ComfortMap();

        private static LobbyComfort ComfortOf(JsRecord<double> upgrades)
        {
            double Level(string id) => upgrades.TryGetValue(id, out var level) ? level : 0;
            return new LobbyComfort
            {
                Noise = JsMath.Max(0, 1 - Balance.LobbyMusicNoiseCut * Level("music")),
                Dirt = JsMath.Max(0, 1 - Balance.LobbyLightingDirtCut * Level("lighting")),
                Stress = JsMath.Max(0, 1 - Balance.LobbyPlantsStressCut * Level("plants")),
            };
        }

        private static ComfortMap BuildComfort(TowerState state)
        {
            var map = new ComfortMap();
            var known = new HashSet<string>(Balance.UpgradesOf("lobby").Select(definition => definition.Id), StringComparer.Ordinal);
            foreach (var lobby in LobbiesOf(state.Grid))
            {
                var upgrades = LobbyUpgradesOf(state, lobby);
                if (!upgrades.Entries.Any(pair => known.Contains(pair.Key) && pair.Value > 0)) continue;
                map.Table.Add(ComfortOf(upgrades));
                var index = map.Table.Count;
                foreach (var row in BuildLobby.LobbyRows(lobby.Level, lobby.Height))
                {
                    if (!map.Cells.TryGetValue(row, out var cells))
                    {
                        cells = new byte[(int)Levels.LastColumn + 1];
                        map.Cells[row] = cells;
                    }
                    var from = (int)JsMath.Max(0, lobby.X0);
                    var to = (int)JsMath.Min(lobby.X1 + 1, cells.Length);
                    for (var column = from; column < to; column++) cells[column] = (byte)index;
                }
            }
            return map;
        }

        /// <summary>
        /// The comfort lookup of a tower. Built once for each lobbies record and grid; a tower with no
        /// lobby upgrades gets an empty map at once.
        /// </summary>
        private static ComfortMap ComfortMapOf(TowerState state)
        {
            var lobbies = state.Lobbies;
            if (lobbies == null) return NoComfort;
            if (ComfortCache.TryGetValue(lobbies, out var kept) && ReferenceEquals(kept.Grid, state.Grid)) return kept.Map;
            var map = BuildComfort(state);
            ComfortCache.Remove(lobbies);
            ComfortCache.Add(lobbies, new ComfortMemo(state.Grid, map));
            return map;
        }

        /// <summary>The comfort of a lobby cell with upgrades, or null for every other cell.</summary>
        public static LobbyComfort? LobbyComfortAt(TowerState state, double level, double column)
        {
            var map = ComfortMapOf(state);
            if (map.Table.Count == 0) return null;
            var index = 0;
            if (map.Cells.TryGetValue(level, out var cells) && JsMath.IsInteger(column) && column >= 0 && column < cells.Length)
            {
                index = cells[(int)column];
            }
            return index == 0 ? null : map.Table[index - 1];
        }

        /// <summary>
        /// The stress a minute in this cell gives: its noise and dirt, less what the music, the lighting and
        /// the plants of an upgraded lobby take off, and less again near a garden, a lounge or a library.
        /// </summary>
        public static double CellStressPerMinute(TowerState state, double level, double column)
        {
            var parts = CellStressParts(state, level, column);
            return parts.Noise + parts.Dirt;
        }

        private static readonly Felt FeelAll = new Felt(true, true);

        /// <summary>The stress a minute in this cell gives, split into its noise part and its dirt part.</summary>
        public static (double Noise, double Dirt) CellStressParts(TowerState state, double level, double column, Felt? felt = null)
        {
            felt ??= FeelAll;
            var heat = Heat.HeatOf(state);
            var noise = felt.Noise ? Heat.ValueAt(heat.Noise, level, column) : 0;
            var dirt = felt.Dirt ? Heat.ValueAt(heat.Dirt, level, column) : 0;
            var scale = ComfortUnits.CalmAt(state, level, column);
            var comfort = LobbyComfortAt(state, level, column);
            if (comfort != null)
            {
                noise *= comfort.Noise;
                dirt *= comfort.Dirt;
                scale *= comfort.Stress;
            }
            return (Heat.StressPerMinute(noise, 0) * scale, Heat.StressPerMinute(0, dirt) * scale);
        }
    }
}
