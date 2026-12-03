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
    /// Picks the sprite of a built unit, as planUnit of apps/web/src/render/unitPlan.ts picks its
    /// subject and state. The layout has no venue hours, crews or customers yet, so every venue is
    /// drawn open and staffed. A retail shop counts as leased when it is occupied, which is what the
    /// layout builder makes of a lease.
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
            var state = UnitState(unit);
            // As `unit.look ?? fixedSeed` in unitPlan.ts: a look of 0 is a seed like any other.
            var seeded = unit.HasInteriorSeed && InteriorSubject.ContainsKey(unit.Type);
            string subject;
            if (seeded)
            {
                subject = unit.Type == "retail-shop" ? RetailLines[((uint)unit.InteriorSeed >> 30) & 3] : InteriorSubject[unit.Type];
            }
            else
            {
                var type = BorrowedSubject.TryGetValue(unit.Type, out var borrowed) ? borrowed : unit.Type;
                subject = OwnSubject.TryGetValue(type, out var own) ? own : "units/" + type;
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
            var category = unit.Category < Categories.Length ? Categories[unit.Category] : "";
            return new UnitSprites(found.day, found.night, buried, bareRoom, CategoryColor(category));
        }

        /// <summary>The state a seeded interior is drawn in: unitState of unitPlan.ts, which planUnit hands to the interior.</summary>
        public static string InteriorState(UnitVisual unit) => UnitState(unit);

        /// <summary>unitState of unitPlan.ts for a built unit, with every venue open and staffed.</summary>
        static string UnitState(UnitVisual unit)
        {
            var type = unit.Type;
            if (type == "retail-shop" && !unit.Occupied) return "empty";
            var hotelRoom = type == "single-room" || type == "double-room" || type == "suite";
            if (hotelRoom && unit.Variant == UnitVariant.Dirty) return "dirty";
            if (hotelRoom && unit.Variant == UnitVariant.Infested) return "infested";
            if (unit.Variant == UnitVariant.Disconnected && type == "parking-space") return "disconnected";
            if (unit.Variant == UnitVariant.Sleeping && (type == "condo" || hotelRoom)) return "sleeping";
            var taken = unit.Occupied || unit.Variant == UnitVariant.Occupied;
            if (type == "office" || type == "condo" || hotelRoom)
            {
                // Not taken: the bare room (a hotel room is furnished, without luggage). Taken: lit with someone in, dark without.
                if (!taken) return hotelRoom ? "vacant" : "empty";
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
