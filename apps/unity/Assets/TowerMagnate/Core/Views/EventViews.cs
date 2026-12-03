using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What the active events show, as plain records: the burning spans of every fire (FireSpansOf of
    /// Events.View.BuildEventViews) and the wedding's cathedral and guests (WeddingOf). Read on the
    /// simulation thread straight from the state, in the order BuildEventViews gives, instead of
    /// through it: BuildEventViews makes new lists and a string per guest on every call. The lists are
    /// kept and reused; a read allocates nothing but the key enumerator of each burning fire.
    /// EventViewsTests checks a read against BuildEventViews.
    /// </summary>
    public sealed class EventViews
    {
        static readonly double GuestKind = Array.IndexOf(People.PersonKinds, "weddingGuest");

        readonly List<FireSpanView> spans = new List<FireSpanView>();
        readonly HashSet<int> guests = new HashSet<int>();

        /// <summary>Every burned span, fire by fire in event order, each fire's levels from the lowest.</summary>
        public IReadOnlyList<FireSpanView> Spans => spans;

        /// <summary>The cathedral of a pending wedding, or null.</summary>
        public string? Cathedral { get; private set; }

        public int GuestCount => guests.Count;

        /// <summary>The person (p12 is 12) is a guest of the pending wedding.</summary>
        public bool IsGuest(int personId) => guests.Contains(personId);

        public void Clear()
        {
            spans.Clear();
            guests.Clear();
            Cathedral = null;
        }

        public void Read(TowerState state)
        {
            Clear();
            foreach (var active in state.ActiveEvents)
            {
                if (!(active is Fire fire)) continue;
                var first = spans.Count;
                foreach (var key in fire.Levels.Keys)
                {
                    var burning = fire.Levels[key];
                    if (burning == null) continue;
                    var level = (int)double.Parse(key, CultureInfo.InvariantCulture);
                    var span = new FireSpanView(level, (int)burning.Left.X, (int)burning.Right.X, burning.Left.Out && burning.Right.Out);
                    // Insertion by level, as View.SpansOf sorts each fire's levels.
                    var at = spans.Count;
                    while (at > first && spans[at - 1].Level > level) at--;
                    spans.Insert(at, span);
                }
            }

            var wedding = state.Wedding;
            if (wedding == null || wedding.Outcome != "pending") return;
            Cathedral = wedding.Cathedral;
            var pool = state.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] == GuestKind) guests.Add((int)pool.Id[slot]);
            }
        }
    }
}
