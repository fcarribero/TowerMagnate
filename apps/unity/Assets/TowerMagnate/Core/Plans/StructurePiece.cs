namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One thing to draw in a level row, in zoom 1 art pixels from the row's top-left corner. A piece
    /// with a Width repeats its sprite sideways to fill it.
    /// </summary>
    public readonly struct StructurePiece
    {
        /// <summary>A structure sprite id without its time, such as "floor" or "lobby-2-wall".</summary>
        public readonly string Subject;
        public readonly int X;
        public readonly int Y;
        public readonly int? Width;
        /// <summary>The sprite stands on Y instead of hanging from it.</summary>
        public readonly bool AnchorBottom;

        public StructurePiece(string subject, int x, int y, int? width = null, bool anchorBottom = false)
        {
            Subject = subject;
            X = x;
            Y = y;
            Width = width;
            AnchorBottom = anchorBottom;
        }
    }
}
