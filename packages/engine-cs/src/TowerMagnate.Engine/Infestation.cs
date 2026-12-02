using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of infestation.ts.</summary>
    public static class Infestation
    {
        private static Unit? RoomAt(TowerState state, string id) =>
            state.Units.TryGetValue(id, out var unit) && Hotel.IsRoom(unit) ? unit : null;

        /// <summary>Rooms in increasing unit id, so every pass over them has the same order.</summary>
        private static List<Unit> AllRooms(TowerState state)
        {
            var rooms = new List<Unit>();
            foreach (var unit in state.Units.Values)
            {
                if (Hotel.IsRoom(unit)) rooms.Add(unit);
            }
            JsArray.StableSort(rooms, (a, b) => Units.UnitNumber(a.Id).CompareTo(Units.UnitNumber(b.Id)));
            return rooms;
        }

        /// <summary>
        /// The rooms next to this one on its level (hotel spec 7.2). Ruins, transport and shafts do not
        /// separate rooms, any other unit does.
        /// </summary>
        private static List<Unit> NeighboursOf(TowerState state, Unit room)
        {
            var units = new List<OccupantSpan>();
            if (state.Grid.Levels.TryGetValue(JsNumber.ToJsString(room.Level), out var row))
            {
                foreach (var span in row.Occupants)
                {
                    if (span.Occupant.Kind == "unit") units.Add(span);
                }
            }
            var index = units.FindIndex(span => span.Occupant is UnitOccupant occupant && occupant.Id == room.Id);
            var neighbours = new List<Unit>();
            foreach (var side in new[] { index - 1, index + 1 })
            {
                if (side < 0 || side >= units.Count) continue;
                var neighbour = units[side].Occupant is UnitOccupant occupant ? RoomAt(state, occupant.Id) : null;
                if (neighbour != null) neighbours.Add(neighbour);
            }
            return neighbours;
        }

        /// <summary>Hotel spec 7.3: the room stays infested until demolished; a stay in it ends at once.</summary>
        private static void Infest(StepContext context, Unit room)
        {
            StepCopy.WritableUnit(context.State, room);
            var hotel = room.Hotel!;
            if (hotel.State == "occupied")
            {
                People.RemovePeopleOfUnit(context.State, room.Id);
                UnitEvaluation.ClearUnitLedger(context.State, room.Id);
            }
            hotel.StayEndStep = null;
            hotel.ArrivalStep = null;
            hotel.RollDue = false;
            hotel.DirtyChecks = 0;
            room.Used = true;
            Hotel.SetRoomState(context, room, "infested");
        }

        private static HashSet<string> Spread(StepContext context, List<Unit> rooms)
        {
            var state = context.State;
            var infested = rooms.Where(room => room.Hotel!.State == "infested").ToList();
            var newlyInfested = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in infested)
            {
                foreach (var neighbour in NeighboursOf(state, source))
                {
                    if (neighbour.Hotel!.State == "infested" || newlyInfested.Contains(neighbour.Id)) continue;
                    Infest(context, neighbour);
                    newlyInfested.Add(neighbour.Id);
                }
            }
            return newlyInfested;
        }

        private static bool CountDirtyChecks(StepContext context, Unit room)
        {
            StepCopy.WritableUnit(context.State, room);
            room.Hotel!.DirtyChecks += 1;
            if (room.Hotel.DirtyChecks < PeopleSchedules.InfestationDirtyChecks) return false;
            Infest(context, room);
            return true;
        }

        private static void Announce(StepContext context, IEnumerable<double> levels)
        {
            var sorted = levels.ToList();
            JsArray.StableSort(sorted, (a, b) => a.CompareTo(b));
            foreach (var level in sorted)
            {
                context.Events.AddRange(News.EmitNews(context.State, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = level } }));
            }
        }

        /// <summary>Infests a dirty room now, with the same notice as the daily check.</summary>
        public static void InfestDirtyRoomNow(StepContext context, Unit room)
        {
            Infest(context, room);
            Announce(context, new[] { room.Level });
        }

        /// <summary>Hotel spec 7.1: spread from the rooms infested at the start, then count dirty rooms.</summary>
        public static void RunInfestationCheck(StepContext context)
        {
            var rooms = AllRooms(context.State);
            var infestedNow = Spread(context, rooms);
            // A JS Set keeps insertion order; the levels are sorted before they are announced anyway.
            var levels = new List<double>();
            void AddLevel(double level)
            {
                if (!levels.Contains(level)) levels.Add(level);
            }
            foreach (var room in AllRooms(context.State))
            {
                if (infestedNow.Contains(room.Id)) AddLevel(room.Level);
                else if (room.Hotel!.State == "dirty" && CountDirtyChecks(context, room)) AddLevel(room.Level);
            }
            Announce(context, levels);
        }

        public static readonly ScheduledHook InfestationHook = new ScheduledHook(
            "infestation-check",
            HookSchedule.EveryDay(Math.Floor(PeopleSchedules.InfestationCheckMinute / 60), PeopleSchedules.InfestationCheckMinute % 60),
            (context, _) => RunInfestationCheck(context));
    }
}
