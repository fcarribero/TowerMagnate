namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One static part of a shaft, as planShaft in elevatorPlan.ts places it: a sprite in the
    /// container of a level, in zoom 1 art pixels from that row's top-left corner (y grows down).
    /// </summary>
    public readonly struct ShaftPiece
    {
        /// <summary>A transport sprite id, such as "transport/standard-shaft/body".</summary>
        public readonly string Sprite;
        /// <summary>Dense index of the level whose row holds the piece.</summary>
        public readonly int Index;
        public readonly int X;
        public readonly int Y;

        public ShaftPiece(string sprite, int index, int x, int y)
        {
            Sprite = sprite;
            Index = index;
            X = x;
            Y = y;
        }
    }
}
