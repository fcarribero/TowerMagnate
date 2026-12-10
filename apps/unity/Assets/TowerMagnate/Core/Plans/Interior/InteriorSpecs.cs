// The interior specs of apps/web/src/render/interior, one per unit type, as data. Ported from the
// TypeScript specs; InteriorTests.SpecsMatchTheTypeScript compares every field with interior.json.
using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>Every interior spec by unit type (INTERIOR_SPECS), with the four retail lines (RETAIL_LINES).</summary>
    public static class InteriorSpecs
    {
        public static readonly InteriorSpec Office = new InteriorSpec
        {
            UnitType = "office",
            Group = "office",
            BaseSprite = "units/office/empty_day",
            Room = new InteriorRoom(108, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(8, 6, 21, 12), new InteriorRect(50, 6, 21, 12) },
            Zones = new[] { new InteriorZone("room", 3, 104) },
            Catalog = new[]
            {
                Kind("workstation", 1, InteriorMount.Floor, false, 24, 20, 4, 4, looks: new[] { "busy" }, flip: true),
                Kind("workstation-metal", 1, InteriorMount.Floor, false, 24, 20, 3, 4, looks: new[] { "busy" }, flip: true),
                Kind("workstation-dual", 1, InteriorMount.Floor, false, 24, 20, 2, 4, looks: new[] { "busy" }, flip: true),
                Kind("workstation-laptop", 1, InteriorMount.Floor, false, 24, 20, 2, 4, looks: new[] { "busy" }, flip: true),
                Kind("meeting-table", 1, InteriorMount.Floor, false, 42, 14, 1, 1, looks: new[] { "busy" }),
                Kind("copier", 1, InteriorMount.Floor, false, 18, 20, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("partition", 1, InteriorMount.Floor, true, 5, 21, 2, 2),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 3, 2, flip: true),
                Kind("filing-cabinet", 0, InteriorMount.Floor, false, 9, 20, 3, 2),
                Kind("filing-cabinet-low", 0, InteriorMount.Floor, false, 9, 14, 3, 2),
                Kind("bookshelf", 0, InteriorMount.Floor, false, 18, 29, 2, 1),
                Kind("credenza", 0, InteriorMount.Floor, true, 21, 15, 2, 1, flip: true),
                Kind("water-cooler", 0, InteriorMount.Floor, false, 9, 21, 2, 1),
                Kind("coffee-station", 0, InteriorMount.Floor, false, 18, 18, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("plant-tall", 0, InteriorMount.Floor, true, 12, 26, 3, 2, flip: true),
                Kind("plant-small", 0, InteriorMount.Floor, true, 8, 12, 3, 2, flip: true),
                Kind("trash-bin", 0, InteriorMount.Floor, true, 8, 8, 2, 1),
                Kind("coat-rack", 0, InteriorMount.Floor, true, 9, 27, 1, 1, flip: true),
                Kind("sofa", 0, InteriorMount.Floor, true, 27, 14, 1, 1),
                Kind("locker", 0, InteriorMount.Floor, false, 12, 26, 1, 1),
                Kind("safe", 0, InteriorMount.Floor, false, 12, 12, 1, 1),
                Kind("vending-machine", 0, InteriorMount.Floor, false, 15, 30, 1, 1, looks: new[] { "busy" }),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 3, 1),
                Kind("picture-small", 0, InteriorMount.Wall, true, 12, 9, 3, 2),
                Kind("picture-wide", 0, InteriorMount.Wall, true, 21, 12, 2, 1),
                Kind("whiteboard", 0, InteriorMount.Wall, false, 27, 15, 2, 1),
                Kind("corkboard", 0, InteriorMount.Wall, false, 18, 12, 2, 1),
                Kind("wall-shelf", 0, InteriorMount.Wall, true, 14, 8, 2, 1, flip: true),
                Kind("certificate", 0, InteriorMount.Wall, true, 8, 9, 2, 2),
                Kind("calendar", 0, InteriorMount.Wall, true, 8, 11, 2, 1),
                Kind("wall-screen", 0, InteriorMount.Wall, false, 24, 15, 1, 1, looks: new[] { "busy" }),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 3, null, 0.6, "workstation", "workstation-metal", "workstation-dual", "workstation-laptop"),
                        Roll(0, 2, null, null, "meeting-table", "copier", "partition"),
                        Roll(1, 4, null, null, "plant-medium", "filing-cabinet", "filing-cabinet-low", "bookshelf", "credenza", "water-cooler", "coffee-station", "plant-tall", "plant-small", "trash-bin", "coat-rack", "sofa", "locker", "safe", "vending-machine"),
                        Roll(1, 3, null, null, "clock", "picture-small", "picture-wide", "whiteboard", "corkboard", "wall-shelf", "certificate", "calendar", "wall-screen"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "mixed",
                    Name = "Two fixed desks, the rest random",
                    Fixed = new[] { new FixedProp("workstation", 9), new FixedProp("workstation", 51) },
                    Rolls = new[]
                    {
                        Roll(2, 2, null, 1, "workstation", "workstation-metal", "workstation-dual", "workstation-laptop"),
                        Roll(0, 1, null, null, "meeting-table", "copier", "partition"),
                        Roll(1, 3, null, null, "plant-medium", "filing-cabinet", "filing-cabinet-low", "bookshelf", "credenza", "water-cooler", "coffee-station", "plant-tall", "plant-small", "trash-bin", "coat-rack", "sofa", "locker", "safe", "vending-machine"),
                        Roll(1, 3, null, null, "clock", "picture-small", "picture-wide", "whiteboard", "corkboard", "wall-shelf", "certificate", "calendar", "wall-screen"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old office)",
                    Fixed = new[] { new FixedProp("workstation", 9), new FixedProp("workstation", 51), new FixedProp("plant-medium", 41), new FixedProp("filing-cabinet", 83) },
                    Rolls = new[]
                    {
                        Roll(2, 2, null, 1, "workstation", "workstation-metal", "workstation-dual", "workstation-laptop"),
                        Roll(0, 0, null, null, "meeting-table", "copier", "partition"),
                        Roll(0, 0, null, null, "plant-medium", "filing-cabinet", "filing-cabinet-low", "bookshelf", "credenza", "water-cooler", "coffee-station", "plant-tall", "plant-small", "trash-bin", "coat-rack", "sofa", "locker", "safe", "vending-machine"),
                        Roll(0, 0, null, null, "clock", "picture-small", "picture-wide", "whiteboard", "corkboard", "wall-shelf", "certificate", "calendar", "wall-screen"),
                    },
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Condo = new InteriorSpec
        {
            UnitType = "condo",
            Group = "condo",
            BaseSprite = "units/condo/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(53, 6, 21, 12), new InteriorRect(140, 6, 21, 12) },
            Zones = new[] { new InteriorZone("living", 3, 125), new InteriorZone("bedroom", 131, 188) },
            Catalog = new[]
            {
                Kind("sofa", 1, InteriorMount.Floor, false, 29, 12, 3, 1, looks: new[] { "busy" }, zones: new[] { "living" }),
                Kind("armchair", 1, InteriorMount.Floor, true, 14, 14, 2, 2, flip: true, zones: new[] { "living" }),
                Kind("coffee-table", 1, InteriorMount.Floor, true, 21, 8, 2, 1, looks: new[] { "busy" }, zones: new[] { "living" }),
                Kind("dining-table", 1, InteriorMount.Floor, false, 36, 17, 2, 1, looks: new[] { "busy" }, zones: new[] { "living" }),
                Kind("bed", 1, InteriorMount.Floor, false, 38, 12, 1, 1, looks: new[] { "busy", "sleep" }, flip: true, zones: new[] { "bedroom" }),
                Kind("kitchen", 0, InteriorMount.Floor, false, 27, 36, 1, 1, looks: new[] { "busy" }, flip: true, zones: new[] { "living" }),
                Kind("fridge", 0, InteriorMount.Floor, false, 14, 30, 2, 1, flip: true, zones: new[] { "living" }),
                Kind("tv-stand", 0, InteriorMount.Floor, false, 18, 18, 3, 1, looks: new[] { "busy" }, zones: new[] { "living" }),
                Kind("bookshelf", 0, InteriorMount.Floor, true, 18, 29, 2, 1),
                Kind("floor-lamp", 0, InteriorMount.Floor, true, 8, 20, 2, 2, looks: new[] { "busy" }),
                Kind("plant-small", 0, InteriorMount.Floor, true, 8, 9, 3, 2, flip: true),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("plant-tall", 0, InteriorMount.Floor, true, 12, 26, 2, 1, flip: true),
                Kind("nightstand", 0, InteriorMount.Floor, false, 9, 18, 3, 2, looks: new[] { "busy" }, zones: new[] { "bedroom" }),
                Kind("wardrobe", 0, InteriorMount.Floor, false, 21, 32, 2, 1, zones: new[] { "bedroom" }),
                Kind("dresser", 0, InteriorMount.Floor, true, 21, 15, 2, 1, flip: true, zones: new[] { "bedroom" }),
                Kind("mirror", 0, InteriorMount.Wall, true, 9, 15, 2, 1, zones: new[] { "bedroom" }),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1, zones: new[] { "living" }),
                Kind("picture-small", 0, InteriorMount.Wall, true, 12, 9, 3, 2),
                Kind("picture-wide", 0, InteriorMount.Wall, true, 21, 12, 2, 1),
                Kind("wall-shelf", 0, InteriorMount.Wall, true, 14, 8, 2, 1, flip: true),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "kitchen"),
                        Roll(1, 1, null, null, "bed"),
                        Roll(1, 3, null, null, "nightstand", "wardrobe", "dresser"),
                        Roll(2, 5, null, null, "sofa", "armchair", "coffee-table", "dining-table", "tv-stand", "fridge", "bookshelf"),
                        Roll(0, 3, null, null, "floor-lamp", "plant-small", "plant-medium", "plant-tall"),
                        Roll(1, 4, null, null, "mirror", "clock", "picture-small", "picture-wide", "wall-shelf"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "mixed",
                    Name = "Fixed kitchen and bed, the rest random",
                    Fixed = new[] { new FixedProp("kitchen", 20), new FixedProp("bed", 150) },
                    Rolls = new[]
                    {
                        Roll(1, 3, null, null, "nightstand", "wardrobe", "dresser"),
                        Roll(2, 5, null, null, "sofa", "armchair", "coffee-table", "dining-table", "tv-stand", "fridge", "bookshelf"),
                        Roll(0, 3, null, null, "floor-lamp", "plant-small", "plant-medium", "plant-tall"),
                        Roll(1, 4, null, null, "mirror", "clock", "picture-small", "picture-wide", "wall-shelf"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old condo)",
                    Fixed = new[] { new FixedProp("kitchen", 20), new FixedProp("plant-small", 48), new FixedProp("sofa", 56), new FixedProp("floor-lamp", 87), new FixedProp("tv-stand", 101), new FixedProp("nightstand", 135), new FixedProp("bed", 150) },
                    Rolls = Array.Empty<InteriorRoll>(),
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
                State("sleeping", "sleep", "closed", 0.3, 0.6),
            },
        };

        public static readonly InteriorSpec SingleRoom = new InteriorSpec
        {
            UnitType = "single-room",
            Group = "hotel",
            BaseSprite = "units/single-room/empty_day",
            Room = new InteriorRoom(48, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(23, 6, 14, 11) },
            Zones = new[] { new InteriorZone("room", 3, 44) },
            Catalog = new[]
            {
                Kind("bed-single", 1, InteriorMount.Floor, false, 23, 12, 2, 1, looks: new[] { "sleep", "dirty" }, flip: true),
                Kind("suitcase", 0, InteriorMount.Floor, true, 9, 11, 2, 1, hiddenIn: new[] { "vacant", "dirty", "infested" }),
                Kind("towels", 0, InteriorMount.Floor, true, 8, 3, 2, 1, flip: true, hiddenIn: new[] { "vacant", "closed", "occupied", "sleeping" }),
                Kind("nightstand", 0, InteriorMount.Floor, false, 9, 18, 3, 2, looks: new[] { "busy" }),
                Kind("minibar", 0, InteriorMount.Floor, false, 9, 9, 2, 1),
                Kind("luggage-rack", 0, InteriorMount.Floor, false, 12, 8, 2, 1),
                Kind("plant-small", 0, InteriorMount.Floor, true, 8, 9, 3, 1, flip: true),
                Kind("wall-lamp", 0, InteriorMount.Wall, false, 8, 8, 2, 2, looks: new[] { "busy" }),
                Kind("mirror", 0, InteriorMount.Wall, true, 9, 15, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("picture-small", 0, InteriorMount.Wall, true, 12, 9, 3, 2),
                Kind("picture-wide", 0, InteriorMount.Wall, true, 21, 12, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "bed-single"),
                        Roll(1, 1, null, null, "suitcase"),
                        Roll(1, 1, null, null, "towels"),
                        Roll(0, 1, null, null, "nightstand", "minibar", "luggage-rack", "plant-small"),
                        Roll(0, 2, null, null, "wall-lamp", "mirror", "clock", "picture-small", "picture-wide"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old room)",
                    Fixed = new[] { new FixedProp("bed-single", 20), new FixedProp("wall-lamp", 37), new FixedProp("suitcase", 9), new FixedProp("towels", 27) },
                    Rolls = Array.Empty<InteriorRoll>(),
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("vacant", "idle", null, 0, 0.55),
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
                State("sleeping", "sleep", "closed", 0.3, 0.6),
                State("dirty", "dirty", null, 0, 0.55, "hotel/overlay/single-room-grime"),
                State("infested", "dirty", null, 0, 0.55, "hotel/overlay/single-room-grime", "hotel/overlay/single-room-roaches"),
            },
            FixedSeed = 3180791942u,
        };

        public static readonly InteriorSpec DoubleRoom = new InteriorSpec
        {
            UnitType = "double-room",
            Group = "hotel",
            BaseSprite = "units/double-room/empty_day",
            Room = new InteriorRoom(72, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(26, 6, 21, 11) },
            Zones = new[] { new InteriorZone("room", 3, 68) },
            Catalog = new[]
            {
                Kind("bed-double", 1, InteriorMount.Floor, false, 33, 12, 2, 1, looks: new[] { "sleep", "dirty" }, flip: true),
                Kind("armchair", 1, InteriorMount.Floor, true, 12, 12, 2, 1, looks: new[] { "dirty" }, flip: true),
                Kind("writing-desk", 1, InteriorMount.Floor, false, 21, 17, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("suitcase", 0, InteriorMount.Floor, true, 9, 11, 2, 1, hiddenIn: new[] { "vacant", "dirty", "infested" }),
                Kind("towels", 0, InteriorMount.Floor, true, 8, 3, 2, 1, flip: true, hiddenIn: new[] { "vacant", "closed", "occupied", "sleeping" }),
                Kind("nightstand", 0, InteriorMount.Floor, false, 9, 18, 3, 2, looks: new[] { "busy" }),
                Kind("minibar", 0, InteriorMount.Floor, false, 9, 9, 2, 1),
                Kind("luggage-rack", 0, InteriorMount.Floor, false, 12, 8, 2, 1),
                Kind("dresser", 0, InteriorMount.Floor, true, 21, 15, 2, 1, flip: true),
                Kind("floor-lamp", 0, InteriorMount.Floor, true, 8, 20, 2, 1, looks: new[] { "busy" }),
                Kind("plant-small", 0, InteriorMount.Floor, true, 8, 9, 3, 1, flip: true),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("wall-lamp", 0, InteriorMount.Wall, false, 8, 8, 2, 2, looks: new[] { "busy" }),
                Kind("mirror", 0, InteriorMount.Wall, true, 9, 15, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("picture-small", 0, InteriorMount.Wall, true, 12, 9, 3, 2),
                Kind("picture-wide", 0, InteriorMount.Wall, true, 21, 12, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "bed-double"),
                        Roll(1, 1, null, null, "suitcase"),
                        Roll(1, 1, null, null, "towels"),
                        Roll(1, 2, null, null, "nightstand"),
                        Roll(1, 3, null, null, "armchair", "writing-desk", "minibar", "luggage-rack", "dresser", "floor-lamp", "plant-small", "plant-medium"),
                        Roll(0, 2, null, null, "wall-lamp", "mirror", "clock", "picture-small", "picture-wide"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old room)",
                    Fixed = new[] { new FixedProp("bed-double", 20), new FixedProp("nightstand", 52), new FixedProp("plant-small", 61), new FixedProp("suitcase", 6), new FixedProp("towels", 30) },
                    Rolls = Array.Empty<InteriorRoll>(),
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("vacant", "idle", null, 0, 0.55),
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
                State("sleeping", "sleep", "closed", 0.3, 0.6),
                State("dirty", "dirty", null, 0, 0.55, "hotel/overlay/double-room-grime"),
                State("infested", "dirty", null, 0, 0.55, "hotel/overlay/double-room-grime", "hotel/overlay/double-room-roaches"),
            },
            FixedSeed = 3180791949u,
        };

        public static readonly InteriorSpec Suite = new InteriorSpec
        {
            UnitType = "suite",
            Group = "hotel",
            BaseSprite = "units/suite/empty_day",
            Room = new InteriorRoom(120, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(23, 6, 21, 11), new InteriorRect(83, 6, 21, 11) },
            Zones = new[] { new InteriorZone("living", 3, 69), new InteriorZone("wall", 70, 74), new InteriorZone("bedroom", 75, 116) },
            Catalog = new[]
            {
                Kind("bed-double", 1, InteriorMount.Floor, false, 33, 12, 2, 1, looks: new[] { "sleep", "dirty" }, flip: true),
                Kind("armchair", 1, InteriorMount.Floor, true, 12, 12, 2, 1, looks: new[] { "dirty" }, flip: true),
                Kind("coffee-table", 1, InteriorMount.Floor, true, 12, 11, 2, 1, looks: new[] { "busy", "dirty" }),
                Kind("writing-desk", 1, InteriorMount.Floor, false, 21, 17, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("suitcase", 0, InteriorMount.Floor, true, 9, 11, 2, 1, hiddenIn: new[] { "vacant", "dirty", "infested" }),
                Kind("towels", 0, InteriorMount.Floor, true, 8, 3, 2, 1, flip: true, hiddenIn: new[] { "vacant", "closed", "occupied", "sleeping" }),
                Kind("nightstand", 0, InteriorMount.Floor, false, 9, 18, 3, 2, looks: new[] { "busy" }),
                Kind("tv-cabinet", 0, InteriorMount.Floor, false, 15, 17, 2, 1, looks: new[] { "busy" }),
                Kind("minibar", 0, InteriorMount.Floor, false, 9, 9, 2, 1),
                Kind("luggage-rack", 0, InteriorMount.Floor, false, 12, 8, 2, 1),
                Kind("dresser", 0, InteriorMount.Floor, true, 21, 15, 2, 1, flip: true),
                Kind("floor-lamp", 0, InteriorMount.Floor, true, 8, 20, 2, 1, looks: new[] { "busy" }),
                Kind("plant-small", 0, InteriorMount.Floor, true, 8, 9, 3, 1, flip: true),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("partition", 0, InteriorMount.Floor, false, 5, 39, 2, 1, zones: new[] { "wall" }),
                Kind("wall-lamp", 0, InteriorMount.Wall, false, 8, 8, 2, 2, looks: new[] { "busy" }),
                Kind("mirror", 0, InteriorMount.Wall, true, 9, 15, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("picture-small", 0, InteriorMount.Wall, true, 12, 9, 3, 2),
                Kind("picture-wide", 0, InteriorMount.Wall, true, 21, 12, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = new[] { new FixedProp("partition", 70) },
                    Rolls = new[]
                    {
                        Roll(1, 1, "bedroom", null, "bed-double"),
                        Roll(1, 2, "bedroom", null, "nightstand"),
                        Roll(1, 1, null, null, "suitcase"),
                        Roll(1, 1, null, null, "towels"),
                        Roll(2, 4, "living", null, "armchair", "coffee-table", "tv-cabinet", "writing-desk", "minibar"),
                        Roll(1, 3, null, null, "plant-small", "plant-medium", "floor-lamp", "dresser", "luggage-rack"),
                        Roll(1, 3, null, null, "wall-lamp", "mirror", "clock", "picture-small", "picture-wide"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old suite)",
                    Fixed = new[] { new FixedProp("armchair", 17), new FixedProp("coffee-table", 30), new FixedProp("tv-cabinet", 47), new FixedProp("plant-small", 62), new FixedProp("partition", 70), new FixedProp("bed-double", 77), new FixedProp("nightstand", 108), new FixedProp("suitcase", 75), new FixedProp("towels", 84) },
                    Rolls = Array.Empty<InteriorRoll>(),
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("vacant", "idle", null, 0, 0.55),
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
                State("sleeping", "sleep", "closed", 0.3, 0.6),
                State("dirty", "dirty", null, 0, 0.55, "hotel/overlay/suite-grime"),
                State("infested", "dirty", null, 0, 0.55, "hotel/overlay/suite-grime", "hotel/overlay/suite-roaches"),
            },
            FixedSeed = 3180792047u,
        };

        public static readonly InteriorSpec Housekeeping = new InteriorSpec
        {
            UnitType = "housekeeping",
            Group = "housekeeping",
            BaseSprite = "units/housekeeping/empty_day",
            Room = new InteriorRoom(180, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(74, 6, 18, 11), new InteriorRect(122, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 176) },
            Catalog = new[]
            {
                Kind("cart", 1, InteriorMount.Floor, false, 15, 12, 3, 2, flip: true),
                Kind("laundry-basket", 1, InteriorMount.Floor, true, 11, 9, 2, 2),
                Kind("ironing-board", 1, InteriorMount.Floor, false, 21, 15, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("folding-table", 1, InteriorMount.Floor, false, 24, 12, 2, 1),
                Kind("mop-bucket", 1, InteriorMount.Floor, true, 11, 14, 2, 1, flip: true),
                Kind("linen-shelf", 0, InteriorMount.Floor, false, 21, 27, 3, 3),
                Kind("washer", 0, InteriorMount.Floor, false, 15, 17, 3, 3, looks: new[] { "busy" }),
                Kind("dryer", 0, InteriorMount.Floor, false, 15, 17, 2, 2, looks: new[] { "busy" }),
                Kind("sink", 0, InteriorMount.Floor, false, 12, 18, 2, 1),
                Kind("supply-cabinet", 0, InteriorMount.Floor, false, 18, 30, 2, 1),
                Kind("time-clock", 0, InteriorMount.Wall, false, 8, 8, 1, 1),
                Kind("detergent-shelf", 0, InteriorMount.Wall, false, 17, 8, 2, 2, flip: true),
                Kind("corkboard", 0, InteriorMount.Wall, false, 18, 12, 2, 1),
                Kind("calendar", 0, InteriorMount.Wall, true, 8, 11, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 4, null, null, "washer", "dryer"),
                        Roll(2, 4, null, null, "linen-shelf", "sink", "supply-cabinet"),
                        Roll(1, 2, null, null, "cart"),
                        Roll(1, 3, null, null, "laundry-basket", "ironing-board", "folding-table", "mop-bucket"),
                        Roll(1, 1, null, null, "time-clock"),
                        Roll(0, 3, null, null, "detergent-shelf", "corkboard", "calendar", "clock"),
                    },
                },
                new InteriorTemplate
                {
                    Id = "classic",
                    Name = "Fixed (the old housekeeping)",
                    Fixed = new[] { new FixedProp("time-clock", 18), new FixedProp("linen-shelf", 29), new FixedProp("linen-shelf", 53), new FixedProp("washer", 96), new FixedProp("washer", 113), new FixedProp("sink", 140), new FixedProp("cart", 78), new FixedProp("cart", 162) },
                    Rolls = Array.Empty<InteriorRoll>(),
                },
            },
            States = new[]
            {
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec CleaningRoom = new InteriorSpec
        {
            UnitType = "cleaning-room",
            Group = "cleaning",
            BaseSprite = "units/housekeeping/empty_day",
            Room = new InteriorRoom(180, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(74, 6, 18, 11), new InteriorRect(122, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 176) },
            Catalog = new[]
            {
                Kind("janitor-cart", 1, InteriorMount.Floor, false, 21, 17, 3, 2, flip: true),
                Kind("mop-bucket", 1, InteriorMount.Floor, false, 11, 14, 2, 2, flip: true),
                Kind("wet-floor-sign", 1, InteriorMount.Floor, true, 8, 12, 2, 2),
                Kind("floor-scrubber", 1, InteriorMount.Floor, false, 18, 15, 2, 1, flip: true),
                Kind("tool-rack", 0, InteriorMount.Floor, false, 21, 30, 3, 2, looks: new[] { "busy" }),
                Kind("chemical-shelf", 0, InteriorMount.Floor, false, 21, 27, 3, 2),
                Kind("supply-cabinet", 0, InteriorMount.Floor, false, 18, 30, 2, 1),
                Kind("drum", 0, InteriorMount.Floor, false, 11, 15, 2, 2),
                Kind("paper-stock", 0, InteriorMount.Floor, false, 15, 14, 2, 2),
                Kind("vacuum", 0, InteriorMount.Floor, false, 8, 20, 2, 1, flip: true),
                Kind("sink", 0, InteriorMount.Floor, false, 12, 18, 2, 1),
                Kind("time-clock", 0, InteriorMount.Wall, false, 8, 8, 1, 1),
                Kind("detergent-shelf", 0, InteriorMount.Wall, false, 17, 8, 3, 2, flip: true),
                Kind("corkboard", 0, InteriorMount.Wall, false, 18, 12, 2, 1),
                Kind("calendar", 0, InteriorMount.Wall, true, 8, 11, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "tool-rack"),
                        Roll(2, 4, null, null, "chemical-shelf", "supply-cabinet", "drum", "paper-stock"),
                        Roll(0, 2, null, null, "vacuum", "sink"),
                        Roll(1, 2, null, null, "janitor-cart"),
                        Roll(1, 3, null, null, "mop-bucket", "wet-floor-sign", "floor-scrubber"),
                        Roll(1, 1, null, null, "time-clock"),
                        Roll(1, 3, null, null, "detergent-shelf", "corkboard", "calendar", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec FastFood = new InteriorSpec
        {
            UnitType = "fast-food",
            Group = "fast-food",
            BaseSprite = "units/fast-food/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("kitchen", 3, 76), new InteriorZone("dining", 80, 188) },
            Catalog = new[]
            {
                Kind("counter", 1, InteriorMount.Floor, false, 39, 15, 2, 1, looks: new[] { "busy" }, flip: true, zones: new[] { "kitchen" }),
                Kind("booth", 1, InteriorMount.Floor, false, 27, 15, 3, 2, looks: new[] { "busy" }, zones: new[] { "dining" }),
                Kind("table-chairs", 1, InteriorMount.Floor, false, 24, 14, 3, 2, looks: new[] { "busy" }, zones: new[] { "dining" }),
                Kind("stool-table", 1, InteriorMount.Floor, false, 17, 15, 2, 2, zones: new[] { "dining" }),
                Kind("fryer", 0, InteriorMount.Floor, false, 14, 15, 3, 2, looks: new[] { "busy" }, zones: new[] { "kitchen" }),
                Kind("grill", 0, InteriorMount.Floor, false, 15, 15, 3, 1, looks: new[] { "busy" }, zones: new[] { "kitchen" }),
                Kind("soda-fountain", 0, InteriorMount.Floor, false, 12, 18, 2, 1, looks: new[] { "busy" }, zones: new[] { "kitchen" }),
                Kind("shake-machine", 0, InteriorMount.Floor, false, 9, 17, 2, 1, zones: new[] { "kitchen" }),
                Kind("warmer", 0, InteriorMount.Floor, false, 15, 18, 2, 1, looks: new[] { "busy" }, zones: new[] { "kitchen" }),
                Kind("drinks-fridge", 0, InteriorMount.Floor, false, 12, 21, 2, 1),
                Kind("trash-bin", 0, InteriorMount.Floor, false, 9, 14, 2, 2, zones: new[] { "dining" }),
                Kind("condiment-stand", 0, InteriorMount.Floor, false, 11, 15, 2, 1, zones: new[] { "dining" }),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 2, flip: true, zones: new[] { "dining" }),
                Kind("menu-board", 0, InteriorMount.Wall, false, 27, 12, 3, 2, zones: new[] { "kitchen" }),
                Kind("menu-board-small", 0, InteriorMount.Wall, false, 15, 12, 2, 2),
                Kind("promo-poster", 0, InteriorMount.Wall, true, 11, 14, 3, 3),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, "kitchen", null, "counter"),
                        Roll(2, 3, "kitchen", null, "fryer", "grill", "soda-fountain", "shake-machine", "warmer"),
                        Roll(1, 2, "kitchen", null, "menu-board", "menu-board-small"),
                        Roll(2, 4, "dining", null, "booth", "table-chairs", "stool-table"),
                        Roll(1, 3, "dining", null, "drinks-fridge", "trash-bin", "condiment-stand", "plant-medium"),
                        Roll(1, 3, "dining", null, "promo-poster", "clock", "menu-board-small"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", null, 0, 0.55, "fast-food/overlay/closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        public static readonly InteriorSpec Restaurant = new InteriorSpec
        {
            UnitType = "restaurant",
            Group = "restaurant",
            BaseSprite = "units/restaurant/empty_day",
            Room = new InteriorRoom(288, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 284) },
            Catalog = new[]
            {
                Kind("table-two", 1, InteriorMount.Floor, false, 30, 14, 4, 5, looks: new[] { "busy" }),
                Kind("table-four", 1, InteriorMount.Floor, false, 26, 14, 3, 4, looks: new[] { "busy" }),
                Kind("bar", 1, InteriorMount.Floor, false, 36, 17, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("host-stand", 1, InteriorMount.Floor, false, 9, 15, 2, 1, looks: new[] { "busy" }),
                Kind("piano", 1, InteriorMount.Floor, true, 27, 18, 2, 1, flip: true),
                Kind("wine-rack", 0, InteriorMount.Floor, false, 21, 21, 2, 2),
                Kind("sideboard", 0, InteriorMount.Floor, false, 21, 12, 2, 1),
                Kind("coat-stand", 0, InteriorMount.Floor, true, 8, 21, 2, 1, flip: true),
                Kind("aquarium", 0, InteriorMount.Floor, true, 24, 18, 2, 1),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 2, flip: true),
                Kind("painting", 0, InteriorMount.Wall, true, 12, 8, 3, 3),
                Kind("painting-large", 0, InteriorMount.Wall, true, 21, 14, 2, 2),
                Kind("specials-board", 0, InteriorMount.Wall, false, 15, 12, 2, 1),
                Kind("sconce", 0, InteriorMount.Wall, true, 5, 8, 3, 4, looks: new[] { "busy" }),
                Kind("mirror", 0, InteriorMount.Wall, true, 9, 15, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "bar", "host-stand", "piano"),
                        Roll(4, 7, null, null, "table-two", "table-four"),
                        Roll(2, 4, null, null, "wine-rack", "sideboard", "coat-stand", "aquarium", "plant-medium"),
                        Roll(3, 6, null, null, "painting", "painting-large", "specials-board", "sconce", "mirror", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", null, 0, 0.55, "restaurant/overlay/closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        public static readonly InteriorSpec Security = new InteriorSpec
        {
            UnitType = "security",
            Group = "security",
            BaseSprite = "units/security/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(9, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 188) },
            Catalog = new[]
            {
                Kind("control-desk", 1, InteriorMount.Floor, false, 42, 17, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("desk", 1, InteriorMount.Floor, false, 27, 17, 2, 2, looks: new[] { "busy" }, flip: true),
                Kind("bench", 1, InteriorMount.Floor, true, 21, 9, 2, 1),
                Kind("lockers", 0, InteriorMount.Floor, false, 23, 30, 3, 2),
                Kind("filing-cabinet", 0, InteriorMount.Floor, false, 12, 21, 2, 2),
                Kind("water-cooler", 0, InteriorMount.Floor, true, 8, 21, 2, 1),
                Kind("recorder-rack", 0, InteriorMount.Floor, false, 14, 27, 2, 1, looks: new[] { "busy" }),
                Kind("coat-rack", 0, InteriorMount.Floor, true, 8, 24, 2, 1, flip: true),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("monitor-wall", 0, InteriorMount.Wall, false, 48, 18, 3, 1, looks: new[] { "busy" }),
                Kind("monitor-pair", 0, InteriorMount.Wall, false, 27, 14, 2, 1, looks: new[] { "busy" }),
                Kind("shield", 0, InteriorMount.Wall, true, 14, 14, 2, 1),
                Kind("floor-plan", 0, InteriorMount.Wall, false, 21, 14, 2, 1),
                Kind("key-cabinet", 0, InteriorMount.Wall, false, 12, 11, 2, 1),
                Kind("radio-charger", 0, InteriorMount.Wall, false, 15, 6, 2, 1, looks: new[] { "busy" }),
                Kind("corkboard", 0, InteriorMount.Wall, false, 18, 12, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "monitor-wall", "monitor-pair"),
                        Roll(1, 1, null, null, "control-desk"),
                        Roll(1, 2, null, null, "lockers"),
                        Roll(1, 3, null, null, "recorder-rack", "filing-cabinet", "water-cooler", "coat-rack", "plant-medium"),
                        Roll(0, 2, null, null, "desk", "bench"),
                        Roll(1, 3, null, null, "shield", "floor-plan", "key-cabinet", "radio-charger", "corkboard", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec MedicalCenter = new InteriorSpec
        {
            UnitType = "medical-center",
            Group = "medical",
            BaseSprite = "units/medical-center/empty_day",
            Room = new InteriorRoom(312, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(15, 6, 21, 12), new InteriorRect(84, 6, 21, 12), new InteriorRect(225, 6, 21, 12) },
            Zones = new[] { new InteriorZone("ward", 3, 203), new InteriorZone("reception", 207, 308) },
            Catalog = new[]
            {
                Kind("hospital-bed", 1, InteriorMount.Floor, false, 45, 21, 3, 3, looks: new[] { "busy" }, flip: true, zones: new[] { "ward" }),
                Kind("exam-table", 1, InteriorMount.Floor, false, 30, 14, 2, 1, flip: true),
                Kind("gurney", 1, InteriorMount.Floor, false, 36, 14, 2, 1, flip: true),
                Kind("wheelchair", 1, InteriorMount.Floor, false, 14, 15, 2, 2, flip: true),
                Kind("iv-stand", 1, InteriorMount.Floor, false, 8, 24, 2, 2, zones: new[] { "ward" }),
                Kind("privacy-screen", 1, InteriorMount.Floor, true, 20, 23, 2, 1, zones: new[] { "ward" }),
                Kind("reception-desk", 1, InteriorMount.Floor, false, 30, 15, 2, 1, flip: true, zones: new[] { "reception" }),
                Kind("waiting-chairs", 1, InteriorMount.Floor, false, 30, 12, 2, 2, zones: new[] { "reception" }),
                Kind("medicine-cabinet", 0, InteriorMount.Floor, false, 27, 21, 3, 1),
                Kind("vitals-monitor", 0, InteriorMount.Floor, false, 12, 21, 3, 3, looks: new[] { "busy" }, zones: new[] { "ward" }),
                Kind("sink", 0, InteriorMount.Floor, false, 12, 18, 2, 1),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 2, flip: true),
                Kind("red-cross", 0, InteriorMount.Wall, true, 18, 15, 3, 1),
                Kind("light-box", 0, InteriorMount.Wall, false, 21, 14, 2, 1, looks: new[] { "busy" }),
                Kind("eye-chart", 0, InteriorMount.Wall, false, 11, 15, 2, 1),
                Kind("first-aid", 0, InteriorMount.Wall, false, 12, 9, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 3, "ward", null, "hospital-bed"),
                        Roll(1, 3, "ward", null, "vitals-monitor"),
                        Roll(1, 2, "ward", null, "iv-stand", "privacy-screen", "wheelchair"),
                        Roll(1, 1, "reception", null, "reception-desk"),
                        Roll(1, 2, "reception", null, "waiting-chairs"),
                        Roll(0, 1, null, null, "exam-table", "gurney", "wheelchair"),
                        Roll(1, 3, null, null, "medicine-cabinet", "sink", "plant-medium"),
                        Roll(2, 4, null, null, "red-cross", "light-box", "eye-chart", "first-aid", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec ParkingSpace = new InteriorSpec
        {
            UnitType = "parking-space",
            Group = "parking",
            BaseSprite = "units/parking-space/empty_day",
            Room = new InteriorRoom(48, 48, 39, 42, 14, 5),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("bay", 5, 37) },
            Catalog = new[]
            {
                Kind("car-00", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-01", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-02", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-03", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-04", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-05", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-06", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-07", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-08", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-09", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-10", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-11", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-12", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-13", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-14", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-15", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-16", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-17", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-18", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-19", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-20", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-21", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-22", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-23", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-24", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-25", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-26", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-27", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-28", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-29", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-30", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-31", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-32", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-33", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-34", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-35", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-36", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-37", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-38", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-39", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-40", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-41", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-42", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-43", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-44", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-45", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-46", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-47", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-48", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-49", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-50", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-51", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-52", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-53", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-54", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-55", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-56", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-57", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-58", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-59", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-60", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-61", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-62", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-63", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-64", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-65", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-66", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-67", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-68", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-69", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-70", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-71", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-72", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-73", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-74", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-75", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-76", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-77", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-78", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-79", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-80", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-81", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-82", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-83", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-84", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-85", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-86", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-87", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-88", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-89", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-90", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-91", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-92", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-93", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-94", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-95", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-96", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-97", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-98", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
                Kind("car-99", 1, InteriorMount.Floor, false, 33, 24, 1, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "car-00", "car-01", "car-02", "car-03", "car-04", "car-05", "car-06", "car-07", "car-08", "car-09", "car-10", "car-11", "car-12", "car-13", "car-14", "car-15", "car-16", "car-17", "car-18", "car-19", "car-20", "car-21", "car-22", "car-23", "car-24", "car-25", "car-26", "car-27", "car-28", "car-29", "car-30", "car-31", "car-32", "car-33", "car-34", "car-35", "car-36", "car-37", "car-38", "car-39", "car-40", "car-41", "car-42", "car-43", "car-44", "car-45", "car-46", "car-47", "car-48", "car-49", "car-50", "car-51", "car-52", "car-53", "car-54", "car-55", "car-56", "car-57", "car-58", "car-59", "car-60", "car-61", "car-62", "car-63", "car-64", "car-65", "car-66", "car-67", "car-68", "car-69", "car-70", "car-71", "car-72", "car-73", "car-74", "car-75", "car-76", "car-77", "car-78", "car-79", "car-80", "car-81", "car-82", "car-83", "car-84", "car-85", "car-86", "car-87", "car-88", "car-89", "car-90", "car-91", "car-92", "car-93", "car-94", "car-95", "car-96", "car-97", "car-98", "car-99"),
                    },
                },
            },
            States = new[]
            {
                State("closed", null, null, 0, 0),
                State("occupied", "idle", null, 0, 0),
                State("disconnected", null, null, 0, 0, "parking/overlay/disconnected"),
            },
        };

        public static readonly InteriorSpec Obrador = new InteriorSpec
        {
            UnitType = "obrador",
            Group = "obrador",
            BaseSprite = "units/housekeeping/empty_day",
            Room = new InteriorRoom(180, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(74, 6, 18, 11), new InteriorRect(122, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 176) },
            Catalog = new[]
            {
                Kind("workbench", 1, InteriorMount.Floor, false, 30, 15, 3, 1, flip: true),
                Kind("wheelbarrow", 1, InteriorMount.Floor, false, 21, 11, 2, 1, flip: true),
                Kind("lumber-pile", 1, InteriorMount.Floor, false, 27, 9, 2, 1),
                Kind("sawhorse", 1, InteriorMount.Floor, false, 18, 11, 2, 2),
                Kind("cones", 1, InteriorMount.Floor, true, 6, 9, 2, 3),
                Kind("uniform-rack", 0, InteriorMount.Floor, false, 24, 27, 3, 2, looks: new[] { "busy" }),
                Kind("lockers", 0, InteriorMount.Floor, false, 23, 30, 2, 2),
                Kind("tool-chest", 0, InteriorMount.Floor, false, 18, 18, 3, 1),
                Kind("ladder", 0, InteriorMount.Floor, false, 11, 30, 2, 1),
                Kind("cement-bags", 0, InteriorMount.Floor, false, 18, 11, 2, 2),
                Kind("paint-cans", 0, InteriorMount.Floor, true, 12, 8, 2, 1),
                Kind("drill", 0, InteriorMount.Floor, true, 11, 9, 2, 1),
                Kind("pegboard", 0, InteriorMount.Wall, false, 27, 15, 3, 2, looks: new[] { "busy" }),
                Kind("hard-hat-shelf", 0, InteriorMount.Wall, false, 18, 6, 2, 2, looks: new[] { "busy" }),
                Kind("blueprint", 0, InteriorMount.Wall, false, 21, 12, 2, 1),
                Kind("safety-poster", 0, InteriorMount.Wall, true, 12, 14, 2, 1),
                Kind("time-clock", 0, InteriorMount.Wall, false, 8, 8, 1, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 3, null, null, "uniform-rack", "lockers"),
                        Roll(1, 3, null, null, "pegboard", "hard-hat-shelf"),
                        Roll(2, 4, null, null, "tool-chest", "ladder", "cement-bags", "paint-cans", "drill"),
                        Roll(1, 1, null, null, "workbench"),
                        Roll(1, 3, null, null, "wheelbarrow", "lumber-pile", "sawhorse", "cones"),
                        Roll(1, 1, null, null, "time-clock"),
                        Roll(0, 2, null, null, "blueprint", "safety-poster", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("closed", "idle", "closed", 0.3, 0.6),
                State("occupied", "busy", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Library = new InteriorSpec
        {
            UnitType = "library",
            Group = "library",
            BaseSprite = "units/library/empty_day",
            Room = new InteriorRoom(180, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(51, 6, 18, 11), new InteriorRect(111, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 176) },
            Catalog = new[]
            {
                Kind("reading-table", 1, InteriorMount.Floor, false, 33, 17, 3, 2, flip: true),
                Kind("armchair", 1, InteriorMount.Floor, false, 17, 15, 2, 2, flip: true),
                Kind("carrel", 1, InteriorMount.Floor, false, 18, 17, 2, 2, flip: true),
                Kind("circulation-desk", 1, InteriorMount.Floor, false, 36, 17, 2, 1, flip: true),
                Kind("book-cart", 1, InteriorMount.Floor, false, 21, 15, 2, 1, flip: true),
                Kind("bench", 1, InteriorMount.Floor, true, 24, 11, 2, 1),
                Kind("bookshelf-a", 0, InteriorMount.Floor, false, 21, 30, 3, 2),
                Kind("bookshelf-b", 0, InteriorMount.Floor, false, 24, 30, 3, 2),
                Kind("bookshelf-c", 0, InteriorMount.Floor, false, 21, 30, 3, 2),
                Kind("low-shelf", 0, InteriorMount.Floor, false, 24, 15, 2, 1),
                Kind("library-ladder", 0, InteriorMount.Floor, false, 12, 30, 2, 1),
                Kind("card-catalog", 0, InteriorMount.Floor, false, 21, 18, 2, 1),
                Kind("globe", 0, InteriorMount.Floor, true, 12, 18, 2, 1),
                Kind("floor-lamp", 0, InteriorMount.Floor, true, 8, 30, 2, 1),
                Kind("plant", 0, InteriorMount.Floor, true, 12, 18, 2, 2),
                Kind("magazine-rack", 0, InteriorMount.Floor, false, 12, 15, 2, 1),
                Kind("painting", 0, InteriorMount.Wall, true, 15, 12, 2, 2),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("quiet-sign", 0, InteriorMount.Wall, true, 14, 8, 2, 1),
                Kind("map", 0, InteriorMount.Wall, true, 18, 12, 2, 1),
                Kind("wall-shelf", 0, InteriorMount.Wall, false, 18, 8, 2, 2),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 4, null, null, "bookshelf-a", "bookshelf-b", "bookshelf-c"),
                        Roll(2, 4, null, null, "low-shelf", "card-catalog", "magazine-rack", "library-ladder", "globe", "floor-lamp", "plant"),
                        Roll(1, 1, null, null, "reading-table"),
                        Roll(1, 3, null, null, "armchair", "carrel", "circulation-desk", "book-cart", "bench"),
                        Roll(1, 3, null, null, "painting", "map", "quiet-sign", "wall-shelf", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Lounge = new InteriorSpec
        {
            UnitType = "lounge",
            Group = "lounge",
            BaseSprite = "units/lounge/empty_day",
            Room = new InteriorRoom(120, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(21, 6, 18, 11), new InteriorRect(81, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 116) },
            Catalog = new[]
            {
                Kind("sofa-red", 1, InteriorMount.Floor, false, 30, 15, 2, 1, flip: true),
                Kind("sofa-blue", 1, InteriorMount.Floor, false, 30, 15, 2, 1, flip: true),
                Kind("sofa-green", 1, InteriorMount.Floor, false, 30, 15, 2, 1, flip: true),
                Kind("armchair", 1, InteriorMount.Floor, false, 17, 15, 2, 2, flip: true),
                Kind("coffee-table", 1, InteriorMount.Floor, true, 21, 11, 2, 1, flip: true),
                Kind("ottoman", 1, InteriorMount.Floor, false, 14, 8, 2, 2),
                Kind("side-table", 1, InteriorMount.Floor, true, 11, 17, 2, 2),
                Kind("pool-table", 1, InteriorMount.Floor, false, 33, 15, 2, 1, flip: true),
                Kind("game-table", 1, InteriorMount.Floor, false, 18, 14, 2, 1, flip: true),
                Kind("bookcase", 0, InteriorMount.Floor, false, 18, 30, 3, 2),
                Kind("fireplace", 0, InteriorMount.Floor, true, 24, 27, 2, 1, flip: true),
                Kind("floor-lamp", 0, InteriorMount.Floor, true, 8, 30, 2, 2),
                Kind("plant", 0, InteriorMount.Floor, true, 14, 24, 2, 2),
                Kind("piano", 0, InteriorMount.Floor, false, 27, 26, 2, 1, flip: true),
                Kind("tv-cabinet", 0, InteriorMount.Floor, false, 24, 24, 2, 1),
                Kind("record-cabinet", 0, InteriorMount.Floor, false, 18, 18, 2, 1, flip: true),
                Kind("bar-cart", 0, InteriorMount.Floor, false, 18, 20, 2, 1, flip: true),
                Kind("painting", 0, InteriorMount.Wall, true, 18, 14, 2, 2),
                Kind("mirror", 0, InteriorMount.Wall, true, 12, 18, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("sconce", 0, InteriorMount.Wall, true, 8, 9, 2, 2),
                Kind("shelf", 0, InteriorMount.Wall, true, 18, 12, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "bookcase", "fireplace", "piano", "tv-cabinet"),
                        Roll(1, 3, null, null, "floor-lamp", "plant", "record-cabinet", "bar-cart"),
                        Roll(1, 2, null, null, "sofa-red", "sofa-blue", "sofa-green", "armchair"),
                        Roll(1, 2, null, null, "coffee-table", "ottoman", "side-table", "pool-table", "game-table"),
                        Roll(1, 3, null, null, "painting", "mirror", "clock", "sconce", "shelf"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Coworking = new InteriorSpec
        {
            UnitType = "coworking",
            Group = "coworking",
            BaseSprite = "units/coworking/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(21, 6, 24, 12), new InteriorRect(99, 6, 24, 12) },
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("shared-desk", 1, InteriorMount.Floor, false, 42, 17, 3, 1, flip: true),
                Kind("hot-desk", 1, InteriorMount.Floor, false, 21, 17, 2, 2, flip: true),
                Kind("standing-desk", 1, InteriorMount.Floor, false, 18, 18, 2, 1, flip: true),
                Kind("beanbag-a", 1, InteriorMount.Floor, true, 15, 11, 2, 1),
                Kind("beanbag-b", 1, InteriorMount.Floor, true, 15, 11, 2, 1),
                Kind("meeting-table", 1, InteriorMount.Floor, false, 27, 17, 2, 1),
                Kind("sofa", 1, InteriorMount.Floor, true, 30, 15, 2, 1, flip: true),
                Kind("coffee-table", 1, InteriorMount.Floor, true, 18, 9, 2, 1),
                Kind("phone-booth", 0, InteriorMount.Floor, false, 18, 33, 2, 1),
                Kind("coffee-bar", 0, InteriorMount.Floor, false, 30, 21, 3, 1),
                Kind("printer-station", 0, InteriorMount.Floor, false, 18, 18, 2, 1),
                Kind("lockers", 0, InteriorMount.Floor, false, 21, 30, 2, 1),
                Kind("tall-plant", 0, InteriorMount.Floor, true, 12, 30, 2, 2),
                Kind("bookshelf", 0, InteriorMount.Floor, false, 21, 30, 2, 1),
                Kind("bike-rack", 0, InteriorMount.Floor, true, 24, 18, 2, 1),
                Kind("fridge", 0, InteriorMount.Floor, false, 12, 27, 2, 1),
                Kind("whiteboard", 0, InteriorMount.Wall, false, 24, 15, 2, 1),
                Kind("neon-sign", 0, InteriorMount.Wall, true, 18, 9, 2, 1),
                Kind("screen", 0, InteriorMount.Wall, false, 21, 12, 2, 1),
                Kind("wall-shelf", 0, InteriorMount.Wall, true, 18, 9, 2, 2),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "shared-desk", "meeting-table", "sofa"),
                        Roll(1, 3, null, null, "hot-desk", "standing-desk", "beanbag-a", "beanbag-b", "coffee-table"),
                        Roll(2, 4, null, null, "phone-booth", "coffee-bar", "printer-station", "lockers", "tall-plant", "bookshelf", "bike-rack", "fridge"),
                        Roll(2, 3, null, null, "whiteboard", "neon-sign", "screen", "wall-shelf", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Gym = new InteriorSpec
        {
            UnitType = "gym",
            Group = "gym",
            BaseSprite = "units/gym/empty_day",
            Room = new InteriorRoom(180, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(27, 6, 36, 12), new InteriorRect(117, 6, 36, 12) },
            Zones = new[] { new InteriorZone("room", 3, 176) },
            Catalog = new[]
            {
                Kind("treadmill", 1, InteriorMount.Floor, false, 30, 20, 3, 2, flip: true),
                Kind("exercise-bike", 1, InteriorMount.Floor, false, 18, 18, 3, 2, flip: true),
                Kind("weight-bench", 1, InteriorMount.Floor, false, 27, 15, 2, 1, flip: true),
                Kind("rowing-machine", 1, InteriorMount.Floor, false, 33, 9, 2, 1, flip: true),
                Kind("elliptical", 1, InteriorMount.Floor, false, 24, 21, 2, 2, flip: true),
                Kind("yoga-mat", 1, InteriorMount.Floor, true, 24, 5, 2, 2),
                Kind("kettlebells", 1, InteriorMount.Floor, true, 15, 8, 2, 2),
                Kind("plyo-box", 1, InteriorMount.Floor, true, 12, 9, 2, 2),
                Kind("squat-rack", 0, InteriorMount.Floor, false, 21, 33, 2, 1),
                Kind("cable-machine", 0, InteriorMount.Floor, false, 18, 30, 2, 1),
                Kind("wall-bars", 0, InteriorMount.Floor, true, 15, 30, 2, 1),
                Kind("lockers", 0, InteriorMount.Floor, false, 23, 30, 2, 1),
                Kind("dumbbell-rack", 0, InteriorMount.Floor, false, 27, 15, 3, 2),
                Kind("water-cooler", 0, InteriorMount.Floor, false, 8, 18, 2, 1),
                Kind("plate-tree", 0, InteriorMount.Floor, true, 12, 17, 2, 1),
                Kind("ball-rack", 0, InteriorMount.Floor, true, 18, 12, 2, 1),
                Kind("mirror", 0, InteriorMount.Wall, true, 30, 15, 3, 2),
                Kind("tv", 0, InteriorMount.Wall, true, 18, 11, 2, 1),
                Kind("poster", 0, InteriorMount.Wall, true, 12, 15, 2, 2),
                Kind("workout-board", 0, InteriorMount.Wall, false, 21, 14, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 3, null, null, "squat-rack", "cable-machine", "wall-bars", "lockers"),
                        Roll(1, 3, null, null, "dumbbell-rack", "water-cooler", "plate-tree", "ball-rack"),
                        Roll(2, 4, null, null, "treadmill", "exercise-bike", "elliptical", "rowing-machine"),
                        Roll(1, 3, null, null, "weight-bench", "yoga-mat", "kettlebells", "plyo-box"),
                        Roll(2, 3, null, null, "mirror", "tv", "poster", "workout-board", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Spa = new InteriorSpec
        {
            UnitType = "spa",
            Group = "spa",
            BaseSprite = "units/spa/empty_day",
            Room = new InteriorRoom(120, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(51, 6, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 116) },
            Catalog = new[]
            {
                Kind("massage-table", 1, InteriorMount.Floor, false, 33, 14, 3, 1, flip: true),
                Kind("hot-tub", 1, InteriorMount.Floor, false, 30, 14, 2, 1),
                Kind("lounge-chair", 1, InteriorMount.Floor, false, 24, 12, 3, 1, flip: true),
                Kind("pedicure-chair", 1, InteriorMount.Floor, false, 18, 17, 2, 1, flip: true),
                Kind("foot-bath", 1, InteriorMount.Floor, true, 15, 9, 2, 2),
                Kind("towel-shelf", 0, InteriorMount.Floor, false, 18, 24, 3, 2),
                Kind("bamboo", 0, InteriorMount.Floor, true, 12, 24, 2, 2),
                Kind("candle-stand", 0, InteriorMount.Floor, true, 8, 18, 2, 2),
                Kind("oil-cabinet", 0, InteriorMount.Floor, false, 15, 21, 2, 1),
                Kind("sauna-door", 0, InteriorMount.Floor, false, 18, 30, 1, 1),
                Kind("fountain", 0, InteriorMount.Floor, true, 15, 18, 2, 1),
                Kind("robe-rack", 0, InteriorMount.Floor, false, 12, 27, 2, 1),
                Kind("lantern", 0, InteriorMount.Wall, true, 8, 14, 2, 2),
                Kind("zen-art", 0, InteriorMount.Wall, true, 12, 15, 2, 1),
                Kind("candle-shelf", 0, InteriorMount.Wall, true, 18, 8, 2, 2),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 1, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 2, null, null, "massage-table", "hot-tub", "lounge-chair", "pedicure-chair"),
                        Roll(0, 1, null, null, "foot-bath"),
                        Roll(1, 2, null, null, "towel-shelf", "oil-cabinet", "robe-rack", "sauna-door"),
                        Roll(1, 3, null, null, "bamboo", "candle-stand", "fountain"),
                        Roll(1, 3, null, null, "lantern", "zen-art", "candle-shelf", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Daycare = new InteriorSpec
        {
            UnitType = "daycare",
            Group = "daycare",
            BaseSprite = "units/daycare/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 14, 5),
            Windows = new[] { new InteriorRect(39, 8, 18, 11), new InteriorRect(135, 8, 18, 11) },
            Zones = new[] { new InteriorZone("room", 3, 188) },
            Catalog = new[]
            {
                Kind("kids-table", 1, InteriorMount.Floor, false, 27, 14, 3, 1),
                Kind("play-mat", 1, InteriorMount.Floor, false, 30, 6, 2, 1),
                Kind("rocking-horse", 1, InteriorMount.Floor, false, 18, 15, 2, 1, flip: true),
                Kind("slide", 1, InteriorMount.Floor, false, 27, 18, 2, 1, flip: true),
                Kind("cot", 1, InteriorMount.Floor, false, 24, 9, 2, 2),
                Kind("toy-box", 1, InteriorMount.Floor, true, 15, 11, 2, 2),
                Kind("block-stack", 1, InteriorMount.Floor, true, 9, 9, 2, 2),
                Kind("teddy", 1, InteriorMount.Floor, true, 9, 11, 2, 2),
                Kind("cubby-shelf", 0, InteriorMount.Floor, false, 24, 24, 3, 2),
                Kind("picture-books", 0, InteriorMount.Floor, false, 18, 24, 2, 2),
                Kind("toy-kitchen", 0, InteriorMount.Floor, false, 21, 21, 2, 1),
                Kind("easel", 0, InteriorMount.Floor, false, 15, 23, 2, 1),
                Kind("coat-bench", 0, InteriorMount.Floor, false, 24, 24, 2, 1),
                Kind("kids-drawings", 0, InteriorMount.Wall, true, 21, 12, 3, 2),
                Kind("alphabet-banner", 0, InteriorMount.Wall, true, 29, 8, 2, 1),
                Kind("bunting", 0, InteriorMount.Wall, true, 26, 6, 2, 1),
                Kind("rainbow", 0, InteriorMount.Wall, true, 21, 11, 2, 1),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 4, null, null, "cubby-shelf", "picture-books", "toy-kitchen", "easel", "coat-bench"),
                        Roll(2, 4, null, null, "kids-table", "play-mat", "cot", "slide", "rocking-horse"),
                        Roll(1, 3, null, null, "toy-box", "block-stack", "teddy"),
                        Roll(2, 4, null, null, "kids-drawings", "alphabet-banner", "bunting", "rainbow", "clock"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", "open", 0, 0),
            },
        };

        public static readonly InteriorSpec Viewpoint = new InteriorSpec
        {
            UnitType = "viewpoint",
            Group = "viewpoint",
            BaseSprite = "units/viewpoint/empty_day",
            Room = new InteriorRoom(120, 48, 39, 42, 14, 5),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 116) },
            Catalog = new[]
            {
                Kind("bench", 1, InteriorMount.Floor, false, 27, 14, 3, 2, flip: true),
                Kind("deck-chair", 1, InteriorMount.Floor, false, 18, 14, 2, 2, flip: true),
                Kind("parasol-table", 1, InteriorMount.Floor, false, 24, 21, 2, 1),
                Kind("binoculars", 1, InteriorMount.Floor, false, 14, 21, 3, 1, flip: true),
                Kind("planter", 1, InteriorMount.Floor, true, 24, 12, 2, 2),
                Kind("flower-pots", 1, InteriorMount.Floor, true, 14, 9, 2, 2),
                Kind("bird-bath", 1, InteriorMount.Floor, true, 12, 15, 2, 1),
                Kind("trash-bin", 1, InteriorMount.Floor, false, 8, 12, 2, 1),
                Kind("telescope", 0, InteriorMount.Floor, false, 21, 30, 3, 1, flip: true),
                Kind("potted-palm", 0, InteriorMount.Floor, true, 21, 33, 3, 2),
                Kind("lamp-post", 0, InteriorMount.Floor, true, 8, 36, 2, 2),
                Kind("flag-pole", 0, InteriorMount.Floor, true, 15, 36, 2, 1, flip: true),
                Kind("string-light-post", 0, InteriorMount.Floor, true, 18, 30, 2, 2, flip: true),
                Kind("info-sign", 0, InteriorMount.Floor, false, 21, 24, 2, 1),
                Kind("kiosk", 0, InteriorMount.Floor, false, 27, 30, 2, 1, flip: true),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 3, null, null, "potted-palm", "lamp-post", "flag-pole", "string-light-post", "telescope"),
                        Roll(0, 1, null, null, "kiosk", "info-sign"),
                        Roll(1, 3, null, null, "bench", "deck-chair", "parasol-table"),
                        Roll(2, 3, null, null, "planter", "flower-pots", "bird-bath", "trash-bin", "binoculars"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", null, 0, 0),
            },
        };

        public static readonly InteriorSpec Terrace = new InteriorSpec
        {
            UnitType = "terrace",
            Group = "terrace",
            BaseSprite = "units/terrace/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 14, 5),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("bistro-set", 1, InteriorMount.Floor, false, 26, 11, 3, 2, flip: true),
                Kind("outdoor-sofa", 1, InteriorMount.Floor, false, 30, 14, 2, 1, flip: true),
                Kind("lounge-chair", 1, InteriorMount.Floor, false, 21, 12, 2, 2, flip: true),
                Kind("planter-box", 1, InteriorMount.Floor, true, 21, 11, 2, 2),
                Kind("ice-bucket", 1, InteriorMount.Floor, false, 11, 18, 2, 1),
                Kind("cushions", 1, InteriorMount.Floor, true, 15, 9, 2, 2),
                Kind("lantern", 1, InteriorMount.Floor, true, 8, 9, 2, 2),
                Kind("parasol-table", 0, InteriorMount.Floor, false, 27, 30, 3, 1),
                Kind("bar-counter", 0, InteriorMount.Floor, false, 39, 20, 2, 1, flip: true),
                Kind("string-light-post", 0, InteriorMount.Floor, true, 18, 30, 2, 2, flip: true),
                Kind("olive-tree", 0, InteriorMount.Floor, true, 21, 36, 3, 2),
                Kind("patio-heater", 0, InteriorMount.Floor, false, 12, 36, 2, 2),
                Kind("chalkboard", 0, InteriorMount.Floor, false, 15, 24, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(3, 4, null, null, "parasol-table", "bar-counter", "string-light-post", "olive-tree", "patio-heater", "chalkboard"),
                        Roll(2, 3, null, null, "bistro-set", "outdoor-sofa", "lounge-chair"),
                        Roll(2, 3, null, null, "planter-box", "ice-bucket", "cushions", "lantern"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", null, 0, 0),
            },
        };

        public static readonly InteriorSpec Helipad = new InteriorSpec
        {
            UnitType = "helipad",
            Group = "helipad",
            BaseSprite = "units/helipad/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 14, 5),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("left", 2, 11), new InteriorZone("pad", 12, 179), new InteriorZone("right", 180, 190) },
            Catalog = new[]
            {
                Kind("landing-light", 1, InteriorMount.Floor, false, 8, 5, 2, 3, zones: new[] { "pad" }),
                Kind("tie-down", 1, InteriorMount.Floor, false, 6, 5, 2, 3, zones: new[] { "pad" }),
                Kind("chock", 1, InteriorMount.Floor, false, 9, 6, 2, 3, flip: true, zones: new[] { "pad" }),
                Kind("cone", 1, InteriorMount.Floor, false, 6, 6, 2, 3, zones: new[] { "pad" }),
                Kind("marker-light", 1, InteriorMount.Floor, true, 5, 3, 2, 3, zones: new[] { "pad" }),
                Kind("drain", 1, InteriorMount.Floor, true, 9, 5, 2, 2, zones: new[] { "pad" }),
                Kind("windsock-pole", 0, InteriorMount.Floor, false, 11, 36, 2, 2, flip: true, zones: new[] { "left", "right" }),
                Kind("floodlight-mast", 0, InteriorMount.Floor, false, 11, 33, 2, 2, flip: true, zones: new[] { "left", "right" }),
                Kind("fire-extinguisher", 0, InteriorMount.Floor, false, 9, 15, 2, 2, zones: new[] { "left", "right" }),
                Kind("fuel-pump", 0, InteriorMount.Floor, false, 9, 18, 2, 2, zones: new[] { "left", "right" }),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, "left", null, "windsock-pole", "floodlight-mast", "fire-extinguisher", "fuel-pump"),
                        Roll(1, 1, "right", null, "windsock-pole", "floodlight-mast", "fire-extinguisher", "fuel-pump"),
                        Roll(2, 6, "pad", null, "landing-light", "tie-down", "chock", "cone", "marker-light", "drain"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", null, 0, 0),
            },
        };

        public static readonly InteriorSpec RooftopPool = new InteriorSpec
        {
            UnitType = "rooftop-pool",
            Group = "pool",
            BaseSprite = "units/rooftop-pool/empty_day",
            Room = new InteriorRoom(192, 48, 39, 42, 14, 5),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("deck-left", 3, 41), new InteriorZone("pool", 45, 146), new InteriorZone("deck-right", 150, 188) },
            Catalog = new[]
            {
                Kind("lounger", 1, InteriorMount.Floor, false, 24, 9, 4, 2, flip: true, zones: new[] { "deck-left", "deck-right" }),
                Kind("deck-chair", 1, InteriorMount.Floor, false, 14, 14, 3, 2, flip: true, zones: new[] { "deck-left", "deck-right" }),
                Kind("side-table", 1, InteriorMount.Floor, true, 8, 11, 3, 3, zones: new[] { "deck-left", "deck-right" }),
                Kind("cooler", 1, InteriorMount.Floor, true, 12, 9, 2, 1, flip: true, zones: new[] { "deck-left", "deck-right" }),
                Kind("bar-cart", 1, InteriorMount.Floor, false, 15, 14, 2, 1, zones: new[] { "deck-left", "deck-right" }),
                Kind("parasol", 0, InteriorMount.Floor, true, 21, 33, 3, 2, zones: new[] { "deck-left", "deck-right" }),
                Kind("lifeguard-chair", 0, InteriorMount.Floor, false, 18, 33, 1, 1, zones: new[] { "deck-left", "deck-right" }),
                Kind("potted-palm", 0, InteriorMount.Floor, true, 18, 27, 3, 2, zones: new[] { "deck-left", "deck-right" }),
                Kind("shower-post", 0, InteriorMount.Floor, false, 8, 24, 1, 1, zones: new[] { "deck-left", "deck-right" }),
                Kind("towel-stand", 0, InteriorMount.Floor, false, 11, 15, 2, 2, zones: new[] { "deck-left", "deck-right" }),
                Kind("planter", 0, InteriorMount.Floor, true, 15, 8, 2, 2, zones: new[] { "deck-left", "deck-right" }),
                Kind("pool-ring", 1, InteriorMount.Floor, true, 12, 6, 2, 2, zones: new[] { "pool" }),
                Kind("flamingo-float", 1, InteriorMount.Floor, true, 18, 9, 2, 1, flip: true, zones: new[] { "pool" }),
                Kind("duck-float", 1, InteriorMount.Floor, true, 12, 8, 2, 2, flip: true, zones: new[] { "pool" }),
                Kind("pool-ladder", 0, InteriorMount.Floor, false, 11, 9, 2, 2, zones: new[] { "pool" }),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(2, 4, null, null, "parasol", "lifeguard-chair", "potted-palm", "shower-post", "towel-stand", "planter"),
                        Roll(2, 3, null, null, "lounger", "deck-chair"),
                        Roll(1, 3, null, null, "side-table", "cooler", "bar-cart"),
                        Roll(1, 3, "pool", null, "pool-ring", "flamingo-float", "duck-float"),
                        Roll(0, 2, "pool", null, "pool-ladder"),
                    },
                },
            },
            States = new[]
            {
                State("empty", "idle", null, 0, 0),
            },
        };

        public static readonly InteriorSpec RetailShop = new InteriorSpec
        {
            UnitType = "retail-shop",
            Group = "retail",
            BaseSprite = "units/retail-shop/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("cash-counter", 1, InteriorMount.Floor, false, 27, 15, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("shop-poster", 0, InteriorMount.Wall, true, 12, 11, 2, 2),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("garment-rack", 1, InteriorMount.Floor, false, 18, 15, 3, 3, flip: true),
                Kind("dress-form", 1, InteriorMount.Floor, true, 5, 14, 3, 3),
                Kind("clothes-shelf", 0, InteriorMount.Floor, false, 18, 21, 3, 3),
                Kind("standing-mirror", 0, InteriorMount.Floor, false, 9, 21, 2, 1),
                Kind("display-table", 1, InteriorMount.Floor, false, 21, 11, 2, 2),
                Kind("shoe-rack", 0, InteriorMount.Floor, false, 15, 12, 2, 2),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "cash-counter"),
                        Roll(2, 4, null, null, "garment-rack", "dress-form", "display-table"),
                        Roll(2, 4, null, null, "clothes-shelf", "standing-mirror", "shoe-rack"),
                        Roll(0, 2, null, null, "shop-poster", "clock", "plant-medium"),
                    },
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", null, 0, 0.55, "retail/overlay/clothes-closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        public static readonly InteriorSpec RetailShopBooks = new InteriorSpec
        {
            UnitType = "retail-shop-books",
            Group = "retail",
            BaseSprite = "units/retail-shop-books/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("cash-counter", 1, InteriorMount.Floor, false, 27, 15, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("shop-poster", 0, InteriorMount.Wall, true, 12, 11, 2, 2),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("bookcase", 0, InteriorMount.Floor, false, 24, 21, 4, 4),
                Kind("book-table", 1, InteriorMount.Floor, false, 21, 12, 3, 2),
                Kind("reading-chair", 1, InteriorMount.Floor, true, 12, 12, 2, 2, flip: true),
                Kind("magazine-rack", 0, InteriorMount.Floor, false, 12, 15, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "cash-counter"),
                        Roll(3, 5, null, null, "bookcase", "magazine-rack"),
                        Roll(1, 3, null, null, "book-table", "reading-chair"),
                        Roll(0, 2, null, null, "shop-poster", "clock", "plant-medium"),
                    },
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", null, 0, 0.55, "retail/overlay/books-closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        public static readonly InteriorSpec RetailShopGrocery = new InteriorSpec
        {
            UnitType = "retail-shop-grocery",
            Group = "retail",
            BaseSprite = "units/retail-shop-grocery/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("cash-counter", 1, InteriorMount.Floor, false, 27, 15, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("shop-poster", 0, InteriorMount.Wall, true, 12, 11, 2, 2),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("grocer-shelf", 0, InteriorMount.Floor, false, 18, 21, 4, 3),
                Kind("produce-stand", 1, InteriorMount.Floor, false, 17, 12, 3, 2),
                Kind("grocer-fridge", 0, InteriorMount.Floor, false, 15, 21, 2, 2),
                Kind("chest-freezer", 1, InteriorMount.Floor, false, 24, 12, 2, 1),
                Kind("bread-shelf", 0, InteriorMount.Floor, false, 18, 15, 2, 1),
                Kind("baskets", 1, InteriorMount.Floor, false, 9, 9, 2, 1),
                Kind("price-board", 0, InteriorMount.Wall, false, 18, 11, 2, 1),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "cash-counter"),
                        Roll(3, 5, null, null, "grocer-shelf", "grocer-fridge", "bread-shelf"),
                        Roll(1, 3, null, null, "produce-stand", "chest-freezer", "baskets"),
                        Roll(0, 1, null, null, "price-board"),
                        Roll(0, 2, null, null, "shop-poster", "clock", "plant-medium"),
                    },
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", null, 0, 0.55, "retail/overlay/grocery-closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        public static readonly InteriorSpec RetailShopElectronics = new InteriorSpec
        {
            UnitType = "retail-shop-electronics",
            Group = "retail",
            BaseSprite = "units/retail-shop-electronics/empty_day",
            Room = new InteriorRoom(144, 48, 39, 42, 24, 20),
            Windows = Array.Empty<InteriorRect>(),
            Zones = new[] { new InteriorZone("room", 3, 140) },
            Catalog = new[]
            {
                Kind("cash-counter", 1, InteriorMount.Floor, false, 27, 15, 2, 1, looks: new[] { "busy" }, flip: true),
                Kind("shop-poster", 0, InteriorMount.Wall, true, 12, 11, 2, 2),
                Kind("plant-medium", 0, InteriorMount.Floor, true, 11, 18, 2, 1, flip: true),
                Kind("clock", 0, InteriorMount.Wall, true, 9, 9, 2, 1),
                Kind("tv-stand", 0, InteriorMount.Floor, false, 18, 17, 3, 3, looks: new[] { "busy" }),
                Kind("tv-wall", 0, InteriorMount.Wall, false, 23, 9, 3, 2, looks: new[] { "busy" }),
                Kind("computer-table", 1, InteriorMount.Floor, false, 24, 14, 2, 2, looks: new[] { "busy" }),
                Kind("phone-counter", 1, InteriorMount.Floor, false, 18, 12, 2, 1, looks: new[] { "busy" }),
                Kind("speaker", 0, InteriorMount.Floor, true, 8, 15, 2, 2),
                Kind("box-shelf", 0, InteriorMount.Floor, false, 18, 18, 2, 2),
            },
            Templates = new[]
            {
                new InteriorTemplate
                {
                    Id = "random",
                    Name = "Random",
                    Fixed = Array.Empty<FixedProp>(),
                    Rolls = new[]
                    {
                        Roll(1, 1, null, null, "cash-counter"),
                        Roll(1, 2, null, null, "tv-wall"),
                        Roll(2, 4, null, null, "tv-stand", "box-shelf", "speaker"),
                        Roll(1, 2, null, null, "computer-table", "phone-counter"),
                        Roll(0, 2, null, null, "shop-poster", "clock", "plant-medium"),
                    },
                },
            },
            States = new[]
            {
                State("empty", null, null, 0, 0.55),
                State("closed", "idle", null, 0, 0.55, "retail/overlay/electronics-closed"),
                State("open", "idle", null, 0, 0),
                State("busy", "busy", null, 0, 0),
            },
        };

        /// <summary>The four retail lines, in the order the top two bits of a shop's seed pick them.</summary>
        public static readonly InteriorSpec[] RetailLines = { RetailShop, RetailShopBooks, RetailShopGrocery, RetailShopElectronics };

        /// <summary>Every spec by unit type; a retail line is listed under its own unit type.</summary>
        public static readonly IReadOnlyDictionary<string, InteriorSpec> ByType = new Dictionary<string, InteriorSpec>(StringComparer.Ordinal)
        {
            { "office", Office },
            { "condo", Condo },
            { "single-room", SingleRoom },
            { "double-room", DoubleRoom },
            { "suite", Suite },
            { "housekeeping", Housekeeping },
            { "cleaning-room", CleaningRoom },
            { "fast-food", FastFood },
            { "restaurant", Restaurant },
            { "security", Security },
            { "medical-center", MedicalCenter },
            { "parking-space", ParkingSpace },
            { "obrador", Obrador },
            { "library", Library },
            { "lounge", Lounge },
            { "coworking", Coworking },
            { "gym", Gym },
            { "spa", Spa },
            { "daycare", Daycare },
            { "viewpoint", Viewpoint },
            { "terrace", Terrace },
            { "helipad", Helipad },
            { "rooftop-pool", RooftopPool },
            { "retail-shop", RetailShop },
            { "retail-shop-books", RetailShopBooks },
            { "retail-shop-grocery", RetailShopGrocery },
            { "retail-shop-electronics", RetailShopElectronics },
        };

        static InteriorKind Kind(string kind, int layer, InteriorMount mount, bool decor, int width, int height, double weight, int max,
            string[]? looks = null, bool flip = false, string[]? zones = null, string[]? hiddenIn = null) => new InteriorKind
        {
            Kind = kind,
            Layer = layer,
            Mount = mount,
            Decor = decor,
            Width = width,
            Height = height,
            Weight = weight,
            Max = max,
            Looks = looks ?? Array.Empty<string>(),
            Flip = flip,
            Zones = zones,
            HiddenIn = hiddenIn,
        };

        static InteriorRoll Roll(int min, int max, string? zone, double? matching, params string[] kinds) => new InteriorRoll
        {
            Kinds = kinds,
            Min = min,
            Max = max,
            Zone = zone,
            Matching = matching,
        };

        static InteriorState State(string state, string? propLook, string? curtains, double shadeDay, double shadeNight, params string[] overlays) => new InteriorState
        {
            State = state,
            PropLook = propLook,
            Curtains = curtains,
            ShadeDay = shadeDay,
            ShadeNight = shadeNight,
            Overlays = overlays,
        };
    }
}
