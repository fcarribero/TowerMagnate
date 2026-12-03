using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Keeps the unit and site state of the layout current. State that changes a few times a minute
    /// (who is home, who is asleep, a site's percent) is worked out again at most once per game
    /// minute, which is 6 steps, and at once when the layout version changes. Layout changes need no
    /// list of changed ids: whoever sees a new layout version reads every unit again. Simulation
    /// thread only: it calls the engine.
    /// </summary>
    public sealed class UnitStateTracker
    {
        /// <summary>Steps in a game minute.</summary>
        public const int RefreshSteps = 6;

        LayoutSnapshot? current;
        int layoutVersion = -1;
        double lastRefreshStep;
        int version;

        /// <summary>The layout with the newest unit and site state; null before the first Refresh.</summary>
        public LayoutSnapshot? Layout => current;

        /// <summary>How many times the state was worked out; a test reads it to check the cadence.</summary>
        public int RefreshCount { get; private set; }

        /// <summary>Forgets the layout, so the next Refresh starts again. Used when the tower is replaced.</summary>
        public void Reset()
        {
            current = null;
            layoutVersion = -1;
        }

        /// <summary>
        /// Brings the unit state up to the state's step. The ids of the units and sites whose state
        /// changed, or that appeared or went away, are added to changedIds. Returns the unit state
        /// version, which goes up each time anything changed.
        /// </summary>
        public int Refresh(TowerState state, LayoutSnapshot layout, List<string> changedIds)
        {
            if (current == null || layout.Version != layoutVersion)
            {
                current = layout;
                layoutVersion = layout.Version;
                lastRefreshStep = state.Step;
                RefreshCount++;
                return ++version;
            }
            var elapsed = state.Step - lastRefreshStep;
            // A step that went backwards means another tower; work the state out at once.
            if (elapsed >= 0 && elapsed < RefreshSteps) return version;

            lastRefreshStep = state.Step;
            RefreshCount++;
            LayoutBuilder.ComputeUnits(state, current.DisconnectedIds, out var units, out var sites);
            var changed = Diff(current.Units, units, changedIds) | Diff(current.Sites, sites, changedIds);
            if (!changed) return version;
            current = current.WithUnits(units, sites);
            return ++version;
        }

        static bool Diff(UnitVisual[] before, UnitVisual[] after, List<string> changedIds)
        {
            var changed = false;
            var sameOrder = before.Length == after.Length;
            for (var i = 0; sameOrder && i < after.Length; i++) sameOrder = before[i].Id == after[i].Id;
            if (sameOrder)
            {
                for (var i = 0; i < after.Length; i++)
                {
                    if (before[i].Variant == after[i].Variant && before[i].Occupied == after[i].Occupied && before[i].Inside == after[i].Inside) continue;
                    changedIds.Add(after[i].Id);
                    changed = true;
                }
                return changed;
            }
            var previous = new Dictionary<string, UnitVisual>(before.Length, StringComparer.Ordinal);
            foreach (var unit in before) previous[unit.Id] = unit;
            foreach (var unit in after)
            {
                if (previous.TryGetValue(unit.Id, out var old))
                {
                    previous.Remove(unit.Id);
                    if (old.Variant == unit.Variant && old.Occupied == unit.Occupied && old.Inside == unit.Inside) continue;
                }
                changedIds.Add(unit.Id);
                changed = true;
            }
            foreach (var gone in previous.Keys)
            {
                changedIds.Add(gone);
                changed = true;
            }
            return changed;
        }

        static bool Diff(SiteVisual[] before, SiteVisual[] after, List<string> changedIds)
        {
            var changed = false;
            var sameOrder = before.Length == after.Length;
            for (var i = 0; sameOrder && i < after.Length; i++) sameOrder = before[i].Id == after[i].Id;
            if (sameOrder)
            {
                for (var i = 0; i < after.Length; i++)
                {
                    if (before[i].Variant == after[i].Variant && before[i].Percent == after[i].Percent) continue;
                    changedIds.Add(after[i].Id);
                    changed = true;
                }
                return changed;
            }
            var previous = new Dictionary<string, SiteVisual>(before.Length, StringComparer.Ordinal);
            foreach (var site in before) previous[site.Id] = site;
            foreach (var site in after)
            {
                if (previous.TryGetValue(site.Id, out var old))
                {
                    previous.Remove(site.Id);
                    if (old.Variant == site.Variant && old.Percent == site.Percent) continue;
                }
                changedIds.Add(site.Id);
                changed = true;
            }
            foreach (var gone in previous.Keys)
            {
                changedIds.Add(gone);
                changed = true;
            }
            return changed;
        }
    }
}
