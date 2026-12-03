namespace TowerMagnate.Client.Core
{
    public struct ShaftVisual
    {
        public string Id;
        /// <summary>0 standard, 1 service, 2 express.</summary>
        public byte Type;
        public int X;
        public int Bottom;
        public int Top;
        public int[] Stops;
    }
}
