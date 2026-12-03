namespace TowerMagnate.Client.Core
{
    public enum MeshKind : byte
    {
        Box,
        Quad,
    }

    /// <summary>The instances of one chunk that share a mesh, an atlas and a material: one indirect draw.</summary>
    public sealed class ChunkBatch
    {
        /// <summary>Layer values: the material a batch is drawn with.</summary>
        public const int LayerBox = 0;
        public const int LayerQuad = 1;

        public readonly MeshKind Kind;
        public readonly int Atlas;
        public readonly int Layer;
        /// <summary>Empty for a quad batch.</summary>
        public readonly BoxInstance[] Boxes;
        /// <summary>Empty for a box batch.</summary>
        public readonly QuadInstance[] Quads;
        public readonly int Count;

        public ChunkBatch(MeshKind kind, int atlas, int layer, BoxInstance[] boxes, QuadInstance[] quads)
        {
            Kind = kind;
            Atlas = atlas;
            Layer = layer;
            Boxes = boxes;
            Quads = quads;
            Count = kind == MeshKind.Box ? boxes.Length : quads.Length;
        }
    }
}
