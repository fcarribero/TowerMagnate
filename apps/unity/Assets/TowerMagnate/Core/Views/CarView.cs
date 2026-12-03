namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One elevator car as the client draws it: the fields of the web `CarView` the client reads,
    /// from CarViews.Collect, plus the shaft's number, type and column and whether the doors are open.
    /// </summary>
    public struct CarView
    {
        public string ShaftId;
        /// <summary>The number of the shaft id: s12 has 12.</summary>
        public int ShaftNumber;
        /// <summary>ShaftVisual.Type: 0 standard, 1 service, 2 express.</summary>
        public byte Type;
        /// <summary>The shaft's left column.</summary>
        public int X;
        /// <summary>The car's index in its shaft.</summary>
        public int Index;
        /// <summary>Dense index of the car's level.</summary>
        public int Position;
        /// <summary>Riders in the car.</summary>
        public int Load;
        /// <summary>
        /// The doors are open now: the car is dwelling at a stop, or about to close. The web view
        /// always reports closed doors (carViews in snapshot.ts), so this is the client's own reading
        /// of the car's phase.
        /// </summary>
        public bool DoorsOpen;

        /// <summary>The key the client merges cars by: the shaft number times 16 plus the car index (8 cars at most per shaft).</summary>
        public uint Key => (uint)ShaftNumber * 16u + (uint)Index;
    }
}
