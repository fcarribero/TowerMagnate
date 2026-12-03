namespace TowerMagnate.Client.Core
{
    /// <summary>The burned span of one level of a fire (protocol FireSpan), as plain numbers.</summary>
    public readonly struct FireSpanView
    {
        public readonly int Level;
        public readonly int X0;
        public readonly int X1;
        /// <summary>Both fronts of the level are out.</summary>
        public readonly bool Out;

        public FireSpanView(int level, int x0, int x1, bool isOut)
        {
            Level = level;
            X0 = x0;
            X1 = x1;
            Out = isOut;
        }
    }
}
