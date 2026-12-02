using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    public class Decision
    {
        public double OpenStep { get; set; }
        public double DeadlineStep { get; set; }
        /// <summary>Dialog order, default last.</summary>
        public List<string> Options { get; set; } = new List<string>();
        public string DefaultChoice { get; set; } = "";
        /// <summary>Null while the decision is open.</summary>
        public string? Choice { get; set; }
    }

    /// <summary>A guard on the bomb search: its level, and the step its search ends once it has arrived.</summary>
    public class SearchingGuard
    {
        public double Level { get; set; }
        public double? EndStep { get; set; }
    }

    public class BombSearch
    {
        public double BombLevel { get; set; }
        /// <summary>"unsearched", "taken" or "searched", by level.</summary>
        public JsRecord<string> Levels { get; set; } = new JsRecord<string>();
        /// <summary>Keyed by person number.</summary>
        public JsRecord<SearchingGuard> Guards { get; set; } = new JsRecord<SearchingGuard>();
        /// <summary>Levels each guard found unreachable, keyed by person number.</summary>
        public JsRecord<List<double>> Unreachable { get; set; } = new JsRecord<List<double>>();
    }

    /// <summary>The cell of a bomb: a column on the bottom level of the unit it was drawn in.</summary>
    public class BombCell
    {
        public double X { get; set; }
        public double Level { get; set; }
    }

    public class FireFront
    {
        public double X { get; set; }
        public double Progress { get; set; }
        public bool Out { get; set; }
    }

    public class BurningLevel
    {
        public double IgnitionStep { get; set; }
        public double IgnitionColumn { get; set; }
        public FireFront Left { get; set; } = new FireFront();
        public FireFront Right { get; set; } = new FireFront();
    }

    public class FireGuard
    {
        public double Level { get; set; }
        /// <summary>"left" or "right"; null while the guard is still travelling to the level.</summary>
        public string? Side { get; set; }
        public double? ArrivedStep { get; set; }
    }

    /// <summary>A bomb threat or a fire, tagged by `kind`.</summary>
    [JsonConverter(typeof(ActiveEventConverter))]
    public abstract class ActiveEvent
    {
        protected ActiveEvent(string kind)
        {
            Kind = kind;
        }

        [JsonProperty("kind", Order = -2)]
        public string Kind { get; }

        [JsonProperty(Order = -1)]
        public string Id { get; set; } = "";

        [JsonProperty(Order = -1)]
        public Decision Decision { get; set; } = new Decision();
    }

    public sealed class BombThreat : ActiveEvent
    {
        public BombThreat() : base("bomb") { }
        public double Ransom { get; set; }
        /// <summary>Fixed when the threat opens; never sent to the client.</summary>
        public BombCell Bomb { get; set; } = new BombCell();
        /// <summary>Null until the search starts.</summary>
        public BombSearch? Search { get; set; }
    }

    public sealed class Fire : ActiveEvent
    {
        public Fire() : base("fire") { }
        public double StartStep { get; set; }
        /// <summary>The floor where the fire started.</summary>
        public double Level { get; set; }
        /// <summary>Every level that has burned in this fire.</summary>
        public JsRecord<BurningLevel> Levels { get; set; } = new JsRecord<BurningLevel>();
        /// <summary>Guards with a target, keyed by person number.</summary>
        public JsRecord<FireGuard> Guards { get; set; } = new JsRecord<FireGuard>();
    }

    public sealed class ActiveEventConverter : TaggedUnionConverter<ActiveEvent>
    {
        public ActiveEventConverter() : base("kind", new Dictionary<string, Type>
        {
            ["bomb"] = typeof(BombThreat),
            ["fire"] = typeof(Fire),
        })
        { }
    }
}
