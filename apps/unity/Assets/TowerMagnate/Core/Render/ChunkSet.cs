namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The tower's drawn structure in chunks of 8 levels, by dense level index. A new set is made for
    /// each change; the chunks that did not change are the same objects as in the set before.
    /// </summary>
    public sealed class ChunkSet
    {
        public const int LevelsPerChunk = 8;
        /// <summary>ceil(114 / 8).</summary>
        public const int ChunkCount = 15;

        public readonly ChunkData[] Chunks;

        public ChunkSet(ChunkData[] chunks)
        {
            Chunks = chunks;
        }

        public static int ChunkOfLevelIndex(int index) => index / LevelsPerChunk;

        /// <summary>World y of the bottom of a chunk's lowest level.</summary>
        public static float BottomY(int chunk) => WorldMap.FloorYOfIndex(chunk * LevelsPerChunk);

        /// <summary>World y of the top of a chunk's highest level.</summary>
        public static float TopY(int chunk) => WorldMap.FloorYOfIndex((chunk + 1) * LevelsPerChunk);
    }
}
