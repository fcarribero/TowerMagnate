namespace TowerMagnate.Client.Core
{
    public struct TransportVisual
    {
        public string Id;
        /// <summary>0 stairs, 1 escalator.</summary>
        public byte Type;
        public int X;
        /// <summary>The lower level.</summary>
        public int Level;
    }
}
