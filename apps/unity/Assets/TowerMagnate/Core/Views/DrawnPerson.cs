namespace TowerMagnate.Client.Core
{
    /// <summary>One person the client draws: the fields of the web `PersonView` the client reads, from PeopleViews.Collect.</summary>
    public struct DrawnPerson
    {
        /// <summary>The person's slot in the pool, valid for the state it was collected from.</summary>
        public int Slot;
        /// <summary>Person number: p12 has 12.</summary>
        public double Id;
        /// <summary>One of PERSON_KINDS.</summary>
        public string Kind;
        /// <summary>Column; a rider takes the shaft's column.</summary>
        public int X;
        /// <summary>Level; a rider takes the car's level.</summary>
        public int Level;
        /// <summary>One of the PeopleViews.Mode constants.</summary>
        public byte Mode;
        public bool FacingLeft;
        /// <summary>0 normal, 1 stressed, 2 very stressed.</summary>
        public byte Stress;
        /// <summary>The stress score (0 to 10) as 0 to 255, for the stress view.</summary>
        public byte StressShade;
        public bool Carrying;
        public bool Uniform;
        /// <summary>Set while the person is on stairs or an escalator.</summary>
        public FlightInfo? Flight;
        /// <summary>The rider's index in its car's rider list, or -1 when not riding.</summary>
        public int RiderSlot;
        /// <summary>The car a rider is in (CarView.Key); 0 when not riding.</summary>
        public uint RiderCarKey;
        /// <summary>The type of the shaft a rider is in (ShaftVisual.Type); 0 when not riding.</summary>
        public byte RiderShaftType;
    }
}
