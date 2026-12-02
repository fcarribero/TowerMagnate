using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>A goal the city offers: meet `Target` before `DeadlineStep` to earn the reward.</summary>
    public class Contract
    {
        public double Id { get; set; }
        /// <summary>"units", "goodGrades", "population" or "guests".</summary>
        public string Kind { get; set; } = "";
        /// <summary>The unit type to build, for a `units` contract only.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string? UnitType { get; set; }
        public double Target { get; set; }
        public double Reward { get; set; }
        /// <summary>The reputation segment that rises when the contract is met; null for none.</summary>
        public string? Segment { get; set; }
        public double DeadlineStep { get; set; }
    }

    /// <summary>The awards handed out at the start of a month, for the month before.</summary>
    public class AwardsResult
    {
        public double Year { get; set; }
        public double Month { get; set; }
        public List<string> Won { get; set; } = new List<string>();
    }

    /// <summary>The month under way, for the awards that compare it with its start.</summary>
    public class MonthRecord
    {
        public double StartPopulation { get; set; }
        public double Net { get; set; }
    }

    /// <summary>A unit some person of the tower asked for.</summary>
    public class PersonRequest
    {
        public double Id { get; set; }
        public string Wants { get; set; } = "";
        /// <summary>Person number of who asked; null when nobody of the kind was in.</summary>
        public double? Asker { get; set; }
        public string Segment { get; set; } = "";
        public double DeadlineStep { get; set; }
    }

    /// <summary>A visit under way.</summary>
    public class Story
    {
        /// <summary>"critic", "inspector" or "influencer".</summary>
        public string Kind { get; set; } = "";
        public double StartStep { get; set; }
        public double EndStep { get; set; }
    }

    /// <summary>Meta progress of the tower. Every part but `Milestones` may be missing.</summary>
    public class ProgressState
    {
        /// <summary>Milestone tier reached by each family, 1 to 4; a missing family has none.</summary>
        public JsRecord<double> Milestones { get; set; } = new JsRecord<double>();
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public JsRecord<double>? Reputation { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<Contract>? Contracts { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? NextContractId { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? ContractsDone { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public MonthRecord? Month { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public AwardsResult? LastAwards { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? AwardsWon { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? Loan { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<PersonRequest>? Requests { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? NextRequestId { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? RequestsDone { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public Story? Story { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public double? StoriesDone { get; set; }
    }
}
