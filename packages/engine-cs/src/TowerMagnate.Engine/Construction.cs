using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// What a builder is doing; kept in the person's `trip` number. A builder of an obrador walks in
    /// from the street in everyday clothes (`arriving`), changes in the obrador (`changingIn`), works,
    /// walks back to it at the end of the day (`returning`), changes again (`changingOut`) and leaves.
    /// </summary>
    public sealed class BuilderTask
    {
        public BuilderTask(string phase, double site)
        {
            Phase = phase;
            Site = site;
        }

        /// <summary>choosing, toSite, working, leaving, arriving, changingIn, returning or changingOut.</summary>
        public string Phase { get; }
        /// <summary>Unit number of the site the builder is heading to or working on, or 0.</summary>
        public double Site { get; }
    }

    /// <summary>Port of construction.ts: construction sites, the builder tasks and the crews that build them.</summary>
    public static class Construction
    {
        private static readonly double BuilderKind = Array.IndexOf(Shared.People.PersonKinds, "builder");
        private const double WorkStartStep = PeopleSchedules.BuilderWorkStartMinute * Calendar.StepsPerMinute;
        private const double WorkEndStep = PeopleSchedules.BuilderWorkEndMinute * Calendar.StepsPerMinute;
        private const double LastStartStep = WorkEndStep - PeopleSchedules.BuilderLastStartMinutes * Calendar.StepsPerMinute;
        private const double ChangeSteps = PeopleSchedules.BuilderChangeMinutes * Calendar.StepsPerMinute;

        /// <summary>The crew that comes in from outside has no obrador; its builders keep 0 as their home unit.</summary>
        private const double OutsideCrew = 0;

        /// <summary>
        /// Construction points a unit needs. An internal number: players never see it. Each builder adds
        /// BuilderBasePoints a game minute, so a crew of five finishes a site in the points divided by twenty
        /// minutes.
        /// </summary>
        private const double PointsPerCell = 60;

        /// <summary>The points one builder adds in a game minute before the tools bonus.</summary>
        private const double BuilderBasePoints = 4;

        public static double ConstructionPointsFor(string type)
        {
            var definition = Balance.UnitCatalog[type];
            var floors = definition.Height is FixedHeight fixedHeight ? fixedHeight.Floors : 1;
            return definition.Width * floors * PointsPerCell;
        }

        /// <summary>Lobbies and other structure go up at once; every other unit is built by the crew.</summary>
        public static bool IsBuiltByCrew(string type) => Balance.UnitCatalog[type].Category != "structure";

        private static int Compare(double difference) => difference < 0 ? -1 : difference > 0 ? 1 : 0;

        /// <summary>The sites in the order the crew takes them: priority sites first, then the first one placed first.</summary>
        public static List<ConstructionSite> SitesInOrder(TowerState state)
        {
            var sites = new List<ConstructionSite>(state.Sites.Values);
            JsArray.StableSort(sites, (a, b) =>
            {
                // Number(b.priority === true) - Number(a.priority === true) || placedAtStep || unit number
                double difference = (b.Priority == true ? 1 : 0) - (a.Priority == true ? 1 : 0);
                if (difference == 0) difference = a.PlacedAtStep - b.PlacedAtStep;
                if (difference == 0 || double.IsNaN(difference)) difference = Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id);
                return Compare(difference);
            });
            return sites;
        }

        /// <summary>The door of a site: the column in the middle of its footprint.</summary>
        public static TrekPlace SiteDoor(ConstructionSite site) =>
            new TrekPlace(site.Level, site.X + Math.Floor(Balance.UnitCatalog[site.Type].Width / 2));

        /// <summary>How far a site is from done, from 0 to 1.</summary>
        public static double SiteProgress(ConstructionSite site) =>
            JsMath.Min(site.Points / ConstructionPointsFor(site.Type), 1);

        /// <summary>Turns a finished site into its unit, vacant and with the same id.</summary>
        public static void CompleteSite(TowerState state, string id)
        {
            if (!state.Sites.TryGetValue(id, out var site)) return;
            state.Sites.Remove(id);
            var built = Units.NewUnit(id, site.Type, site.X, site.Level);
            built.Paid = site.Paid;
            built.PlacedAtStep = state.Step;
            built.Listed = site.Listed ?? Units.NewUnit(id, site.Type, site.X, site.Level).Listed;
            Units.WithLook(built);
            Appraisal.StartAtAppraisal(state, built);
            if (site.Price != null) built.Price = site.Price.Value;
            // A new units record, so the memos kept by units record see the new unit at once.
            var units = state.Units.Copy(unit => unit);
            units.Set(id, built);
            state.Units = units;
            if (site.Type == "security") People.AddPeopleForUnit(state, id);
            VenueStaff.AddCrew(state, id);
        }

        /// <summary>The appraisal a priced site would start at today, and the price it has unless the player chose one.</summary>
        public static double SiteAppraisal(TowerState state, ConstructionSite site) =>
            Appraisal.ComputeAppraisal(state, site.Type);

        /// <summary>The first four phases are stored as positive numbers, as they always were; the obrador ones as negative.</summary>
        private static readonly string[] Phases = { "choosing", "toSite", "working", "leaving" };
        private static readonly string[] ObradorPhases = { "arriving", "changingIn", "returning", "changingOut" };

        public static double EncodeBuilderTask(BuilderTask task)
        {
            var old = Array.IndexOf(Phases, task.Phase);
            if (old >= 0) return task.Site * Phases.Length + old + 1;
            return -(task.Site * ObradorPhases.Length + Array.IndexOf(ObradorPhases, task.Phase) + 1);
        }

        public static BuilderTask? DecodeBuilderTask(double trip)
        {
            if (trip == People.NoTrip) return null;
            var list = trip > 0 ? Phases : ObradorPhases;
            var code = Math.Abs(trip) - 1;
            var index = code % list.Length;
            if (index < 0 || index != Math.Floor(index)) return null;
            return new BuilderTask(list[(int)index], Math.Floor(code / list.Length));
        }

        public static bool IsBuilder(PersonPool pool, int slot) => pool.Kind[slot] == BuilderKind;

        /// <summary>The obrador number of the builder's crew, or 0 for the crew from outside.</summary>
        public static double CrewOf(PersonPool pool, int slot) => pool.HomeUnit[slot];

        /// <summary>
        /// True while the builder wears work clothes. The crew from outside always does; an obrador's
        /// builders change in their obrador on the way in and on the way out.
        /// </summary>
        public static bool BuilderWearsUniform(PersonPool pool, int slot)
        {
            if (CrewOf(pool, slot) == OutsideCrew) return true;
            var task = DecodeBuilderTask(slot < pool.Trip.Count ? pool.Trip[slot] : People.NoTrip);
            if (task == null) return false;
            return task.Phase == "choosing" ||
                task.Phase == "toSite" ||
                task.Phase == "working" ||
                task.Phase == "returning" ||
                task.Phase == "changingOut";
        }

        private static Unit? ObradorOf(TowerState state, double crew)
        {
            if (crew == OutsideCrew) return null;
            return state.Units.TryGetValue("u" + JsNumber.ToJsString(crew), out var unit) && unit.Type == "obrador" ? unit : null;
        }

        private static double UpgradeLevel(Unit? unit, string id)
        {
            if (unit?.Upgrades == null) return 0;
            return unit.Upgrades.TryGetValue(id, out var level) ? level : 0;
        }

        /// <summary>Builders in the crew of an obrador: the base crew plus one per level of storage.</summary>
        public static double CrewSize(Unit? unit) => PeopleSchedules.BuilderCrewSize + UpgradeLevel(unit, "storage");

        /// <summary>The share of construction noise left for a site this crew works on, from 1 down.</summary>
        public static double CrewNoiseFactor(TowerState state, double crew)
        {
            var level = UpgradeLevel(ObradorOf(state, crew), "quietEquipment");
            return JsMath.Max(0, 1 - level * PeopleSchedules.BuilderQuietShare);
        }

        private static TrekPlace UnitDoor(Unit unit) =>
            new TrekPlace(unit.Level, unit.X + Math.Floor(Balance.UnitCatalog[unit.Type].Width / 2));

        private static double StepOfDay(double step) => step % Clock.StepsPerDay;

        private static bool IsWorkDay(double step) =>
            Calendar.WeekdayOfDay(Math.Floor(step / Clock.StepsPerDay)) != Calendar.Weekdays.Sunday;

        /// <summary>True on a work day between the start and the end of the work hours.</summary>
        public static bool IsWorkTime(double step)
        {
            var time = StepOfDay(step);
            return IsWorkDay(step) && time >= WorkStartStep && time < WorkEndStep;
        }

        /// <summary>The crews with at least one builder in the pool.</summary>
        private static HashSet<double> CrewsPresent(PersonPool pool, List<int> slots)
        {
            var crews = new HashSet<double>();
            foreach (var slot in slots) crews.Add(CrewOf(pool, slot));
            return crews;
        }

        /// <summary>Which crew holds each site: a builder heading to it or working on it. Only looked up, never enumerated.</summary>
        private sealed class Claims : Dictionary<double, double>
        {
        }

        private sealed class Builder
        {
            public Builder(StepContext context, int slot, Claims claims)
            {
                Context = context;
                Slot = slot;
                Claims = claims;
            }

            public StepContext Context { get; }
            public int Slot { get; }
            public Claims Claims { get; }
        }

        private static TrekPlace PlaceOf(Builder builder)
        {
            var pool = builder.Context.State.People;
            return new TrekPlace(pool.Level[builder.Slot], pool.Column[builder.Slot]);
        }

        private static bool IsAt(Builder builder, TrekPlace place)
        {
            var here = PlaceOf(builder);
            return here.Level == place.Level && here.Column == place.Column;
        }

        private static void Save(Builder builder, BuilderTask task)
        {
            builder.Context.State.People.Trip[builder.Slot] = EncodeBuilderTask(task);
        }

        private static void StopTrek(Builder builder)
        {
            if (Trek.IsOnTrek(builder.Context.State.People, builder.Slot)) Trek.CancelTrek(builder.Context, builder.Slot);
        }

        /// <summary>Heads for the entrance and leaves the tower there; with no entrance or route, leaves at once.</summary>
        private static void Leave(Builder builder)
        {
            var state = builder.Context.State;
            var pool = state.People;
            StopTrek(builder);
            var onRight = Rng.Chance(state.Rng, 0.5);
            foreach (var side in new[] { onRight, !onRight })
            {
                var exit = OfficeRoutine.EntrancePlace(state, side);
                if (exit == null) break;
                Save(builder, new BuilderTask("leaving", 0));
                if (Trek.StartTrek(builder.Context, builder.Slot, new TrekPlace(exit.Value.Level, exit.Value.Column), Street.StreetColumn(side))) return;
            }
            People.RemovePerson(state, pool.Id[builder.Slot]);
        }

        /// <summary>
        /// The work is over for the builder. One of an obrador walks back to it to change first; the crew
        /// from outside, or one whose obrador is gone, walks straight out.
        /// </summary>
        private static void GoHome(Builder builder)
        {
            var state = builder.Context.State;
            var pool = state.People;
            var task = DecodeBuilderTask(pool.Trip[builder.Slot]);
            if (task?.Phase == "returning" || task?.Phase == "changingOut" || task?.Phase == "leaving") return;
            var obrador = ObradorOf(state, CrewOf(pool, builder.Slot));
            if (obrador == null || !BuilderWearsUniform(pool, builder.Slot))
            {
                Leave(builder);
                return;
            }
            StopTrek(builder);
            var door = UnitDoor(obrador);
            if (IsAt(builder, door))
            {
                StartChanging(builder, "changingOut");
                return;
            }
            Save(builder, new BuilderTask("returning", 0));
            if (!Trek.StartTrek(builder.Context, builder.Slot, door)) Leave(builder);
        }

        private static void StartChanging(Builder builder, string phase)
        {
            Save(builder, new BuilderTask(phase, 0));
            builder.Context.State.People.DueStep[builder.Slot] = builder.Context.State.Step + ChangeSteps;
        }

        private static void Claim(Builder builder, string phase, double site)
        {
            Save(builder, new BuilderTask(phase, site));
            builder.Claims[site] = CrewOf(builder.Context.State.People, builder.Slot);
        }

        /// <summary>
        /// Takes the first site in the queue that no other crew holds and the builder can reach, or goes
        /// home when there is none. A crew's builders all go to the same site.
        /// </summary>
        private static void Choose(Builder builder)
        {
            var state = builder.Context.State;
            if (!IsWorkTime(state.Step))
            {
                GoHome(builder);
                return;
            }
            StopTrek(builder);
            var crew = CrewOf(state.People, builder.Slot);
            foreach (var site in SitesInOrder(state))
            {
                var number = Units.UnitNumber(site.Id);
                if (builder.Claims.TryGetValue(number, out var holder) && holder != crew) continue;
                var door = SiteDoor(site);
                if (IsAt(builder, door))
                {
                    Claim(builder, "working", number);
                    return;
                }
                if (Trek.StartTrek(builder.Context, builder.Slot, door))
                {
                    Claim(builder, "toSite", number);
                    return;
                }
            }
            GoHome(builder);
        }

        private static ConstructionSite? SiteOf(Builder builder, BuilderTask task) =>
            builder.Context.State.Sites.TryGetValue("u" + JsNumber.ToJsString(task.Site), out var site) ? site : null;

        private static void AdvanceBuilder(Builder builder)
        {
            var state = builder.Context.State;
            var pool = state.People;
            var task = DecodeBuilderTask(pool.Trip[builder.Slot]);
            if (task == null)
            {
                Choose(builder);
                return;
            }
            if (task.Phase == "leaving")
            {
                if (!Trek.IsOnTrek(pool, builder.Slot)) People.RemovePerson(state, pool.Id[builder.Slot]);
                return;
            }
            if (AdvanceAtObrador(builder, task)) return;
            if (!IsWorkTime(state.Step))
            {
                GoHome(builder);
                return;
            }
            var site = SiteOf(builder, task);
            switch (task.Phase)
            {
                case "choosing":
                    Choose(builder);
                    return;
                case "toSite":
                    if (site == null)
                    {
                        Choose(builder);
                    }
                    else if (Trek.TrekPhaseAt(pool, builder.Slot) == "noRoute")
                    {
                        StopTrek(builder);
                        GoHome(builder);
                    }
                    else if (!Trek.IsOnTrek(pool, builder.Slot))
                    {
                        if (IsAt(builder, SiteDoor(site))) Claim(builder, "working", task.Site);
                        else Choose(builder);
                    }
                    return;
                case "working":
                    if (site == null)
                    {
                        Choose(builder);
                        return;
                    }
                    if (state.Step % Calendar.StepsPerMinute != 0) return;
                    site.Points += PointsThisMinute(builder);
                    if (site.Points >= ConstructionPointsFor(site.Type)) CompleteSite(state, site.Id);
                    return;
            }
        }

        /// <summary>
        /// The points a builder adds in a minute: BuilderBasePoints times 1, and a share more for each level of the tools of the
        /// crew's obrador. The share is rounded up or down by a dither on the builder and the minute, so
        /// the crew's average is exact and every run gives the same points.
        /// </summary>
        private static double PointsThisMinute(Builder builder)
        {
            var state = builder.Context.State;
            var pool = state.People;
            var tools = UpgradeLevel(ObradorOf(state, CrewOf(pool, builder.Slot)), "tools");
            if (tools == 0) return BuilderBasePoints;
            var extra = tools * PeopleSchedules.BuilderToolsBonus;
            var whole = Math.Floor(extra);
            var minute = Math.Floor(state.Step / Calendar.StepsPerMinute);
            return BuilderBasePoints * (1 + whole + (Heat.Dither(pool.Id[builder.Slot], minute) < extra - whole ? 1 : 0));
        }

        /// <summary>Handles the phases at the obrador; true when the builder was in one of them.</summary>
        private static bool AdvanceAtObrador(Builder builder, BuilderTask task)
        {
            var state = builder.Context.State;
            var pool = state.People;
            switch (task.Phase)
            {
                case "arriving":
                    {
                        if (Trek.IsOnTrek(pool, builder.Slot)) return true;
                        var obrador = ObradorOf(state, CrewOf(pool, builder.Slot));
                        if (obrador == null || !IsWorkTime(state.Step))
                        {
                            Leave(builder);
                            return true;
                        }
                        var door = UnitDoor(obrador);
                        if (IsAt(builder, door)) StartChanging(builder, "changingIn");
                        else if (!Trek.StartTrek(builder.Context, builder.Slot, door)) Leave(builder);
                        return true;
                    }
                case "changingIn":
                    if (state.Step < pool.DueStep[builder.Slot]) return true;
                    pool.DueStep[builder.Slot] = People.NothingDue;
                    Save(builder, new BuilderTask("choosing", 0));
                    Choose(builder);
                    return true;
                case "returning":
                    {
                        if (Trek.IsOnTrek(pool, builder.Slot)) return true;
                        var obrador = ObradorOf(state, CrewOf(pool, builder.Slot));
                        if (obrador != null && IsAt(builder, UnitDoor(obrador))) StartChanging(builder, "changingOut");
                        else Leave(builder);
                        return true;
                    }
                case "changingOut":
                    if (state.Step < pool.DueStep[builder.Slot]) return true;
                    pool.DueStep[builder.Slot] = People.NothingDue;
                    Leave(builder);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The sites held by a crew right now, from the builders heading to them or working on them.</summary>
        private static Claims ClaimsOf(PersonPool pool, List<int> slots)
        {
            var claims = new Claims();
            foreach (var slot in slots)
            {
                var task = DecodeBuilderTask(pool.Trip[slot]);
                if (task != null && (task.Phase == "toSite" || task.Phase == "working")) claims[task.Site] = CrewOf(pool, slot);
            }
            return claims;
        }

        private static List<int> BuilderSlots(PersonPool pool)
        {
            var slots = new List<int>();
            var kinds = pool.Kind;
            for (var slot = 0; slot < kinds.Count; slot++)
            {
                if (kinds[slot] == BuilderKind) slots.Add(slot);
            }
            return slots;
        }

        private static bool IsCrewStartTime(TowerState state) =>
            state.Step % Calendar.StepsPerMinute == 0 &&
            IsWorkDay(state.Step) &&
            StepOfDay(state.Step) >= WorkStartStep &&
            StepOfDay(state.Step) < LastStartStep;

        /// <summary>
        /// Starts the crews that are missing when there is work and time for it, and moves every builder on
        /// by one step. The crew from outside comes whenever there is a site; an obrador's crew comes while
        /// there are more sites than crews in the tower.
        /// </summary>
        public static SimulationSystem CreateConstructionSystem()
        {
            return context =>
            {
                var state = context.State;
                var pool = state.People;
                var slots = BuilderSlots(pool);
                if (IsCrewStartTime(state))
                {
                    var siteCount = state.Sites.Count;
                    if (siteCount > 0)
                    {
                        var present = CrewsPresent(pool, slots);
                        var before = pool.Id.Count;
                        if (!present.Contains(OutsideCrew))
                        {
                            BringCrew(context);
                            present.Add(OutsideCrew);
                        }
                        foreach (var unit in ObradorsInOrder(state))
                        {
                            if (present.Count >= siteCount) break;
                            var crew = Units.UnitNumber(unit.Id);
                            if (present.Contains(crew)) continue;
                            BringObradorCrew(context, unit);
                            present.Add(crew);
                        }
                        if (pool.Id.Count != before) slots = BuilderSlots(pool);
                    }
                }
                if (slots.Count == 0) return;
                var claims = ClaimsOf(pool, slots);
                // Backwards, because a builder who leaves the tower is removed from the pool; only the
                // builder's own slot is removed, and people who are added go after the last slot.
                for (var index = slots.Count - 1; index >= 0; index--)
                {
                    AdvanceBuilder(new Builder(context, slots[index], claims));
                }
            };
        }

        private static List<Unit> ObradorsInOrder(TowerState state)
        {
            var obradors = state.Units.Values.Where(unit => unit.Type == "obrador").ToList();
            JsArray.StableSort(obradors, (a, b) => Compare(Units.UnitNumber(a.Id) - Units.UnitNumber(b.Id)));
            return obradors;
        }

        /// <summary>A builder comes from the edge of the map on the side of the lobby end nearer a random column.</summary>
        private static TrekPlace StreetStart(TowerState state, double low, double high)
        {
            var onRight = Rng.NextInt(state.Rng, low, high) * 2 > low + high;
            var place = Street.StreetPlace(onRight);
            return new TrekPlace(place.Level, place.Column);
        }

        private static (double Low, double High)? LobbyEnds(TowerState state)
        {
            var left = OfficeRoutine.EntrancePlace(state, false);
            var right = OfficeRoutine.EntrancePlace(state, true);
            if (left == null || right == null) return null;
            return (JsMath.Min(left.Value.Column, right.Value.Column), JsMath.Max(left.Value.Column, right.Value.Column));
        }

        /// <summary>The crew from outside comes in through the main lobby entrance, already in work clothes.</summary>
        private static void BringCrew(StepContext context)
        {
            var state = context.State;
            var ends = LobbyEnds(state);
            if (ends == null) return;
            for (var index = 0; index < PeopleSchedules.BuilderCrewSize; index++)
            {
                var street = StreetStart(state, ends.Value.Low, ends.Value.High);
                People.AddPerson(state, new NewPerson { Kind = "builder", HomeUnit = OutsideCrew, Level = street.Level, Column = street.Column });
                var slot = state.People.Id.Count - 1;
                state.People.Trip[slot] = EncodeBuilderTask(new BuilderTask("choosing", 0));
            }
        }

        /// <summary>An obrador's crew comes in from the street in everyday clothes and walks to the obrador.</summary>
        private static void BringObradorCrew(StepContext context, Unit obrador)
        {
            var state = context.State;
            var ends = LobbyEnds(state);
            if (ends == null) return;
            var door = UnitDoor(obrador);
            var size = CrewSize(obrador);
            for (var index = 0; index < size; index++)
            {
                var street = StreetStart(state, ends.Value.Low, ends.Value.High);
                var id = People.AddPerson(state, new NewPerson { Kind = "builder", HomeUnit = Units.UnitNumber(obrador.Id), Level = street.Level, Column = street.Column });
                var slot = state.People.Id.Count - 1;
                state.People.Trip[slot] = EncodeBuilderTask(new BuilderTask("arriving", 0));
                if (!Trek.StartTrek(context, slot, door)) People.RemovePerson(state, id);
            }
        }

        /// <summary>At the end of the work day every builder goes home: an obrador's builders change first.</summary>
        private static void SendBuildersHome(StepContext context, HookOccurrence occurrence)
        {
            var pool = context.State.People;
            var slots = BuilderSlots(pool);
            var claims = new Claims();
            for (var index = slots.Count - 1; index >= 0; index--)
            {
                GoHome(new Builder(context, slots[index], claims));
            }
        }

        public static readonly ScheduledHook ConstructionEndHook = new ScheduledHook(
            "construction-end",
            HookSchedule.EveryDay(Math.Floor(PeopleSchedules.BuilderWorkEndMinute / 60), PeopleSchedules.BuilderWorkEndMinute % 60),
            SendBuildersHome);
    }
}
