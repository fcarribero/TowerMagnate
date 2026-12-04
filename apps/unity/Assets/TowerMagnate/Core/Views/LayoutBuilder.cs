using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EnginePeople = TowerMagnate.Engine.People;
using SharedPeople = TowerMagnate.Engine.Shared.People;
using SharedPricing = TowerMagnate.Engine.Shared.Pricing;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Builds the layout snapshot of a tower, as buildSnapshot of packages/host does for the web
    /// client: the structure rows, the lobby heights, every unit and site with its look, the
    /// transports and the shafts. Simulation thread only: it calls the engine.
    /// </summary>
    public static class LayoutBuilder
    {
        /// <summary>The toolbar categories in the order of UnitVisual.Category.</summary>
        static readonly string[] Categories =
        {
            "structure", "transport", "offices-and-housing", "hotel", "commerce-and-entertainment", "services",
        };

        static readonly double StaffKind = Array.IndexOf(SharedPeople.PersonKinds, "staff");

        /// <summary>
        /// The catalog is not read yet: it is here for the sprite lookups the unit and prop renderers
        /// add, and may be null. overlay is the host's overlay, which the chunks draw the checker for.
        /// </summary>
        public static LayoutSnapshot Build(TowerState state, int version, AtlasCatalog? catalog, OverlayKind overlay = OverlayKind.Normal)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var disconnected = new HashSet<string>(UnitConnections.DisconnectedUnits(state), StringComparer.Ordinal);
            ComputeUnits(state, disconnected, overlay, null, null, out var units, out var sites);
            return new LayoutSnapshot(
                version,
                BuildRows(state.Grid),
                state.Grid.MainLobbyHeight.HasValue ? (int)state.Grid.MainLobbyHeight.Value : 0,
                BuildSkyLobbyHeights(state.Grid),
                units,
                sites,
                BuildTransports(state),
                BuildShafts(state),
                disconnected,
                overlay);
        }

        static StructureRow?[] BuildRows(GridState grid)
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            foreach (var entry in grid.Levels.Entries)
            {
                var level = int.Parse(entry.Key, CultureInfo.InvariantCulture);
                rows[WorldMap.LevelIndex(level)] = StructureRowOf(entry.Value);
            }
            return rows;
        }

        /// <summary>
        /// The structureString of snapshot.ts: '.' empty, 'f' floor, 'l' lobby, 'r' ruins. A row with ruins
        /// also keeps its structure alone, which the placement check reads (the engine keeps the floor or
        /// lobby under a ruin).
        /// </summary>
        static StructureRow StructureRowOf(LevelRow row)
        {
            var cells = new char[WorldMap.Columns];
            for (var column = 0; column < cells.Length; column++) cells[column] = '.';
            foreach (var span in row.Structure) Fill(cells, span, span.Kind == "lobby" ? 'l' : 'f');
            string? structure = null;
            foreach (var span in row.Occupants)
            {
                if (span.Occupant.Kind != "ruins") continue;
                structure ??= new string(cells);
                Fill(cells, span, 'r');
            }
            return new StructureRow(new string(cells), structure);
        }

        static void Fill(char[] cells, ColumnSpan span, char mark)
        {
            var end = Math.Min((int)span.X1, cells.Length - 1);
            for (var column = Math.Max((int)span.X0, 0); column <= end; column++) cells[column] = mark;
        }

        static byte[] BuildSkyLobbyHeights(GridState grid)
        {
            var heights = new byte[LayoutSnapshot.LevelCount];
            foreach (var entry in grid.SkyLobbyHeights.Entries)
            {
                heights[WorldMap.LevelIndex(int.Parse(entry.Key, CultureInfo.InvariantCulture))] = (byte)entry.Value;
            }
            return heights;
        }

        static TransportVisual[] BuildTransports(TowerState state)
        {
            var transports = new TransportVisual[state.Transports.Count];
            var next = 0;
            foreach (var transport in state.Transports.Values)
            {
                transports[next++] = new TransportVisual
                {
                    Id = transport.Id,
                    Type = (byte)(transport.Type == "stairs" ? 0 : 1),
                    X = (int)transport.X,
                    Level = (int)transport.Level,
                };
            }
            return transports;
        }

        static ShaftVisual[] BuildShafts(TowerState state)
        {
            var shafts = new ShaftVisual[state.Shafts.Count];
            var next = 0;
            foreach (var shaft in state.Shafts.Values) shafts[next++] = CarViews.ShaftOf(shaft);
            return shafts;
        }

        /// <summary>
        /// Works out the state of every unit and site: variant, occupied, inside, the venue state
        /// planUnit reads (closed outside its hours at this step, without its crew), the tapes and the
        /// garbage, and a site's percent. The same rules as buildSnapshot and unitSource.ts. Called
        /// when the layout is built and by the unit state tracker; the disconnected set comes from the
        /// layout.
        /// </summary>
        internal static void ComputeUnits(TowerState state, HashSet<string> disconnected, out UnitVisual[] units, out SiteVisual[] sites) =>
            ComputeUnits(state, disconnected, OverlayKind.Normal, null, null, out units, out sites);

        // Working sets of ComputeUnits, cleared on each call. It runs on the simulation thread; ThreadStatic
        // keeps a test thread that calls it from sharing them.
        [ThreadStatic] static HashSet<double>? homesScratch;
        [ThreadStatic] static HashSet<double>? sleepingScratch;
        [ThreadStatic] static HashSet<double>? insideScratch;
        [ThreadStatic] static HashSet<double>? parkedScratch;

        static HashSet<double> Cleared(ref HashSet<double>? set)
        {
            set ??= new HashSet<double>();
            set.Clear();
            return set;
        }

        /// <summary>
        /// ComputeUnits that writes into spareUnits and spareSites when they have the right length, so a
        /// caller that keeps the arrays of a refresh that changed nothing does not allocate new ones.
        /// A site's price band needs the appraisal of its type worked out, so it is filled only while
        /// the overlay is Precios, the one overlay that reads it.
        /// </summary>
        internal static void ComputeUnits(TowerState state, HashSet<string> disconnected, OverlayKind overlay, UnitVisual[]? spareUnits, SiteVisual[]? spareSites,
            out UnitVisual[] units, out SiteVisual[] sites)
        {
            var pool = state.People;
            var homes = Cleared(ref homesScratch);
            var sleeping = Cleared(ref sleepingScratch);
            var inside = Cleared(ref insideScratch);
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var home = pool.HomeUnit[slot];
                if (home != EnginePeople.NoHomeUnit)
                {
                    if (pool.Kind[slot] != StaffKind) homes.Add(home);
                    if (OutsideTower.IsAsleep(pool, slot)) sleeping.Add(home);
                }
                if (OutsideTower.IsOutsideTower(pool, slot) || Trek.TrekPhaseAt(pool, slot) != "idle") continue;
                var occupant = Grid.OccupantAt(state.Grid, pool.Level[slot], pool.Column[slot]);
                if (!(occupant is UnitOccupant unitOccupant)) continue;
                var unitNumber = EnginePeople.ParseUnitNumber(unitOccupant.Id);
                if (unitNumber == null) continue;
                // A hotel room only counts its own guests while it is occupied: a maid cleaning it does not turn its light on.
                if (state.Units.TryGetValue(unitOccupant.Id, out var room) && room.Hotel != null
                    && (room.Hotel.State != "occupied" || home != unitNumber.Value)) continue;
                inside.Add(unitNumber.Value);
            }
            var parked = Cleared(ref parkedScratch);
            foreach (var space in state.Parking.Spaces.Values)
            {
                if (space > 0) parked.Add(space);
            }

            units = spareUnits != null && spareUnits.Length == state.Units.Count ? spareUnits : new UnitVisual[state.Units.Count];
            var next = 0;
            foreach (var unit in state.Units.Values)
            {
                var number = EnginePeople.ParseUnitNumber(unit.Id) ?? double.NaN;
                var occupied = (homes.Contains(number) && unit.Hotel == null) || IsTaken(unit) || parked.Contains(number);
                var definition = DefinitionOf(unit.Type);
                var serving = unit.Venue != null && VenueVisitors.CustomersInsideVenue(state, number) > 0;
                // The player's hours are sent for a fast food only (unitView of snapshot.ts).
                var hours = unit.Type == "fast-food" ? unit.Hours : null;
                units[next++] = UnitPlan.WithMarks(new UnitVisual
                {
                    Id = unit.Id,
                    Type = unit.Type,
                    X = (int)unit.X,
                    Level = (int)unit.Level,
                    Width = (int)definition.Width,
                    Height = FloorsOf(definition),
                    Variant = VariantOf(unit, occupied, disconnected.Contains(unit.Id), sleeping.Contains(number)),
                    Occupied = occupied,
                    Inside = inside.Contains(number),
                    InteriorSeed = unchecked((int)(uint)(unit.Look ?? FixedSeedOf(unit.Type))),
                    HasInteriorSeed = unit.Look.HasValue || FixedSeedOf(unit.Type) != 0,
                    Category = (byte)Math.Max(0, Array.IndexOf(Categories, definition.Category)),
                    // A type that cannot be listed has no listed field, which planUnit reads as listed.
                    Listed = !IsListable(unit.Type) || unit.Listed,
                    Leased = unit.Lease != null,
                    Garbage = (byte)Math.Min(255, Math.Max(0, unit.Venue?.Garbage ?? 0)),
                    Crewless = PeopleSchedules.VenueStaff.ContainsKey(unit.Type) && !VenueStaff.IsVenueStaffed(state, unit),
                    Closed = UnitPlan.IsVenueClosed(unit.Type, serving, hours == null ? -1 : (int)hours.Open, hours == null ? -1 : (int)hours.Close, state.Step),
                    Grade = GradeOf(unit),
                    PriceLevel = SharedPricing.IsPricedType(unit.Type) ? LevelOf(SharedPricing.PriceBand(unit.Price, unit.Appraisal)) : PriceLevel.None,
                    RoomState = RoomStateOf(unit.Hotel?.State),
                });
            }

            sites = spareSites != null && spareSites.Length == state.Sites.Count ? spareSites : new SiteVisual[state.Sites.Count];
            next = 0;
            AppraisalFactors? factors = null;
            foreach (var site in state.Sites.Values)
            {
                var sitePrice = PriceLevel.None;
                if (overlay == OverlayKind.Price && SharedPricing.IsPricedType(site.Type))
                {
                    factors ??= Appraisal.AppraisalFactorsOf(state);
                    // siteView of snapshot.ts: the site's price, 0 when it has none, against siteAppraisal.
                    sitePrice = LevelOf(SharedPricing.PriceBand(site.Price ?? 0, Appraisal.ComputeAppraisal(state, site.Type, factors)));
                }
                var definition = DefinitionOf(site.Type);
                sites[next++] = new SiteVisual
                {
                    Id = site.Id,
                    Type = site.Type,
                    X = (int)site.X,
                    Level = (int)site.Level,
                    Width = (int)definition.Width,
                    Height = FloorsOf(definition),
                    Variant = disconnected.Contains(site.Id) ? UnitVariant.Disconnected : UnitVariant.Empty,
                    Percent = (int)Math.Floor(Construction.SiteProgress(site) * 100),
                    Closed = UnitPlan.IsVenueClosed(site.Type, false, -1, -1, state.Step),
                    PriceLevel = sitePrice,
                };
            }
        }

        /// <summary>
        /// The seed of a type whose rooms all look alike (interiorSpecOf(type).fixedSeed of the web
        /// client), used when the unit has no look of its own: the three hotel room types. 0 for
        /// every other type.
        /// </summary>
        static double FixedSeedOf(string type)
        {
            switch (type)
            {
                case "single-room": return 3180791942;
                case "double-room": return 3180791949;
                case "suite": return 3180792047;
                default: return 0;
            }
        }

        /// <summary>evaluationOverlay of snapshot.ts: the stored grade of an evaluated unit (EVALUATED_TYPES).</summary>
        static UnitGrade GradeOf(Unit unit)
        {
            switch (unit.Type)
            {
                case "office":
                case "retail-shop":
                case "condo":
                case "single-room":
                case "double-room":
                case "suite":
                    break;
                default:
                    return UnitGrade.None;
            }
            switch (unit.Evaluation)
            {
                case "good": return UnitGrade.Good;
                case "fair": return UnitGrade.Fair;
                case "poor": return UnitGrade.Poor;
                default: return UnitGrade.None;
            }
        }

        static PriceLevel LevelOf(string band)
        {
            switch (band)
            {
                case SharedPricing.BandHigh: return PriceLevel.High;
                case SharedPricing.BandLow: return PriceLevel.Low;
                default: return PriceLevel.Normal;
            }
        }

        /// <summary>hotelOverlay of snapshot.ts: the state of a hotel room.</summary>
        static RoomState RoomStateOf(string? state)
        {
            switch (state)
            {
                case "clean": return RoomState.Clean;
                case "occupied": return RoomState.Occupied;
                case "dirty": return RoomState.Dirty;
                case "infested": return RoomState.Infested;
                default: return RoomState.None;
            }
        }

        static bool IsListable(string type) => type == "condo" || type == "office" || type == "retail-shop";

        static UnitDefinition DefinitionOf(string type) =>
            Balance.UnitCatalog.TryGetValue(type, out var definition)
                ? definition
                : throw new InvalidOperationException("The unit catalog has no type " + type);

        /// <summary>The floors a unit stands over: its fixed height, or 1 for a type whose height is chosen.</summary>
        static int FloorsOf(UnitDefinition definition) => definition.Height is FixedHeight fixedHeight ? (int)fixedHeight.Floors : 1;

        /// <summary>A unit with a tenant, owners or a guest is taken even before anyone of its household is in the tower.</summary>
        static bool IsTaken(Unit unit) => unit.Lease != null || unit.Sale != null || unit.Hotel?.State == "occupied";

        static UnitVariant VariantOf(Unit unit, bool occupied, bool disconnected, bool sleeping)
        {
            var roomState = unit.Hotel?.State;
            if (roomState == "dirty") return UnitVariant.Dirty;
            if (roomState == "infested") return UnitVariant.Infested;
            if (disconnected) return UnitVariant.Disconnected;
            if (sleeping) return UnitVariant.Sleeping;
            return occupied ? UnitVariant.Occupied : UnitVariant.Empty;
        }
    }
}
