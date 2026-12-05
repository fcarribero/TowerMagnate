using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// One tool of the build bar. The numbers come from the catalog (Balance.UnitCatalog): the width
    /// in cells, the height in levels (the first choice for the lobby, 0 for an elevator shaft), the
    /// price drawn on the tile (one unit, one cell, or a shaft with its first car) and the stars that
    /// unlock it. Fixed tools have no category, size or price.
    /// </summary>
    public sealed class ToolInfo
    {
        internal ToolInfo(string id, string nameKey, string? shortNameKey, string? category, int width, int height, double price, int unlockStars, string icon, UnitDefinition? unit)
        {
            Id = id;
            NameKey = nameKey;
            ShortNameKey = shortNameKey;
            Category = category;
            Width = width;
            Height = height;
            Price = price;
            UnlockStars = unlockStars;
            Icon = icon;
            Unit = unit;
        }

        public string Id { get; }

        /// <summary><c>unit.&lt;id&gt;</c> for a build tool, <c>tool.&lt;id&gt;</c> for a fixed tool.</summary>
        public string NameKey { get; }

        /// <summary><c>tool.short.&lt;id&gt;</c> when the table has one, else null.</summary>
        public string? ShortNameKey { get; }

        /// <summary>The category id, null for a fixed tool.</summary>
        public string? Category { get; }

        public int Width { get; }

        public int Height { get; }

        public double Price { get; }

        public int UnlockStars { get; }

        /// <summary>An icon name of IconPaths.</summary>
        public string Icon { get; }

        public bool IsFixed => Unit == null;

        internal UnitDefinition? Unit { get; }
    }

    /// <summary>A tab of the build bar and its tools, sorted by unlock stars, then catalog order.</summary>
    public sealed class ToolCategory
    {
        internal ToolCategory(string id, IReadOnlyList<ToolInfo> tools)
        {
            Id = id;
            NameKey = "category." + id;
            ShortNameKey = "category.short." + id;
            Tools = tools;
        }

        public string Id { get; }

        public string NameKey { get; }

        /// <summary>The short label's key; the table may not have it (Hotel).</summary>
        public string ShortNameKey { get; }

        public IReadOnlyList<ToolInfo> Tools { get; }
    }

    /// <summary>
    /// Port of the web's toolbarModel.ts and toolIcons.ts: the fixed tools, the categories in the
    /// design order with their tools, the lock by stars, and the texts of the tiles, the detail
    /// box and the tooltips. Names, sizes, prices and stars come from the C# catalog only.
    /// </summary>
    public sealed class ToolbarModel
    {
        public const int DefaultLobbyHeight = 1;

        static readonly string[] CategoryOrder =
        {
            "structure",
            "transport",
            "offices-and-housing",
            "hotel",
            "commerce-and-entertainment",
            "services",
        };

        /// <summary>The short tile names the string table has (<c>tool.short.*</c>).</summary>
        static readonly HashSet<string> ShortNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "bulldozer", "condo", "double-room", "parking-ramp", "restaurant", "retail-shop", "security", "single-room",
        };

        /// <summary>toolIcons.ts TOOL_ICONS.</summary>
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ToolIds.Inspect] = "lupa",
            [ToolIds.Bulldozer] = "topa",
            [ToolIds.Hand] = "mano",
            ["floor"] = "structure",
            ["lobby"] = "structure",
            ["stairs"] = "stairs",
            ["escalator"] = "escalator",
            ["standard-elevator"] = "elevator",
            ["service-elevator"] = "elevatorService",
            ["express-elevator"] = "elevatorExpress",
            ["office"] = "offices",
            ["condo"] = "offices",
            ["fast-food"] = "food",
            ["restaurant"] = "food",
            ["single-room"] = "bed",
            ["double-room"] = "bed",
            ["suite"] = "bed",
            ["housekeeping"] = "housekeeping",
            ["security"] = "services",
            ["retail-shop"] = "commerce",
            ["cinema"] = "film",
            ["party-hall"] = "party",
            ["medical-center"] = "medical",
            ["parking-ramp"] = "parking",
            ["parking-space"] = "parking",
            ["recycling-center"] = "recycle",
            ["subway-station"] = "transport",
            ["cathedral"] = "generic",
            ["obrador"] = "tools",
            ["cleaning-room"] = "housekeeping",
            ["garden"] = "garden",
            ["lounge"] = "lounge",
            ["library"] = "library",
            ["gym"] = "gym",
            ["daycare"] = "user",
            ["spa"] = "lounge",
            ["coworking"] = "offices",
            ["data-center"] = "generic",
            ["terrace"] = "garden",
            ["viewpoint"] = "eye",
            ["rooftop-pool"] = "lounge",
            ["helipad"] = "generic",
        };

        static readonly Dictionary<string, ToolInfo> ById = new Dictionary<string, ToolInfo>(StringComparer.Ordinal);

        static ToolbarModel()
        {
            var fixedTools = new List<ToolInfo>();
            foreach (var id in ToolIds.Fixed)
            {
                var tool = new ToolInfo(id, "tool." + id, ShortKey(id), null, 0, 0, 0, 0, Icons[id], null);
                fixedTools.Add(tool);
                ById[id] = tool;
            }
            FixedTools = fixedTools;

            var types = Units.UnitTypes;
            var categories = new List<ToolCategory>();
            foreach (var category in CategoryOrder)
            {
                var tools = new List<(ToolInfo Tool, int Order)>();
                for (var order = 0; order < types.Length; order++)
                {
                    var unit = Balance.UnitCatalog[types[order]];
                    if (unit.Category != category) continue;
                    var tool = new ToolInfo(unit.Type, "unit." + unit.Type, ShortKey(unit.Type), category, (int)unit.Width, HeightOf(unit), TilePrice(unit), (int)unit.UnlockStars, Icons[unit.Type], unit);
                    tools.Add((tool, order));
                    ById[unit.Type] = tool;
                }
                tools.Sort((a, b) => a.Tool.UnlockStars != b.Tool.UnlockStars ? a.Tool.UnlockStars.CompareTo(b.Tool.UnlockStars) : a.Order.CompareTo(b.Order));
                categories.Add(new ToolCategory(category, tools.ConvertAll(entry => entry.Tool)));
            }
            Categories = categories;

            var lobby = Balance.UnitCatalog[ToolIds.Lobby].Height;
            LobbyHeights = lobby is ChoiceHeight choice
                ? choice.Floors.ConvertAll(floors => (int)floors)
                : new List<int> { DefaultLobbyHeight };
        }

        ToolbarModel()
        {
        }

        /// <summary>The six tabs in the design order.</summary>
        public static IReadOnlyList<ToolCategory> Categories { get; }

        /// <summary>The Lupa, the Topadora and the Manito.</summary>
        public static IReadOnlyList<ToolInfo> FixedTools { get; }

        /// <summary>The lobby heights the detail box offers (1, 2 and 3).</summary>
        public static IReadOnlyList<int> LobbyHeights { get; }

        /// <summary>The tool with this id; throws for an unknown id.</summary>
        public static ToolInfo Tool(string id)
        {
            if (TryTool(id, out var tool)) return tool;
            throw new ArgumentException("No tool " + id, nameof(id));
        }

        public static bool TryTool(string id, out ToolInfo tool)
        {
            if (id != null && ById.TryGetValue(id, out var found))
            {
                tool = found;
                return true;
            }
            tool = null!;
            return false;
        }

        public static ToolCategory? Category(string id)
        {
            foreach (var category in Categories)
            {
                if (category.Id == id) return category;
            }
            return null;
        }

        /// <summary>A build tool whose unlock stars are above the tower's rating. Fixed tools never are.</summary>
        public static bool Locked(ToolInfo tool, int stars) => !tool.IsFixed && tool.UnlockStars > stars;

        /// <summary>The tools of a category the tower's stars have unlocked, in the category's order.</summary>
        public static IReadOnlyList<ToolInfo> Unlocked(ToolCategory category, int stars)
        {
            var shown = new List<ToolInfo>();
            foreach (var tool in category.Tools)
            {
                if (!Locked(tool, stars)) shown.Add(tool);
            }
            return shown;
        }

        /// <summary>The categories with at least one unlocked tool, in the design order.</summary>
        public static IReadOnlyList<ToolCategory> VisibleCategories(int stars)
        {
            var shown = new List<ToolCategory>();
            foreach (var category in Categories)
            {
                if (Unlocked(category, stars).Count > 0) shown.Add(category);
            }
            return shown;
        }

        /// <summary>The tool's name as the detail box shows it.</summary>
        public static string Name(StringTable strings, ToolInfo tool) => strings.Get(tool.NameKey);

        /// <summary>The name on the tile: the short form when the table has one.</summary>
        public static string TileName(StringTable strings, ToolInfo tool) =>
            tool.ShortNameKey != null ? strings.Get(tool.ShortNameKey) : strings.Get(tool.NameKey);

        /// <summary>The tab's short label, or the full one when there is no short one.</summary>
        public static string CategoryShortName(StringTable strings, string category)
        {
            var key = "category.short." + category;
            return strings.Has(key) ? strings.Get(key) : strings.Get("category." + category);
        }

        /// <summary>sizeText in toolbarModel.ts: <c>9 x 1 casilleros</c>, the shaft and transport texts. Empty for a fixed tool.</summary>
        public static string SizeText(StringTable strings, ToolInfo tool)
        {
            var unit = tool.Unit;
            if (unit == null) return "";
            switch (unit.Height)
            {
                case ShaftHeight shaft:
                    return shaft.MaxFloorsServed == null
                        ? strings.Get(StringKeys.SizeShaftExpress)
                        : strings.Format(StringKeys.SizeShaft, ("w", Digits(unit.Width)));
                case var _ when unit.LimitGroup == "stairs-and-escalators":
                    return strings.Get(StringKeys.SizeTransport);
                case ChoiceHeight choice:
                    return strings.Format(StringKeys.Size, ("w", Digits(unit.Width)), ("h", JoinChoices(strings, choice.Floors)));
                case FixedHeight height:
                    return strings.Format(StringKeys.Size, ("w", Digits(unit.Width)), ("h", Digits(height.Floors)));
                default:
                    return "";
            }
        }

        /// <summary>The price drawn on the tile: one unit, one cell, or a shaft with its first car. Empty for a fixed tool.</summary>
        public static string PriceText(ToolInfo tool) => tool.IsFixed ? "" : UiFormat.Money(tool.Price);

        /// <summary>priceText in toolbarModel.ts, for the detail box and the tooltip: <c>$500 por casillero</c>, the shaft text.</summary>
        public static string PriceDetailText(StringTable strings, ToolInfo tool)
        {
            var unit = tool.Unit;
            if (unit == null) return "";
            switch (unit.Cost)
            {
                case PerCellCost cell:
                    return strings.Format(StringKeys.PricePerCell, ("price", UiFormat.Money(cell.Amount)));
                case ShaftCost shaft:
                    return strings.Format(StringKeys.PriceShaft, ("total", UiFormat.Money(shaft.ShaftAmount + shaft.PerCarAmount)), ("car", UiFormat.Money(shaft.PerCarAmount)));
                case PerUnitCost perUnit:
                    return UiFormat.Money(perUnit.Amount);
                default:
                    return "";
            }
        }

        /// <summary>tooltipLines in toolbarModel.ts without the unlock line: <c>Oficina: $40.000</c>, then the size. A fixed tool shows its name.</summary>
        public static string TooltipText(StringTable strings, ToolInfo tool)
        {
            if (tool.IsFixed) return Name(strings, tool);
            return Name(strings, tool) + ": " + PriceDetailText(strings, tool) + "\n" + SizeText(strings, tool);
        }

        static string? ShortKey(string id) => ShortNames.Contains(id) ? "tool.short." + id : null;

        static int HeightOf(UnitDefinition unit)
        {
            switch (unit.Height)
            {
                case FixedHeight height:
                    return (int)height.Floors;
                case ChoiceHeight choice:
                    return choice.Floors.Count > 0 ? (int)choice.Floors[0] : DefaultLobbyHeight;
                default:
                    return 0;
            }
        }

        static double TilePrice(UnitDefinition unit)
        {
            switch (unit.Cost)
            {
                case PerUnitCost perUnit:
                    return perUnit.Amount;
                case PerCellCost cell:
                    return cell.Amount;
                case ShaftCost shaft:
                    return shaft.ShaftAmount + shaft.PerCarAmount;
                default:
                    return 0;
            }
        }

        /// <summary><c>1, 2 o 3</c>: the values joined with commas, the last one with ui.sizeOrList.</summary>
        static string JoinChoices(StringTable strings, List<double> values)
        {
            if (values.Count < 2)
            {
                var single = new StringBuilder();
                foreach (var value in values) single.Append(Digits(value));
                return single.ToString();
            }
            var head = new StringBuilder();
            for (var index = 0; index < values.Count - 1; index++)
            {
                if (index > 0) head.Append(", ");
                head.Append(Digits(values[index]));
            }
            return strings.Format(StringKeys.SizeOrList, ("list", head.ToString()), ("last", Digits(values[values.Count - 1])));
        }

        static string Digits(double value) => value.ToString("0", CultureInfo.InvariantCulture);
    }
}
