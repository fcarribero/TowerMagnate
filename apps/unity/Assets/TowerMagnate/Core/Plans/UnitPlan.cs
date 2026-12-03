using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>The sprites a unit box shows, as UnitPlan picks them.</summary>
    public readonly struct UnitSprites
    {
        /// <summary>The back wall by day; SpriteRef.None when the unit has no art, and the box takes FlatColor.</summary>
        public readonly SpriteRef Day;
        /// <summary>The back wall by night; the day sprite when there is no night copy.</summary>
        public readonly SpriteRef Night;
        /// <summary>Built underground: the art is the windowless -underground copy.</summary>
        public readonly bool Buried;
        /// <summary>The unit has a seeded interior and the sprite is its bare room.</summary>
        public readonly bool BareRoom;
        /// <summary>RGBA8 color of the unit's category, for a unit with no art.</summary>
        public readonly uint FlatColor;

        public UnitSprites(SpriteRef day, SpriteRef night, bool buried, bool bareRoom, uint flatColor)
        {
            Day = day;
            Night = night;
            Buried = buried;
            BareRoom = bareRoom;
            FlatColor = flatColor;
        }
    }

    /// <summary>
    /// Picks the sprite of a built unit or a construction site, as planUnit of
    /// apps/web/src/render/unitPlan.ts picks its subject and state, and the tape a unit wears. The
    /// venue state planUnit reads from openVenues, the hour, staffed and serving comes in the
    /// unit's Closed and Crewless, which LayoutBuilder works out with IsVenueClosed.
    /// </summary>
    public static class UnitPlan
    {
        /// <summary>Art subjects with windows and a windowless &lt;state&gt;-underground copy (UNDERGROUND_ART).</summary>
        static readonly HashSet<string> UndergroundArt = new HashSet<string>(StringComparer.Ordinal)
        {
            "units/housekeeping", "units/library", "units/lounge", "units/coworking", "units/security",
            "units/medical-center", "units/suite", "units/party-hall",
        };

        /// <summary>The unit types of render/interior INTERIOR_SPECS whose bare room is not their own subject.</summary>
        static readonly Dictionary<string, string> InteriorSubject = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "office", "units/office" },
            { "condo", "units/condo" },
            { "single-room", "units/single-room" },
            { "double-room", "units/double-room" },
            { "suite", "units/suite" },
            { "housekeeping", "units/housekeeping" },
            { "cleaning-room", "units/housekeeping" },
            { "fast-food", "units/fast-food" },
            { "restaurant", "units/restaurant" },
            { "security", "units/security" },
            { "medical-center", "units/medical-center" },
            { "parking-space", "units/parking-space" },
            { "obrador", "units/housekeeping" },
            { "library", "units/library" },
            { "lounge", "units/lounge" },
            { "coworking", "units/coworking" },
            { "gym", "units/gym" },
            { "spa", "units/spa" },
            { "daycare", "units/daycare" },
            { "viewpoint", "units/viewpoint" },
            { "terrace", "units/terrace" },
            { "helipad", "units/helipad" },
            { "rooftop-pool", "units/rooftop-pool" },
            { "retail-shop", "units/retail-shop" },
        };

        /// <summary>The four retail lines in the order the seed's top two bits pick them (RETAIL_LINES).</summary>
        static readonly string[] RetailLines = { "units/retail-shop", "units/retail-shop-books", "units/retail-shop-grocery", "units/retail-shop-electronics" };

        /// <summary>Units drawn with another unit's sprites (SPRITE_SUBJECT).</summary>
        static readonly Dictionary<string, string> BorrowedSubject = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "obrador", "housekeeping" },
            { "cleaning-room", "housekeeping" },
            { "garden", "retail-shop" },
            { "data-center", "medical-center" },
        };

        static readonly (string empty, string occupied) DefaultStates = ("empty", "occupied");
        static readonly (string, string) ServiceStates = ("closed", "occupied");
        static readonly (string, string) AmenityStates = ("empty", "empty");
        static readonly (string, string) ShopStates = ("open", "busy");

        /// <summary>SPRITE_STATES: the sprite states of an empty and an occupied unit.</summary>
        static readonly Dictionary<string, (string empty, string occupied)> SpriteStates = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
        {
            { "security", ServiceStates },
            { "medical-center", ServiceStates },
            { "recycling-center", ServiceStates },
            { "subway-station", ServiceStates },
            { "parking-ramp", ServiceStates },
            { "parking-space", ServiceStates },
            { "housekeeping", ServiceStates },
            { "obrador", ServiceStates },
            { "cleaning-room", ServiceStates },
            { "lounge", AmenityStates },
            { "coworking", AmenityStates },
            { "library", AmenityStates },
            { "gym", AmenityStates },
            { "daycare", AmenityStates },
            { "spa", AmenityStates },
            { "viewpoint", AmenityStates },
            { "terrace", AmenityStates },
            { "helipad", AmenityStates },
            { "rooftop-pool", AmenityStates },
            { "garden", ("open", "open") },
            { "data-center", ("occupied", "occupied") },
            { "fast-food", ShopStates },
            { "restaurant", ShopStates },
            { "retail-shop", ShopStates },
            { "cinema", ("empty", "show") },
            { "party-hall", ("empty", "party") },
            { "cathedral", ("empty", "wedding") },
        };

        /// <summary>The fill of a unit with no art, by catalog category; any other category is #b0b0b0.</summary>
        static readonly Dictionary<string, uint> CategoryColors = new Dictionary<string, uint>(StringComparer.Ordinal)
        {
            { "residential", BoxInstance.Rgba(0xc9, 0xa2, 0x7a) },
            { "commerce-and-entertainment", BoxInstance.Rgba(0xd0, 0x7a, 0x5a) },
            { "offices", BoxInstance.Rgba(0x8a, 0xa0, 0xb8) },
            // The catalog keeps offices and housing in one category; it takes the offices color.
            { "offices-and-housing", BoxInstance.Rgba(0x8a, 0xa0, 0xb8) },
            { "services", BoxInstance.Rgba(0x9b, 0xb5, 0x8a) },
            { "hotel", BoxInstance.Rgba(0xb4, 0x8a, 0xb4) },
            { "transport", BoxInstance.Rgba(0xa0, 0xa0, 0xa0) },
        };

        static readonly uint OtherColor = BoxInstance.Rgba(0xb0, 0xb0, 0xb0);

        /// <summary>UnitVisual.Category order, as LayoutBuilder writes it.</summary>
        static readonly string[] Categories =
        {
            "structure", "transport", "offices-and-housing", "hotel", "commerce-and-entertainment", "services",
        };

        /// <summary>"units/" + type for every type, made once so picking a sprite builds no string.</summary>
        static readonly Dictionary<string, string> OwnSubject = new Dictionary<string, string>(StringComparer.Ordinal);

        [ThreadStatic] static SpriteCache? cache;

        /// <summary>The day and night sprites of each subject and state, for one catalog. Per thread.</summary>
        sealed class SpriteCache
        {
            public AtlasCatalog? Catalog;
            public readonly Dictionary<(string subject, string state), (SpriteRef day, SpriteRef night)> Sprites =
                new Dictionary<(string, string), (SpriteRef, SpriteRef)>();
        }

        static UnitPlan()
        {
            foreach (var type in Balance.UnitCatalog.Keys)
            {
                OwnSubject[type] = "units/" + type;
            }
        }

        /// <summary>Units drawn as unit boxes: not structure, not transport, and of a fixed height.</summary>
        public static bool IsPlacedUnit(string type)
        {
            if (!Balance.UnitCatalog.TryGetValue(type, out var definition)) return false;
            return definition.Category != "structure" && definition.Category != "transport" && definition.Height is FixedHeight;
        }

        /// <summary>The sprite state of an empty or occupied unit, such as "open" for an empty fast food.</summary>
        public static string SpriteState(string type, bool occupied)
        {
            var states = SpriteStates.TryGetValue(type, out var found) ? found : DefaultStates;
            return occupied ? states.occupied : states.empty;
        }

        /// <summary>The flat color of a catalog category.</summary>
        public static uint CategoryColor(string category) => CategoryColors.TryGetValue(category, out var color) ? color : OtherColor;

        /// <summary>
        /// The subject and state planUnit picks by day. The state carries the -underground suffix of a
        /// buried unit; a unit with a seeded interior shows its bare room, state "empty".
        /// </summary>
        public static (string Subject, string State, bool BareRoom, bool Buried) PickSprite(UnitVisual unit)
        {
            var state = UnitState(unit, false);
            // As `unit.look ?? fixedSeed` in unitPlan.ts: a look of 0 is a seed like any other.
            var seeded = unit.HasInteriorSeed && InteriorSubject.ContainsKey(unit.Type);
            string subject;
            if (seeded)
            {
                subject = unit.Type == "retail-shop" ? RetailLines[((uint)unit.InteriorSeed >> 30) & 3] : InteriorSubject[unit.Type];
            }
            else
            {
                subject = UnseededSubject(unit.Type);
            }
            var buried = unit.Level < 0 && UndergroundArt.Contains(subject);
            var shown = seeded ? "empty" : state;
            return (subject, buried ? Underground(shown) : shown, seeded, buried);
        }

        /// <summary>
        /// The sprites of a unit box. Any thread; each thread keeps its own lookup cache. A state whose
        /// art shows people is drawn from PersonArt.PeopleFreeState, so no unit box shows a person.
        /// </summary>
        public static UnitSprites SpritesOf(UnitVisual unit, AtlasCatalog catalog)
        {
            var (subject, state, bareRoom, buried) = PickSprite(unit);
            return Sprites(subject, state, buried, bareRoom, unit.Category, catalog);
        }

        /// <summary>"units/" + the type, or the type whose art it borrows (SPRITE_SUBJECT).</summary>
        static string UnseededSubject(string unitType)
        {
            var type = BorrowedSubject.TryGetValue(unitType, out var borrowed) ? borrowed : unitType;
            return OwnSubject.TryGetValue(type, out var own) ? own : "units/" + type;
        }

        static UnitSprites Sprites(string subject, string state, bool buried, bool bareRoom, byte categoryIndex, AtlasCatalog catalog)
        {
            var sprites = cache ??= new SpriteCache();
            if (!ReferenceEquals(sprites.Catalog, catalog))
            {
                sprites.Catalog = catalog;
                sprites.Sprites.Clear();
            }
            if (!sprites.Sprites.TryGetValue((subject, state), out var found))
            {
                // A state whose art shows people (staff, guests, customers) is drawn from a people-free state.
                var drawn = PersonArt.UnitStateShowsAPerson(state) ? PersonArt.PeopleFreeState(state) : state;
                var day = catalog.Find(subject + "/" + drawn + "_day");
                if (day.IsNone && drawn != state) day = catalog.Find(subject + "/" + (buried ? "empty-underground" : "empty") + "_day");
                var night = day.IsNone ? SpriteRef.None : catalog.Find(catalog.IdOf(day).Replace("_day", "_night"));
                found = (day, night.IsNone ? day : night);
                sprites.Sprites.Add((subject, state), found);
            }
            var category = categoryIndex < Categories.Length ? Categories[categoryIndex] : "";
            return new UnitSprites(found.day, found.night, buried, bareRoom, CategoryColor(category));
        }

        /// <summary>
        /// Whether a venue with opening hours (VENUE_HOURS: fast food, restaurant, retail shop) is
        /// outside them at step: isOpenNow of unitPlan.ts with openVenuesAt(step) and the hour of the
        /// step. A venue serving customers is open; a fast food with hours its player set (hoursOpen
        /// and hoursClose in whole hours, -1 for none) uses those. Any other type is never closed.
        /// </summary>
        public static bool IsVenueClosed(string type, bool serving, int hoursOpen, int hoursClose, double step)
        {
            if (!PeopleSchedules.VenueHours.TryGetValue(type, out var hours)) return false;
            if (serving) return false;
            if (type == "fast-food" && hoursOpen >= 0 && hoursClose >= 0)
            {
                var hour = Math.Floor(step / StepsPerHour) % 24;
                return !(hour >= hoursOpen && hour < hoursClose);
            }
            var minute = Math.Floor(step / StepsPerMinute) % MinutesPerDay;
            return !(minute >= hours.Open && minute < hours.Close);
        }

        const double StepsPerMinute = 6;
        const double StepsPerHour = 360;
        const double MinutesPerDay = 24 * 60;

        /// <summary>The unit with ForRent and ForSale set as planUnit's availability: a listed office, condo or retail shop drawn empty.</summary>
        public static UnitVisual WithMarks(UnitVisual unit)
        {
            var bare = unit.Listed && UnitState(unit, false) == "empty";
            unit.ForRent = bare && (unit.Type == "office" || unit.Type == "retail-shop");
            unit.ForSale = bare && unit.Type == "condo";
            return unit;
        }

        /// <summary>
        /// The subject and state planUnit draws a construction site with: the unit's own art (never a
        /// seeded room) in the state of an empty, leased unit, with the -underground suffix when buried.
        /// </summary>
        public static (string Subject, string State, bool Buried) PickSiteSprite(SiteVisual site)
        {
            var unit = SiteUnit(site);
            var state = UnitState(unit, true);
            var subject = UnseededSubject(unit.Type);
            var buried = unit.Level < 0 && UndergroundArt.Contains(subject);
            return (subject, buried ? Underground(state) : state, buried);
        }

        /// <summary>The sprites of a site's unit, which its stages show rising. Any thread, as SpritesOf.</summary>
        public static UnitSprites SpritesOfSite(SiteVisual site, AtlasCatalog catalog)
        {
            var (subject, state, buried) = PickSiteSprite(site);
            return Sprites(subject, state, buried, false, CategoryOf(site.Type), catalog);
        }

        /// <summary>A site as planUnit sees it while building: variant empty, leased, nobody inside.</summary>
        static UnitVisual SiteUnit(SiteVisual site) => new UnitVisual
        {
            Id = site.Id,
            Type = site.Type,
            X = site.X,
            Level = site.Level,
            Width = site.Width,
            Height = site.Height,
            Variant = UnitVariant.Empty,
            Leased = true,
            Closed = site.Closed,
        };

        static byte CategoryOf(string type) =>
            Balance.UnitCatalog.TryGetValue(type, out var definition) ? (byte)Math.Max(0, Array.IndexOf(Categories, definition.Category)) : (byte)0;

        /// <summary>The state a seeded interior is drawn in: unitState of unitPlan.ts, which planUnit hands to the interior.</summary>
        public static string InteriorState(UnitVisual unit) => UnitState(unit, false);

        /// <summary>
        /// unitState of unitPlan.ts. A unit being built (a site) has no staffed field, so it is never
        /// crewless, and a hotel room being built is bare instead of vacant.
        /// </summary>
        static string UnitState(UnitVisual unit, bool building)
        {
            var type = unit.Type;
            if (type == "retail-shop" && !unit.Leased) return "empty";
            if (unit.Closed && PeopleSchedules.VenueHours.ContainsKey(type)) return "closed";
            if (unit.Crewless && !building)
            {
                // CREWLESS_STATES: shops and food have a closed sprite, the halls their empty one.
                switch (type)
                {
                    case "retail-shop":
                    case "fast-food":
                    case "restaurant": return "closed";
                    case "cinema":
                    case "party-hall": return "empty";
                }
            }
            var hotelRoom = type == "single-room" || type == "double-room" || type == "suite";
            if (hotelRoom && unit.Variant == UnitVariant.Dirty) return "dirty";
            if (hotelRoom && unit.Variant == UnitVariant.Infested) return "infested";
            if (unit.Variant == UnitVariant.Disconnected && type == "parking-space") return "disconnected";
            if (unit.Variant == UnitVariant.Sleeping && (type == "condo" || hotelRoom)) return "sleeping";
            var taken = unit.Occupied || unit.Variant == UnitVariant.Occupied;
            if (type == "office" || type == "condo" || hotelRoom)
            {
                // Not taken: the bare room (a hotel room is furnished, without luggage). Taken: lit with someone in, dark without.
                if (!taken) return hotelRoom && !building ? "vacant" : "empty";
                return unit.Inside ? "occupied" : "closed";
            }
            return SpriteState(type, taken);
        }

        static string Underground(string state)
        {
            switch (state)
            {
                case "empty": return "empty-underground";
                case "closed": return "closed-underground";
                case "occupied": return "occupied-underground";
                case "sleeping": return "sleeping-underground";
                case "vacant": return "vacant-underground";
                case "dirty": return "dirty-underground";
                case "infested": return "infested-underground";
                case "party": return "party-underground";
                default: return state + "-underground";
            }
        }
    }
}
