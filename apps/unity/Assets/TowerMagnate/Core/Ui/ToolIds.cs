using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The ids of the build bar's tools: the three fixed tools, and the unit types of the catalog
    /// (Units.UnitTypes), which are the build tools' ids. The unit ids that code names are listed
    /// here; the rest come from the catalog.
    /// </summary>
    public static class ToolIds
    {
        public const string Inspect = "inspect";
        public const string Bulldozer = "bulldozer";
        public const string Hand = "hand";

        public const string Floor = "floor";
        public const string Lobby = "lobby";

        /// <summary>The Lupa, the Topadora and the Manito, in the bar's order.</summary>
        public static readonly IReadOnlyList<string> Fixed = new[] { Inspect, Bulldozer, Hand };

        /// <summary>The build tools: every unit type of the catalog, in catalog order.</summary>
        public static IReadOnlyList<string> Units => Engine.Shared.Units.UnitTypes;

        public static bool IsFixed(string id) => id == Inspect || id == Bulldozer || id == Hand;

        /// <summary>True for a fixed tool or a unit type of the catalog.</summary>
        public static bool IsKnown(string id) => IsFixed(id) || Array.IndexOf(Engine.Shared.Units.UnitTypes, id) >= 0;
    }
}
