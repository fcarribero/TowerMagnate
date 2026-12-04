using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One car of a shaft: where it rests and how many ride it now.</summary>
    public struct CarInspection
    {
        public int Index;
        public int HomeLevel;
        public int Load;
    }

    /// <summary>One band of an elevator schedule.</summary>
    public struct ScheduleBand
    {
        /// <summary>"normal", "expressUp" or "expressDown".</summary>
        public string Mode;
        public double DwellSeconds;
        public double ResponseDistance;
    }

    /// <summary>The elevator window's data (inspect.ts inspectShaft with status "ok").</summary>
    public sealed class ShaftInspection : IInspectionView<ShaftInspection>
    {
        public string Id = "";
        /// <summary>"standard", "service" or "express".</summary>
        public string Type = "";
        public int Bottom;
        public int Top;
        public readonly List<int> Stops = new List<int>();
        public readonly List<CarInspection> Cars = new List<CarInspection>();
        /// <summary>Six bands each, copied out of the state.</summary>
        public readonly List<ScheduleBand> Weekday = new List<ScheduleBand>();
        public readonly List<ScheduleBand> Weekend = new List<ScheduleBand>();
        /// <summary>False while the player has the elevator switched off.</summary>
        public bool Enabled;

        public void CopyFrom(ShaftInspection source)
        {
            Id = source.Id;
            Type = source.Type;
            Bottom = source.Bottom;
            Top = source.Top;
            InspectCopy.List(source.Stops, Stops);
            InspectCopy.List(source.Cars, Cars);
            InspectCopy.List(source.Weekday, Weekday);
            InspectCopy.List(source.Weekend, Weekend);
            Enabled = source.Enabled;
        }
    }
}
