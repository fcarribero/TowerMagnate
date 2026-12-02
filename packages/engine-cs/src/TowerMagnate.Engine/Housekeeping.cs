using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A maid's task, kept in the person's `trip` number.</summary>
    public sealed class MaidTask
    {
        public MaidTask(string phase, double room, double cleanings)
        {
            Phase = phase;
            Room = room;
            Cleanings = cleanings;
        }

        public string Phase { get; }
        /// <summary>Unit number of the claimed room, or 0 with no claim.</summary>
        public double Room { get; }
        /// <summary>Cleanings started today.</summary>
        public double Cleanings { get; }
    }

    /// <summary>
    /// Port of housekeeping.ts. PARTIAL: only the task coding and the uniform check that `Outfit` calls
    /// (Task 11); the maid system comes with Task 13.
    /// </summary>
    public static class Housekeeping
    {
        private static readonly double MaidKind = Array.IndexOf(Shared.People.PersonKinds, "maid");

        private static readonly string[] Phases =
        {
            "waiting", "toRoom", "cleaning", "finished", "arriving", "changingIn", "changingOut", "leaving",
        };

        private const double CleaningsRange = 48;

        /// <summary>True while the maid wears her uniform: from the end of changing in to the end of changing out.</summary>
        public static bool MaidWearsUniform(MaidTask? task)
        {
            if (task == null) return false;
            return task.Phase == "waiting" ||
                task.Phase == "toRoom" ||
                task.Phase == "cleaning" ||
                task.Phase == "finished" ||
                task.Phase == "changingOut";
        }

        public static MaidTask? DecodeMaidTask(double trip)
        {
            if (trip == People.NoTrip) return null;
            var index = (trip - 1) % Phases.Length;
            if (double.IsNaN(index) || index < 0 || index != Math.Floor(index)) return null;
            var packed = Math.Floor((trip - 1) / Phases.Length);
            return new MaidTask(Phases[(int)index], Math.Floor(packed / CleaningsRange), packed % CleaningsRange);
        }

        public static bool IsMaid(PersonPool pool, int slot) => pool.Kind[slot] == MaidKind;

        public static MaidTask? MaidTaskAt(PersonPool pool, int slot)
        {
            if (!IsMaid(pool, slot)) return null;
            return DecodeMaidTask(pool.Trip[slot]);
        }
    }
}
