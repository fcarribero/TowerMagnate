using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The elevator window's draft: a port of the web's elevatorDraft.ts helpers and of the state
    /// ElevatorWindow.tsx keeps (stops, car homes, the Desde and Hasta choices and the schedule).
    /// <para>
    /// Sync follows the web's resync: the draft takes the shaft's saved settings when they differ from
    /// the ones it last took (bottom, top, stops, car homes, schedule), and keeps the player's edits
    /// otherwise. A refresh where only the loads or the enabled switch moved leaves a dirty draft
    /// alone; a shaft resized, a car added or removed, or an Aplicar the engine accepted, all change
    /// the saved settings, and the draft then starts again from them, dropping its edits, as the web
    /// does.
    /// </para>
    /// <para>
    /// Aplicar sends one ConfigureShaftCommand (ToCommands); Cambiar recorrido sends Resize at once and
    /// is not part of Dirty, as in the web.
    /// </para>
    /// </summary>
    public sealed class ElevatorDraft
    {
        /// <summary>The ends the Desde and Hasta dropdowns offer, as ElevatorWindow.tsx's LOWEST_LEVEL and HIGHEST_LEVEL.</summary>
        public const int LowestLevel = -10;
        public const int HighestLevel = 100;

        /// <summary>MAX_CARS_PER_SHAFT of the shared package.</summary>
        public const int MaxCarsPerShaft = 8;

        static readonly double[] SkyLobbyLevels = Balance.TowerLayout.SkyLobbyFloors;

        readonly List<int> savedStops = new List<int>();
        readonly List<int> savedHomes = new List<int>();
        readonly List<int> stops = new List<int>();
        readonly List<int> homes = new List<int>();
        string shaftId = "";
        int savedBottom;
        int savedTop;
        bool synced;

        /// <summary>"standard", "service" or "express", of the shaft last synced.</summary>
        public string Type { get; private set; } = "";

        public int Bottom => savedBottom;

        public int Top => savedTop;

        public IReadOnlyList<int> Stops => stops;

        public IReadOnlyList<int> Homes => homes;

        public IReadOnlyList<int> SavedStops => savedStops;

        public IReadOnlyList<int> SavedHomes => savedHomes;

        /// <summary>The Desde choice.</summary>
        public int From { get; private set; }

        /// <summary>The Hasta choice.</summary>
        public int To { get; private set; }

        public ScheduleDraft Schedule { get; } = new ScheduleDraft();

        /// <summary>Stops, homes or a band differ from the saved settings (the title's asterisk).</summary>
        public bool Dirty => synced && (HasChanges(savedStops, savedHomes, stops, homes) || Schedule.Dirty);

        /// <summary>Aplicar is on: something changed and every band field is in range.</summary>
        public bool CanApply => Dirty && Schedule.Parse() != null;

        // ---- The helpers of elevatorDraft.ts ----

        /// <summary>Levels from bottom to top, skipping the missing level 0.</summary>
        public static List<int> LevelsBetween(int bottom, int top)
        {
            var levels = new List<int>();
            for (var level = bottom; level <= top; level++)
            {
                if (level != 0) levels.Add(level);
            }
            return levels;
        }

        public static bool IsExpressStop(int level) => level < 0 || level == 1 || Array.IndexOf(SkyLobbyLevels, (double)level) >= 0;

        /// <summary>Levels a shaft of this type may stop at, from the top down.</summary>
        public static List<int> OfferedLevels(string type, int bottom, int top)
        {
            var levels = LevelsBetween(bottom, top);
            levels.Reverse();
            if (type == "express") levels.RemoveAll(level => !IsExpressStop(level));
            return levels;
        }

        public static List<int> ToggleStop(IReadOnlyList<int> stops, int level)
        {
            var next = new List<int>(stops.Count + 1);
            var found = false;
            foreach (var stop in stops)
            {
                if (stop == level) found = true;
                else next.Add(stop);
            }
            if (!found) next.Add(level);
            next.Sort();
            return next;
        }

        /// <summary>A car whose home is no longer a stop goes to the lowest stop.</summary>
        public static List<int> HomesOnStops(IReadOnlyList<int> homes, IReadOnlyList<int> stops)
        {
            var result = new List<int>(homes.Count);
            foreach (var home in homes) result.Add(Contains(stops, home) || stops.Count == 0 ? home : stops[0]);
            return result;
        }

        public static bool HasChanges(IReadOnlyList<int> savedStops, IReadOnlyList<int> savedHomes, IReadOnlyList<int> stops, IReadOnlyList<int> homes) =>
            !Same(savedStops, stops) || !Same(savedHomes, homes);

        public static bool CanAddCar(int carCount) => carCount < MaxCarsPerShaft;

        public static bool CanRemoveCar(int carCount) => carCount > 1;

        // ---- The draft ----

        /// <summary>
        /// Takes the shaft's saved settings when they are not the ones last taken (or the shaft is
        /// another one); true when the draft started again from them, false when it kept its edits.
        /// </summary>
        public bool Sync(ShaftInspection view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (synced && SameSaved(view)) return false;
            synced = true;
            shaftId = view.Id;
            Type = view.Type;
            savedBottom = view.Bottom;
            savedTop = view.Top;
            savedStops.Clear();
            savedStops.AddRange(view.Stops);
            savedHomes.Clear();
            foreach (var car in view.Cars) savedHomes.Add(car.HomeLevel);
            Schedule.Reset(view.Weekday, view.Weekend);
            From = view.Bottom;
            To = view.Top;
            ResetStopsAndHomes();
            return true;
        }

        public void ToggleStop(int level) => ChangeStops(ToggleStop(stops, level));

        /// <summary>Todas: every level the shaft offers.</summary>
        public void AllStops()
        {
            var all = OfferedLevels(Type, savedBottom, savedTop);
            all.Sort();
            ChangeStops(all);
        }

        /// <summary>Ninguna.</summary>
        public void NoStops() => ChangeStops(new List<int>());

        /// <summary>The Base of the car at this position in the Cabinas list.</summary>
        public void SetHome(int position, int level)
        {
            if (position < 0 || position >= homes.Count) throw new ArgumentOutOfRangeException(nameof(position));
            homes[position] = level;
        }

        public void SetFrom(int level) => From = level;

        public void SetTo(int level) => To = level;

        /// <summary>Descartar: stops, homes and schedule go back to the saved ones; Desde and Hasta stay, as in the web.</summary>
        public void Discard()
        {
            ResetStopsAndHomes();
            Schedule.Discard();
        }

        /// <summary>What Aplicar sends: one ConfigureShaftCommand, or nothing when it is off.</summary>
        public Command[] ToCommands(string shaftId)
        {
            if (shaftId == null) throw new ArgumentNullException(nameof(shaftId));
            var schedule = Dirty ? Schedule.Parse() : null;
            if (schedule == null) return Array.Empty<Command>();
            var command = new ConfigureShaftCommand { ShaftId = shaftId, Schedule = schedule };
            foreach (var stop in stops) command.Stops.Add(stop);
            foreach (var home in homes) command.CarHomes.Add(home);
            return new Command[] { command };
        }

        /// <summary>Cambiar recorrido: the shaft to the Desde and Hasta choices.</summary>
        public ResizeShaftCommand Resize(string shaftId) => new ResizeShaftCommand { ShaftId = shaftId, Bottom = From, Top = To };

        void ChangeStops(List<int> next)
        {
            var moved = HomesOnStops(homes, next);
            stops.Clear();
            stops.AddRange(next);
            homes.Clear();
            homes.AddRange(moved);
        }

        void ResetStopsAndHomes()
        {
            stops.Clear();
            stops.AddRange(savedStops);
            homes.Clear();
            homes.AddRange(savedHomes);
        }

        bool SameSaved(ShaftInspection view)
        {
            if (!string.Equals(view.Id, shaftId, StringComparison.Ordinal) || view.Bottom != savedBottom || view.Top != savedTop) return false;
            if (!Same(view.Stops, savedStops) || view.Cars.Count != savedHomes.Count) return false;
            for (var index = 0; index < savedHomes.Count; index++)
            {
                if (view.Cars[index].HomeLevel != savedHomes[index]) return false;
            }
            return Schedule.SavedIs(view.Weekday, view.Weekend);
        }

        static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (var index = 0; index < list.Count; index++)
            {
                if (list[index] == value) return true;
            }
            return false;
        }

        static bool Same(IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            if (a.Count != b.Count) return false;
            for (var index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index]) return false;
            }
            return true;
        }
    }
}
