using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Keeps the unit and site state of the layout current. State that changes a few times a minute
    /// (who is home, who is asleep, which venues are open or staffed, garbage, a site's percent) is
    /// worked out again at most once per game minute, which is 6 steps, and at once when the layout
    /// version changes. A site whose percent reaches a new build stage is reported in
    /// SiteStageCrossed, so the host can bump the layout version. Layout changes need no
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
        // The arrays of the last refresh that changed nothing, written over by the next one.
        UnitVisual[]? spareUnits;
        SiteVisual[]? spareSites;

        /// <summary>The layout with the newest unit and site state; null before the first Refresh.</summary>
        public LayoutSnapshot? Layout => current;

        /// <summary>
        /// True when the last Refresh found a site, in the layout before and after, at a new
        /// ConstructionStages stage. Percent changes inside a stage leave it false.
        /// </summary>
        public bool SiteStageCrossed { get; private set; }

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
            SiteStageCrossed = false;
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
            LayoutBuilder.ComputeUnits(state, current.DisconnectedIds, current.Overlay, spareUnits, spareSites, out var units, out var sites);
            var changed = Diff(current.Units, units, unit => unit.Id, SameUnit, changedIds)
                | Diff(current.Sites, sites, site => site.Id, SameSite, changedIds);
            if (!changed)
            {
                spareUnits = units;
                spareSites = sites;
                return version;
            }
            // The new layout owns both arrays now.
            spareUnits = null;
            spareSites = null;
            SiteStageCrossed = StageCrossed(current.Sites, sites);
            current = current.WithUnits(units, sites);
            return ++version;
        }

        static bool SameUnit(UnitVisual a, UnitVisual b) =>
            a.Variant == b.Variant && a.Occupied == b.Occupied && a.Inside == b.Inside && a.Closed == b.Closed && a.Crewless == b.Crewless
            && a.Garbage == b.Garbage && a.Listed == b.Listed && a.Leased == b.Leased && a.ForRent == b.ForRent && a.ForSale == b.ForSale
            && a.Grade == b.Grade && a.PriceLevel == b.PriceLevel && a.RoomState == b.RoomState;

        static bool SameSite(SiteVisual a, SiteVisual b) =>
            a.Variant == b.Variant && a.Percent == b.Percent && a.Closed == b.Closed && a.PriceLevel == b.PriceLevel;

        /// <summary>Whether a site that is in both lists stands at another build stage after than before.</summary>
        static bool StageCrossed(SiteVisual[] before, SiteVisual[] after)
        {
            var sameOrder = before.Length == after.Length;
            for (var i = 0; sameOrder && i < after.Length; i++) sameOrder = before[i].Id == after[i].Id;
            if (sameOrder)
            {
                for (var i = 0; i < after.Length; i++)
                {
                    if (ConstructionStages.StageIndexOf(before[i].Percent) != ConstructionStages.StageIndexOf(after[i].Percent)) return true;
                }
                return false;
            }
            foreach (var site in after)
            {
                foreach (var old in before)
                {
                    if (old.Id != site.Id) continue;
                    if (ConstructionStages.StageIndexOf(old.Percent) != ConstructionStages.StageIndexOf(site.Percent)) return true;
                    break;
                }
            }
            return false;
        }

        /// <summary>
        /// Adds to ids the ids that differ between before and after: changed (not same), added or
        /// gone. Returns whether any did. Lists in the same order are compared in place.
        /// </summary>
        static bool Diff<T>(T[] before, T[] after, Func<T, string> id, Func<T, T, bool> same, List<string> ids)
        {
            var changed = false;
            var sameOrder = before.Length == after.Length;
            for (var i = 0; sameOrder && i < after.Length; i++) sameOrder = id(before[i]) == id(after[i]);
            if (sameOrder)
            {
                for (var i = 0; i < after.Length; i++)
                {
                    if (same(before[i], after[i])) continue;
                    ids.Add(id(after[i]));
                    changed = true;
                }
                return changed;
            }
            var previous = new Dictionary<string, T>(before.Length, StringComparer.Ordinal);
            foreach (var item in before) previous[id(item)] = item;
            foreach (var item in after)
            {
                if (previous.TryGetValue(id(item), out var old))
                {
                    previous.Remove(id(item));
                    if (same(old, item)) continue;
                }
                ids.Add(id(item));
                changed = true;
            }
            foreach (var gone in previous.Keys)
            {
                ids.Add(gone);
                changed = true;
            }
            return changed;
        }
    }
}
