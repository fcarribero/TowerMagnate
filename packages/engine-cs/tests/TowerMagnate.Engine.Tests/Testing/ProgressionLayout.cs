using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class Slot
    {
        public Slot(string type, double x, double level)
        {
            Type = type;
            X = x;
            Level = level;
        }

        public string Type { get; }
        public double X { get; }
        public double Level { get; }
    }

    /// <summary>
    /// Port of testing/progression-layout.ts: the tower the progression bot builds, 100 floors over
    /// columns 20 to 355, with a transport core in the middle and units on both sides of it.
    /// </summary>
    internal static class ProgressionLayout
    {
        public const double TowerX0 = 20;
        public const double TowerX1 = 355;
        public const double CoreX0 = 138;
        public const double CoreX1 = 213;
        private const double RightX0 = CoreX1 + 1;
        private const double LeftX1 = CoreX0 - 1;

        /// <summary>Local shaft columns in the order a zone opens them.</summary>
        public static readonly double[] LocalShaftColumns = { 198, 210, 150, 138 };
        public const double WalkwayRightX0 = 202;
        public const double WalkwayLeftX1 = 197;
        public const double SkyLobbyX0 = 170;
        public static readonly double[] ExpressShaftColumns = { 170, 184 };

        public static readonly double[] SkyLobbies = { 15, 30, 45, 60, 75, 90 };
        public const int ZoneCount = 7;
        public const int TopZone = 6;
        public const double CathedralX = RightX0;
        public const double CathedralLevel = 101;

        public static readonly double[] ParkingLevels = { -1, -2, -3, -4 };
        public const double ParkingRampX = TowerX0;
        public const double RecyclingLevel = -6;
        public const double SubwayX = TowerX0;
        public const double SubwayLevel = -9;

        /// <summary>Lowest and highest level a zone's local shafts serve.</summary>
        public static (double Bottom, double Top) ZoneRange(int zone)
        {
            if (zone == 0) return (1, 14);
            if (zone == TopZone) return (90, CathedralLevel);
            var bottom = SkyLobbies[zone - 1];
            return (bottom, bottom + 14);
        }

        public static int ZoneOf(double level)
        {
            if (level < 15) return 0;
            return (int)Math.Min(TopZone, Math.Floor(level / 15));
        }

        private static readonly Dictionary<double, string> ZoneZeroUses = new Dictionary<double, string>
        {
            [2] = "offices", [3] = "condos", [4] = "services", [5] = "condos", [6] = "offices",
            [7] = "hotelA", [8] = "hotelB", [9] = "shops", [10] = "condos", [11] = "offices",
            [12] = "condos", [13] = "condos", [14] = "offices",
        };

        /// <summary>Uses of the 14 levels above a sky lobby.</summary>
        private static readonly string[] UpperZoneUses =
        {
            "offices", "condos", "fastFood", "offices", "condos", "offices", "condos",
            "shops", "offices", "condos", "offices", "condos", "offices", "condos",
        };

        public static string? FloorUse(double level)
        {
            if (level < 2 || level > 100) return null;
            if (level < 15) return ZoneZeroUses.TryGetValue(level, out var use) ? use : null;
            var offset = (int)(level % 15);
            if (offset == 0) return "skyLobby";
            return offset - 1 < UpperZoneUses.Length ? UpperZoneUses[offset - 1] : null;
        }

        private static double WidthOf(string type) => Balance.UnitCatalog[type].Width;

        /// <summary>Fills one side from the core outward with the given types, repeating the last one.</summary>
        private static List<Slot> FillSide(double level, string side, IReadOnlyList<string> types, bool repeatLast = true, double skipColumns = 0)
        {
            var slots = new List<Slot>();
            var limit = side == "right" ? TowerX1 - RightX0 + 1 : LeftX1 - TowerX0 + 1;
            var used = skipColumns;
            var index = 0;
            while (index < types.Count || repeatLast)
            {
                var type = types[Math.Min(index, types.Count - 1)];
                var width = WidthOf(type);
                if (used + width > limit) break;
                var x = side == "right" ? RightX0 + used : LeftX1 - used - width + 1;
                slots.Add(new Slot(type, x, level));
                used += width;
                index += 1;
            }
            return slots;
        }

        private static List<Slot> BothSides(double level, IReadOnlyList<string> types, bool repeatLast = true)
        {
            var right = FillSide(level, "right", types, repeatLast);
            var left = FillSide(level, "left", types, repeatLast);
            var slots = new List<Slot>();
            for (var index = 0; index < Math.Max(right.Count, left.Count); index++)
            {
                if (index < right.Count) slots.Add(right[index]);
                if (index < left.Count) slots.Add(left[index]);
            }
            return slots;
        }

        /// <summary>Hotel rooms: suites nearest the core, then doubles, then singles.</summary>
        private static readonly string[] HotelRooms =
        {
            "suite", "suite", "double-room", "double-room", "double-room", "double-room", "single-room",
        };

        /// <summary>Housekeeping and the stair flight to the second hotel level sit next to the core.</summary>
        private static List<Slot> HotelLevel(double level, bool withStairs)
        {
            var right = new List<Slot> { new Slot("housekeeping", RightX0, level) };
            var stairsX = RightX0 + WidthOf("housekeeping");
            if (withStairs) right.Add(new Slot("stairs", stairsX, level));
            var used = WidthOf("housekeeping") + WidthOf("stairs");
            var rooms = FillSide(level, "right", HotelRooms, true, used);
            var left = FillSide(level, "left", HotelRooms);
            return right.Concat(rooms).Concat(left).ToList();
        }

        /// <summary>Services sit on the right, next to the core, so they never stretch the main lobby.</summary>
        private static List<Slot> ServicesLevel(double level, int medicalCenters)
        {
            var services = new List<string> { "security" };
            for (var count = 0; count < medicalCenters; count++) services.Add("medical-center");
            services.Add("fast-food");
            var right = FillSide(level, "right", services);
            var left = FillSide(level, "left", new[] { "fast-food" });
            return right.Concat(left).ToList();
        }

        /// <summary>Every unit planned for a level above ground, in build order.</summary>
        public static List<Slot> LevelSlots(double level)
        {
            switch (FloorUse(level))
            {
                case "offices": return BothSides(level, new[] { "office" });
                case "condos": return BothSides(level, new[] { "condo" });
                case "fastFood": return BothSides(level, new[] { "fast-food" });
                case "shops": return BothSides(level, new[] { "restaurant", "retail-shop" });
                case "hotelA": return HotelLevel(level, true);
                case "hotelB": return HotelLevel(level, false);
                case "services": return ServicesLevel(level, 2);
                case "skyLobby": return ServicesLevel(level, 3);
                default: return new List<Slot>();
            }
        }

        /// <summary>Service units are built on demand, not in the growth order.</summary>
        public static bool IsOnDemand(string type) => type == "security" || type == "medical-center";

        /// <summary>Columns between the core and the slot's far edge; the right side comes before the left.</summary>
        private static double BuildRank(Slot slot)
        {
            if (slot.X > CoreX1) return slot.X + WidthOf(slot.Type) - RightX0;
            return 1_000 + LeftX1 - slot.X;
        }

        /// <summary>The growth order of a zone without the on-demand services.</summary>
        public static List<Slot> GrowthSlots(int zone)
        {
            var (bottom, top) = ZoneRange(zone);
            var slots = new List<Slot>();
            var last = Math.Min(top, 100);
            for (var level = Math.Max(bottom, 2); level <= last; level++)
            {
                slots.AddRange(LevelSlots(level).Where(slot => !IsOnDemand(slot.Type)));
            }
            JsArray.StableSort(slots, (a, b) =>
            {
                var byRank = BuildRank(a).CompareTo(BuildRank(b));
                return byRank != 0 ? byRank : a.Level.CompareTo(b.Level);
            });
            return slots;
        }

        /// <summary>Spots for on-demand service units of one type, nearest the ground first.</summary>
        public static List<Slot> ServiceSlots(string type)
        {
            var levels = new List<double> { 4 };
            levels.AddRange(SkyLobbies);
            var slots = new List<Slot>();
            foreach (var level in levels)
            {
                slots.AddRange(LevelSlots(level).Where(slot => slot.Type == type));
            }
            return slots;
        }
    }
}
