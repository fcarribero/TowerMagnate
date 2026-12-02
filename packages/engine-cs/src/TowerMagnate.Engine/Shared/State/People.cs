using System.Collections.Generic;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Every person in the tower, one slot per person across parallel arrays of the same length.
    /// Slots are sorted by increasing person id with no gaps. The cause arrays come first, as in
    /// the TS pool (`StressCauseArrays`).
    /// </summary>
    public class PersonPool
    {
        public List<double> CauseWait { get; set; } = new List<double>();
        public List<double> CauseRide { get; set; } = new List<double>();
        public List<double> CauseStairs { get; set; } = new List<double>();
        public List<double> CauseQueue { get; set; } = new List<double>();
        public List<double> CauseNoRoute { get; set; } = new List<double>();
        public List<double> CauseWalk { get; set; } = new List<double>();
        public List<double> CauseNoise { get; set; } = new List<double>();
        public List<double> CauseDirt { get; set; } = new List<double>();
        public List<double> CauseCalm { get; set; } = new List<double>();
        public List<double> CauseParking { get; set; } = new List<double>();
        public List<double> CauseParkingPrice { get; set; } = new List<double>();

        /// <summary>The id the next person gets; ids are never reused.</summary>
        public double NextId { get; set; }
        /// <summary>Person number: person `p12` has id 12.</summary>
        public List<double> Id { get; set; } = new List<double>();
        /// <summary>Index into PERSON_KINDS.</summary>
        public List<double> Kind { get; set; } = new List<double>();
        public List<double> HomeUnit { get; set; } = new List<double>();
        public List<double> Level { get; set; } = new List<double>();
        public List<double> Column { get; set; } = new List<double>();
        public List<double> Trip { get; set; } = new List<double>();
        public List<double> DueStep { get; set; } = new List<double>();
        public List<double> Stress { get; set; } = new List<double>();
        public List<double> TripSum { get; set; } = new List<double>();
        public List<double> TripSlowFloors { get; set; } = new List<double>();
        public List<double> TripPartStep { get; set; } = new List<double>();
        public List<double> TripPartCut { get; set; } = new List<double>();
        public List<double> Trek { get; set; } = new List<double>();
        public List<double> TrekLevel { get; set; } = new List<double>();
        public List<double> TrekColumn { get; set; } = new List<double>();
        public List<double> TrekBudget { get; set; } = new List<double>();
        public List<double> LegVia { get; set; } = new List<double>();
        public List<double> LegLevel { get; set; } = new List<double>();
        public List<double> LegColumn { get; set; } = new List<double>();
        public List<double> LegStep { get; set; } = new List<double>();
        public List<double> TripSwitches { get; set; } = new List<double>();
        public List<double> QueueRechecks { get; set; } = new List<double>();
        public List<double> LeftShafts { get; set; } = new List<double>();
        public List<double> Facing { get; set; } = new List<double>();
        public List<double> Energy { get; set; } = new List<double>();
        public List<double> NameSeed { get; set; } = new List<double>();
        /// <summary>Ids of followed people, in increasing order.</summary>
        public List<double> Followed { get; set; } = new List<double>();
        /// <summary>Names the player gave, by person id.</summary>
        public JsRecord<string> Names { get; set; } = new JsRecord<string>();
    }
}
