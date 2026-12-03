namespace TowerMagnate.Client.Core
{
    /// <summary>A sprite as two small integers: the atlas and the frame index inside it.</summary>
    public readonly struct SpriteRef
    {
        public static readonly SpriteRef None = new SpriteRef(ushort.MaxValue, ushort.MaxValue);

        public readonly ushort Atlas;
        public readonly ushort Index;

        public SpriteRef(ushort atlas, ushort index)
        {
            Atlas = atlas;
            Index = index;
        }

        public bool IsNone => Atlas == ushort.MaxValue;

        public override string ToString() => IsNone ? "SpriteRef.None" : "SpriteRef(" + Atlas + ", " + Index + ")";
    }
}
