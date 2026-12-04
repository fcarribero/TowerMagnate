using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The person window's data (inspect.ts inspectPerson with status "ok").</summary>
    public sealed class PersonInspection : IInspectionView<PersonInspection>
    {
        /// <summary>The longest path kept, as inspectPerson cuts plannedPath.</summary>
        public const int MaxPathCells = 128;

        public string Id = "";
        /// <summary>The name the player gave, or null.</summary>
        public string? Name;
        /// <summary>The person kind, such as "resident".</summary>
        public string PersonKind = "";
        /// <summary>"walk", "wait", "ride", "stairs", "inside", "noRoute" or "outside".</summary>
        public string State = "";
        /// <summary>False while idle (the web's null destination).</summary>
        public bool HasDestination;
        /// <summary>"unit" or "exit".</summary>
        public string DestinationKind = "";
        /// <summary>For a "unit" destination only.</summary>
        public string? DestinationUnitId;
        public int DestinationLevel;
        /// <summary>0 to 10.</summary>
        public double StressScore;
        /// <summary>"normal", "stressed" or "veryStressed".</summary>
        public string Stress = "";
        /// <summary>Minutes of stress felt lately for each cause, rounded to tenths.</summary>
        public readonly Dictionary<string, double> StressCauses = new Dictionary<string, double>();
        public string? HomeUnitId;
        /// <summary>The space the person's vehicle is parked in ("u12"), or null.</summary>
        public string? ParkedIn;
        /// <summary>The cells of the trip as planned now, at most MaxPathCells; empty while idle or with a path of one cell.</summary>
        public readonly List<(int X, int Level)> Path = new List<(int X, int Level)>(MaxPathCells);
        /// <summary>The condo sale or hotel check-in step, or null.</summary>
        public double? SinceStep;
        public int TripsToday;

        public void CopyFrom(PersonInspection source)
        {
            Id = source.Id;
            Name = source.Name;
            PersonKind = source.PersonKind;
            State = source.State;
            HasDestination = source.HasDestination;
            DestinationKind = source.DestinationKind;
            DestinationUnitId = source.DestinationUnitId;
            DestinationLevel = source.DestinationLevel;
            StressScore = source.StressScore;
            Stress = source.Stress;
            InspectCopy.Dictionary(source.StressCauses, StressCauses);
            HomeUnitId = source.HomeUnitId;
            ParkedIn = source.ParkedIn;
            InspectCopy.List(source.Path, Path);
            SinceStep = source.SinceStep;
            TripsToday = source.TripsToday;
        }
    }
}
