using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EnginePeople = TowerMagnate.Engine.People;
using EngineParking = TowerMagnate.Engine.Parking;
using SharedPricing = TowerMagnate.Engine.Shared.Pricing;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The type's own fields of a unit window: inspect.ts unitDetails with leaseDetails,
    /// condoDetails, hotelDetails, cinemaDetails, venueDetails, housekeepingDetails, parkingDetails,
    /// serviceDetails, and siteDetails for a construction site. Simulation thread only.
    /// </summary>
    static class UnitDetailsBuilder
    {
        /// <summary>Service and amenity units nobody rents; their window shows upkeep and what they do.</summary>
        static readonly HashSet<string> ServiceTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "obrador",
            "garden",
            "lounge",
            "library",
            "gym",
            "daycare",
            "spa",
            "coworking",
            "data-center",
            "terrace",
            "viewpoint",
            "rooftop-pool",
            "helipad",
            "parking-ramp",
            "recycling-center",
            "subway-station",
        };

        /// <summary>Fills details for the unit's type; false for a type that shows only the common fields (the web's null).</summary>
        public static bool Fill(TowerState state, Unit unit, UnitDetails details)
        {
            switch (unit.Type)
            {
                case "office":
                case "retail-shop":
                    Lease(state, unit, details);
                    return true;
                case "condo":
                    Condo(state, unit, details);
                    return true;
                case "single-room":
                case "double-room":
                case "suite":
                    Hotel(state, unit, details);
                    return true;
                case "cinema":
                    Cinema(state, unit, details);
                    return true;
                case "fast-food":
                case "restaurant":
                    return Venue(state, unit, details);
                case "housekeeping":
                    Housekeeping(state, unit, details);
                    return true;
                case "security":
                    details.Reset(UnitDetails.Security);
                    Copy(VenuePeople.StaffOfUnit(state, unit, "police"), details.Officers);
                    return true;
                case "medical-center":
                    details.Reset(UnitDetails.Visit);
                    Workers(details, VenuePeople.StaffOfUnit(state, unit, "doctor"));
                    Customers(details, VenuePeople.VisitorsOfUnit(state, unit));
                    return true;
                case "parking-space":
                    Parking(state, unit, details);
                    return true;
                case "cleaning-room":
                    details.Reset(UnitDetails.Cleaning);
                    Workers(details, VenuePeople.StaffOfUnit(state, unit, "cleaner"));
                    return true;
                case "party-hall":
                case "cathedral":
                    details.Reset(UnitDetails.Visit);
                    Workers(details, VenuePeople.VenuePeopleOf(state, unit).Workers);
                    Customers(details, VenuePeople.VisitorsOfUnit(state, unit));
                    return true;
                default:
                    if (!ServiceTypes.Contains(unit.Type)) return false;
                    Service(state, unit, details);
                    return true;
            }
        }

        /// <summary>siteDetails: a priced site shows the price the player chose (or the appraisal it starts at) and the limits.</summary>
        public static void FillSite(TowerState state, ConstructionSite site, UnitDetails details)
        {
            details.Reset(UnitDetails.Construction);
            details.Priority = site.Priority == true;
            if (!SharedPricing.IsPricedType(site.Type)) return;
            var appraisal = Construction.SiteAppraisal(state, site);
            var price = site.Price ?? appraisal;
            var (min, max) = SharedPricing.PriceBounds(site.Type);
            details.HasPricing = true;
            details.Price = price;
            details.Appraisal = appraisal;
            details.PriceBand = SharedPricing.PriceBand(price, appraisal);
            details.PriceMin = min;
            details.PriceMax = max;
            details.PriceStep = 1;
            if (site.Type == "condo" || site.Type == "office" || site.Type == "retail-shop")
            {
                details.HasListed = true;
                details.Listed = site.Listed ?? TowerMagnate.Engine.Units.NewUnit(site.Id, site.Type, site.X, site.Level).Listed;
            }
        }

        static void Copy(List<string> source, List<string> target)
        {
            target.Clear();
            target.AddRange(source);
        }

        static void Workers(UnitDetails details, List<string> workers)
        {
            details.HasWorkers = true;
            Copy(workers, details.Workers);
        }

        static void Customers(UnitDetails details, List<string> customers)
        {
            details.HasCustomers = true;
            Copy(customers, details.Customers);
        }

        static int CapacityOf(Unit unit) => (int)(Balance.UnitCatalog[unit.Type].Capacity?.People ?? 1);

        /// <summary>pricing: the price, its appraisal, the band, the limits and the occupants' score.</summary>
        static void Pricing(TowerState state, Unit unit, UnitDetails details)
        {
            var (min, max) = SharedPricing.PriceBounds(unit.Type);
            details.HasPricing = true;
            details.Price = unit.Price;
            details.Appraisal = unit.Appraisal;
            details.PriceBand = SharedPricing.PriceBand(unit.Price, unit.Appraisal);
            details.PriceMin = min;
            details.PriceMax = max;
            details.PriceStep = 1;
            details.OccupantScore = UnitValue.OccupantScore(state, unit);
        }

        /// <summary>unitEvaluationParts: what the unit's grade is made of now.</summary>
        static void Parts(TowerState state, Unit unit, UnitDetails details)
        {
            var parts = EvaluationReasons.EvaluationParts(state, unit);
            var view = details.EvaluationParts;
            details.HasEvaluationParts = true;
            view.OccupantScore = parts.OccupantScore;
            view.FairPrice = parts.FairPrice;
            view.Noisy = parts.Noisy;
            view.MainCause = parts.MainCause;
            view.NeighborPull = parts.PulledBy != null;
            view.Parking = parts.Parking;
            Copy(parts.Synergies, view.Synergies);
        }

        static void Lease(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Lease);
            var lease = unit.Lease;
            details.State = lease != null ? "occupied" : "forRent";
            details.Persons = (int)EnginePeople.CountPeopleOfUnit(state.People, unit.Id);
            details.Capacity = CapacityOf(unit);
            details.Evaluation = unit.Evaluation;
            Pricing(state, unit, details);
            details.HasListed = true;
            details.Listed = unit.Listed;
            details.WeeklyRent = lease?.Rent;
            details.NextPaymentStep = lease?.NextDueStep;
            Workers(details, VenuePeople.PeopleOfUnit(state, unit).Workers);
            details.HasCustomers = true;
            if (unit.Type == "retail-shop") Copy(VenuePeople.VenuePeopleOf(state, unit).Customers, details.Customers);
            Parts(state, unit, details);
        }

        static void Condo(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Condo);
            details.State = unit.Sale != null ? "sold" : "forSale";
            Copy(VenuePeople.PeopleOfUnit(state, unit).Residents, details.Residents);
            details.ResidentCount = (int)EnginePeople.CountPeopleOfUnit(state.People, unit.Id);
            details.Capacity = CapacityOf(unit);
            details.Evaluation = unit.Evaluation;
            Pricing(state, unit, details);
            details.HasListed = true;
            details.Listed = unit.Listed;
            details.NextEvaluationStep = unit.Sale?.NextEvaluationStep;
            Parts(state, unit, details);
        }

        static void Hotel(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Hotel);
            var room = unit.Hotel;
            details.State = room?.State ?? "clean";
            details.Guests = (int)EnginePeople.CountPeopleOfUnit(state.People, unit.Id);
            Copy(VenuePeople.PeopleOfUnit(state, unit).Residents, details.Tenants);
            details.Capacity = CapacityOf(unit);
            details.Evaluation = unit.Evaluation;
            Pricing(state, unit, details);
            details.CheckoutStep = room?.State == "occupied" ? room.StayEndStep : null;
            Parts(state, unit, details);
        }

        static void Cinema(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Cinema);
            var age = Films.FilmAgeDays(state, unit);
            details.FilmAgeDays = age == null ? (int?)null : (int)age.Value;
            details.FilmWeek = age == null ? (int?)null : (int)Math.Floor(age.Value / 7) + 1;
            var people = VenuePeople.VenuePeopleOf(state, unit);
            Workers(details, people.Workers);
            Customers(details, people.Customers);
        }

        /// <summary>venueDetails: the day's counts and result, the crew and the customers; false without a summary.</summary>
        static bool Venue(TowerState state, Unit unit, UnitDetails details)
        {
            var summary = Venues.FoodVenueSummary(state, unit);
            if (summary == null) return false;
            var people = VenuePeople.VenuePeopleOf(state, unit);
            details.Reset(UnitDetails.Venue);
            details.Served = (int)summary.Served;
            details.Opens = (int)summary.Opens;
            details.Closes = (int)summary.Closes;
            details.ResultToday = summary.ResultToday;
            details.Today.Clear();
            details.Today.AddRange(summary.Today);
            details.Average.Clear();
            details.Average.AddRange(summary.Average);
            Workers(details, people.Workers);
            details.WorkersInside = (int)people.WorkersInside;
            Customers(details, people.Customers);
            details.Inside = people.Customers.Count;
            details.HoursOpen = (int)(unit.Hours?.Open ?? summary.Opens);
            details.HoursClose = (int)(unit.Hours?.Close ?? summary.Closes);
            details.Enabled = unit.Enabled;
            details.ActiveToday = unit.ActiveToday;
            return true;
        }

        static void Housekeeping(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Housekeeping);
            var summary = TowerMagnate.Engine.Housekeeping.HousekeepingSummary(state, unit.Id);
            details.MaidsWorking = (int)summary.Working;
            details.Maids = (int)summary.Maids;
            Workers(details, VenuePeople.MaidsOfUnit(state, unit));
            details.DirtyRooms = (int)summary.DirtyRooms;
        }

        /// <summary>parkingDetails: who holds the space, the unit they belong to, and the hourly price of every space.</summary>
        static void Parking(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Parking);
            details.Price = state.Parking.Price;
            details.PriceMin = 0;
            details.PriceMax = Balance.ParkingPriceMax;
            details.PriceStep = 1;
            var space = double.Parse(unit.Id.Substring(1), CultureInfo.InvariantCulture);
            foreach (var held in state.Parking.Spaces.Entries)
            {
                if (held.Value != space) continue;
                var slot = EnginePeople.SlotOfPerson(state.People, double.Parse(held.Key, CultureInfo.InvariantCulture));
                if (slot < 0) continue;
                var person = EnginePeople.PersonAt(state.People, slot);
                details.State = "assigned";
                details.Holder = person.Id;
                details.HolderKind = person.Kind;
                details.HolderUnitId = person.HomeUnit;
                return;
            }
            var connected = false;
            foreach (var other in EngineParking.ConnectedSpaces(state))
            {
                if (other.Id == unit.Id) connected = true;
            }
            details.State = connected ? "free" : "disconnected";
            details.Holder = null;
            details.HolderKind = null;
            details.HolderUnitId = null;
        }

        /// <summary>serviceDetails: the weekly upkeep and the effects of the type.</summary>
        static void Service(TowerState state, Unit unit, UnitDetails details)
        {
            details.Reset(UnitDetails.Service);
            details.Upkeep = Upkeep.AmountAtStars(unit.Type, state.Stars);
            if (unit.Type == "obrador")
            {
                Workers(details, VenuePeople.StaffOfUnit(state, unit, "builder"));
                details.Crew = (int)Construction.CrewSize(unit);
            }
            if (Balance.ComfortAura.TryGetValue(unit.Type, out var aura) && aura != null)
            {
                details.HasCalm = true;
                details.CalmFactor = aura.Calm;
                details.CalmCells = (int)aura.Cells;
            }
            if (unit.Type == "library") details.NoiseKeep = Balance.LibraryNoiseKeep;
            foreach (var rule in Balance.Synergies)
            {
                if (rule.Source != unit.Type) continue;
                details.HasSynergy = true;
                Copy(rule.Targets, details.SynergyTargets);
                details.SynergyLevels = (int)rule.Levels;
                details.SynergyCells = (int)rule.Cells;
                details.SynergyPercent = (int)rule.FairPricePercent;
                details.SynergyLifted = Synergies.SynergyTargets(state, unit).Count;
                break;
            }
            if (unit.Type == "viewpoint") details.DailyIncome = Rooftop.ViewpointIncome(Population.PopulationOf(state).Total);
            if (unit.Type == "data-center") details.DailyIncome = Balance.DataCenterDailyIncome;
            if (unit.Type == "helipad") details.DailyReputation = Balance.HelipadDailyReputation;
            if (unit.Type == "parking-ramp")
            {
                details.HasRamp = true;
                details.RampConnected = EngineParking.ConnectedRamps(state).Contains(unit);
                details.RampSpaces = EngineParking.ConnectedSpaces(state).Count;
            }
            if (unit.Type == "recycling-center") details.ServesPeople = Balance.RecyclingPeoplePerCenter;
            if (unit.Type == "subway-station") details.VisitorFactor = PeopleSchedules.SubwayVisitorFactor;
        }
    }
}
