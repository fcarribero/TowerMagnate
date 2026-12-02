using System.Collections.Generic;
using Newtonsoft.Json;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>A staircase or escalator. Its cells on `level` are the footprint; the level above has the landing.</summary>
    public class Transport
    {
        public string Id { get; set; } = "";
        /// <summary>"stairs" or "escalator".</summary>
        public string Type { get; set; } = "";
        public double X { get; set; }
        /// <summary>Lower level.</summary>
        public double Level { get; set; }
        public double Paid { get; set; }
        public double PlacedAtStep { get; set; }
    }

    public class RiderTrip
    {
        public double Destination { get; set; }
        public double BoardedStep { get; set; }
        public double WaitSteps { get; set; }
    }

    /// <summary>A non-empty queue at a stop, in one direction.</summary>
    public class HallCall
    {
        public double Level { get; set; }
        /// <summary>"up" or "down".</summary>
        public string Direction { get; set; } = "";
    }

    public class ElevatorCar
    {
        public double HomeLevel { get; set; }
        public double Level { get; set; }
        /// <summary>Person entity ids of the people inside the car.</summary>
        public List<string> Riders { get; set; } = new List<string>();
        /// <summary>Same order as `Riders`.</summary>
        public List<RiderTrip> Trips { get; set; } = new List<RiderTrip>();
        /// <summary>"idle", "moving", "opening", "dwelling" or "closing".</summary>
        public string Phase { get; set; } = "";
        /// <summary>"up", "down" or "idle".</summary>
        public string Direction { get; set; } = "";
        public double PhaseStepsLeft { get; set; }
        public List<HallCall> Assigned { get; set; } = new List<HallCall>();
        public double Paid { get; set; }
        public double PlacedAtStep { get; set; }
    }

    /// <summary>A person waiting at a stop, and the step they joined the queue.</summary>
    public class QueueEntry
    {
        public string Person { get; set; } = "";
        public double Destination { get; set; }
        public double JoinedStep { get; set; }
    }

    /// <summary>The two floor queues of one stop, first in line at index 0.</summary>
    public class StopQueues
    {
        public List<QueueEntry> Up { get; set; } = new List<QueueEntry>();
        public List<QueueEntry> Down { get; set; } = new List<QueueEntry>();
    }

    /// <summary>How a shaft runs during one band of the day.</summary>
    public class ShaftBand
    {
        /// <summary>"normal", "expressUp" or "expressDown".</summary>
        public string Mode { get; set; } = "";
        public double DwellSeconds { get; set; }
        public double ResponseDistance { get; set; }
    }

    /// <summary>Six bands for Monday to Friday and six for the weekend. Also the TS `ElevatorSchedule`.</summary>
    public class ShaftSchedule
    {
        public List<ShaftBand> Weekday { get; set; } = new List<ShaftBand>();
        public List<ShaftBand> Weekend { get; set; } = new List<ShaftBand>();
    }

    public class Shaft
    {
        public string Id { get; set; } = "";
        /// <summary>"standard", "service" or "express".</summary>
        public string Type { get; set; } = "";
        public double X { get; set; }
        public double Bottom { get; set; }
        public double Top { get; set; }
        public List<ElevatorCar> Cars { get; set; } = new List<ElevatorCar>();
        /// <summary>Levels where cars stop, ascending.</summary>
        public List<double> Stops { get; set; } = new List<double>();
        public ShaftSchedule Schedule { get; set; } = new ShaftSchedule();
        /// <summary>Stops that have someone waiting, by level number.</summary>
        public JsRecord<StopQueues> Queues { get; set; } = new JsRecord<StopQueues>();
        public double Paid { get; set; }
        public double PlacedAtStep { get; set; }
        /// <summary>Switched off by the player. Absent means enabled.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? Disabled { get; set; }
    }
}
