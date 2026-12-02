using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>A run of cells on one level, from column x0 to x1 inclusive.</summary>
    public class ColumnSpan
    {
        public double X0 { get; set; }
        public double X1 { get; set; }
    }

    public class StructureSpan : ColumnSpan
    {
        /// <summary>"floor" or "lobby".</summary>
        public string Kind { get; set; } = "";
    }

    /// <summary>What fills a span of cells: a unit, a transport, a shaft or ruins. Tagged by `kind`.</summary>
    [JsonConverter(typeof(OccupantRefConverter))]
    public abstract class OccupantRef
    {
        protected OccupantRef(string kind)
        {
            Kind = kind;
        }

        [JsonProperty("kind", Order = -2)]
        public string Kind { get; }
    }

    public sealed class UnitOccupant : OccupantRef
    {
        public UnitOccupant() : base("unit") { }
        public string Id { get; set; } = "";
    }

    public sealed class TransportOccupant : OccupantRef
    {
        public TransportOccupant() : base("transport") { }
        public string Id { get; set; } = "";
        /// <summary>"footprint" or "landing".</summary>
        public string Part { get; set; } = "";
    }

    public sealed class ShaftOccupant : OccupantRef
    {
        public ShaftOccupant() : base("shaft") { }
        public string Id { get; set; } = "";
    }

    public sealed class RuinsOccupant : OccupantRef
    {
        public RuinsOccupant() : base("ruins") { }
    }

    public sealed class OccupantRefConverter : TaggedUnionConverter<OccupantRef>
    {
        public OccupantRefConverter() : base("kind", new Dictionary<string, Type>
        {
            ["unit"] = typeof(UnitOccupant),
            ["transport"] = typeof(TransportOccupant),
            ["shaft"] = typeof(ShaftOccupant),
            ["ruins"] = typeof(RuinsOccupant),
        })
        { }
    }

    public class OccupantSpan : ColumnSpan
    {
        public OccupantRef Occupant { get; set; } = new RuinsOccupant();
    }

    public class LevelRow
    {
        /// <summary>Sorted by x0, never overlapping, adjacent spans of the same kind merged.</summary>
        public List<StructureSpan> Structure { get; set; } = new List<StructureSpan>();
        /// <summary>Sorted by x0, never overlapping.</summary>
        public List<OccupantSpan> Occupants { get; set; } = new List<OccupantSpan>();
    }

    public class GridState
    {
        /// <summary>Only levels that hold structure or occupants have a row, keyed by level.</summary>
        public JsRecord<LevelRow> Levels { get; set; } = new JsRecord<LevelRow>();
        /// <summary>Set by the first lobby built on level 1; null until then.</summary>
        public double? MainLobbyHeight { get; set; }
        /// <summary>Keyed by sky lobby floor, set by the first lobby built there.</summary>
        public JsRecord<double> SkyLobbyHeights { get; set; } = new JsRecord<double>();
    }

    /// <summary>
    /// The upgrades of one lobby, kept with the columns its base level spanned when they were last
    /// written.
    /// </summary>
    public class LobbyUpgrades : ColumnSpan
    {
        /// <summary>The lobby's base level: 1 or a sky lobby floor.</summary>
        public double Level { get; set; }
        public JsRecord<double> Upgrades { get; set; } = new JsRecord<double>();
    }
}
