using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>The burned span of one level of a fire (protocol `FireSpan`).</summary>
    public sealed class FireSpan
    {
        public double Level { get; set; }
        public double X0 { get; set; }
        public double X1 { get; set; }
        /// <summary>True once both fronts of the level are out.</summary>
        public bool Out { get; set; }
    }

    /// <summary>
    /// What the client sees of an event (protocol `EventView`): a "decision", a "disaster" or a
    /// "wedding". Fields that do not belong to the kind are null and left out of the JSON.
    /// </summary>
    public sealed class EventView
    {
        public string Kind { get; set; } = "";
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Id { get; set; }
        /// <summary>For a decision: "bomb" or "fire".</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Decision { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? DeadlineStep { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<string>? Options { get; set; }
        /// <summary>Only for a bomb threat.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Ransom { get; set; }
        /// <summary>Only for a fire decision: the floor it burns on.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Level { get; set; }
        /// <summary>For a disaster: "bomb" or "fire".</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Disaster { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<CellRange>? Cells { get; set; }
        /// <summary>Only for a fire: the burned span of every level that has burned.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<FireSpan>? Spans { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? Cathedral { get; set; }
        /// <summary>The wedding guests in the tower so far.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<string>? Guests { get; set; }
    }

    /// <summary>Port of events/view.ts.</summary>
    public static class View
    {
        private static readonly double GuestKind = Array.IndexOf(Shared.People.PersonKinds, "weddingGuest");

        private static List<FireSpan> SpansOf(Shared.Fire fire)
        {
            var levels = fire.Levels.Keys.Select(key => double.Parse(key, CultureInfo.InvariantCulture)).ToList();
            JsArray.StableSort(levels, (a, b) => a.CompareTo(b));
            return levels.Select(level =>
            {
                var burning = fire.Levels[JsNumber.ToJsString(level)];
                return new FireSpan { Level = level, X0 = burning.Left.X, X1 = burning.Right.X, Out = burning.Left.Out && burning.Right.Out };
            }).ToList();
        }

        private static EventView ViewOf(ActiveEvent active)
        {
            if (active.Decision.Choice == null)
            {
                var view = new EventView
                {
                    Kind = "decision",
                    Id = active.Id,
                    Decision = active.Kind,
                    DeadlineStep = active.Decision.DeadlineStep,
                    Options = active.Decision.Options.ToList(),
                };
                if (active is BombThreat bomb)
                {
                    view.Ransom = bomb.Ransom;
                }
                else if (active is Shared.Fire fire)
                {
                    view.Level = fire.Level;
                    view.Spans = SpansOf(fire);
                }
                return view;
            }
            var disaster = new EventView { Kind = "disaster", Id = active.Id, Disaster = active.Kind, Cells = new List<CellRange>() };
            if (active is Shared.Fire burning) disaster.Spans = SpansOf(burning);
            return disaster;
        }

        private static List<EventView> WeddingViewOf(TowerState state)
        {
            var wedding = state.Wedding;
            if (wedding == null || wedding.Outcome != "pending") return new List<EventView>();
            var pool = state.People;
            var guests = new List<string>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] == GuestKind) guests.Add(People.PersonEntityId(pool.Id[slot]));
            }
            return new List<EventView> { new EventView { Kind = "wedding", Cathedral = wedding.Cathedral, Guests = guests } };
        }

        /// <summary>What the client sees of the active events. Never includes where a bomb is hidden.</summary>
        public static List<EventView> BuildEventViews(TowerState state) =>
            state.ActiveEvents.Select(ViewOf).Concat(WeddingViewOf(state)).ToList();
    }
}
