using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The drawn instances of one chunk of 8 levels. Never changed after it is made: a rebuilt chunk is
    /// a new object with a higher Version, and a ChunkSet shares the chunks that did not change.
    /// </summary>
    public sealed class ChunkData
    {
        public readonly int Version;
        public readonly ChunkBatch[] Batches;
        /// <summary>Every instance of the chunk; Bounds3.Empty when it has none.</summary>
        public readonly Bounds3 Bounds;

        public ChunkData(int version, ChunkBatch[] batches, Bounds3 bounds)
        {
            Version = version;
            Batches = batches;
            Bounds = bounds;
        }

        public static ChunkData EmptyAt(int version) => new ChunkData(version, Array.Empty<ChunkBatch>(), Bounds3.Empty);
    }
}
