using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Collects the instances of the chunks being rebuilt, sorted into batches by mesh, atlas and
    /// layer. Simulation thread; one accumulator is reused between builds, so its lists keep their
    /// capacity. Only the chunks opened with Clear take instances: whatever lands in another chunk is
    /// dropped, because that chunk keeps its earlier data.
    /// </summary>
    public sealed class ChunkAccumulator
    {
        sealed class Batch
        {
            public MeshKind Kind;
            public int Atlas;
            public int Layer;
            public readonly List<BoxInstance> Boxes = new List<BoxInstance>();
            public readonly List<QuadInstance> Quads = new List<QuadInstance>();
        }

        sealed class Chunk
        {
            public bool Open;
            public readonly List<Batch> Batches = new List<Batch>();
            /// <summary>Batches in use; the ones after it are kept for reuse.</summary>
            public int Used;
            public Bounds3 Bounds = Bounds3.Empty;
        }

        readonly Chunk[] chunks = new Chunk[ChunkSet.ChunkCount];

        public ChunkAccumulator()
        {
            for (var i = 0; i < chunks.Length; i++) chunks[i] = new Chunk();
        }

        /// <summary>The sprites the geometry looks up. Set before adding rows.</summary>
        public AtlasCatalog Catalog { get; set; } = null!;

        /// <summary>Empties a chunk and opens it for instances.</summary>
        public void Clear(int chunk)
        {
            var target = chunks[chunk];
            target.Open = true;
            for (var i = 0; i < target.Used; i++)
            {
                target.Batches[i].Boxes.Clear();
                target.Batches[i].Quads.Clear();
            }
            target.Used = 0;
            target.Bounds = Bounds3.Empty;
        }

        /// <summary>
        /// Adds a box to every open chunk its y range overlaps, cut at each chunk's bottom and top y. The
        /// lowest chunk reaches down without limit and the highest up, so bedrock and top parapets stay
        /// whole. A box with no height goes to the chunk of its level.
        /// </summary>
        public void AddBox(int levelIndex, int atlas, int layer, in BoxInstance box)
        {
            if (box.Max.Y <= box.Min.Y)
            {
                AddCut(ChunkSet.ChunkOfLevelIndex(levelIndex), atlas, layer, box);
                return;
            }
            var first = ChunkOfY(box.Min.Y, false);
            var last = ChunkOfY(box.Max.Y, true);
            for (var chunk = first; chunk <= last; chunk++)
            {
                if (!chunks[chunk].Open) continue;
                var cut = box;
                if (chunk > 0 && cut.Min.Y < ChunkSet.BottomY(chunk)) cut.Min = new Vec3(cut.Min.X, ChunkSet.BottomY(chunk), cut.Min.Z);
                if (chunk < ChunkSet.ChunkCount - 1 && cut.Max.Y > ChunkSet.TopY(chunk)) cut.Max = new Vec3(cut.Max.X, ChunkSet.TopY(chunk), cut.Max.Z);
                AddCut(chunk, atlas, layer, cut);
            }
        }

        /// <summary>Adds a box, uncut, to the chunk of its level, even where it rises into the chunks above.</summary>
        public void AddWhole(int levelIndex, int atlas, int layer, in BoxInstance box) =>
            AddCut(ChunkSet.ChunkOfLevelIndex(levelIndex), atlas, layer, box);

        /// <summary>Adds a quad, whole, to the chunk of its level.</summary>
        public void AddQuad(int levelIndex, int atlas, int layer, in QuadInstance quad)
        {
            var target = chunks[ChunkSet.ChunkOfLevelIndex(levelIndex)];
            if (!target.Open) return;
            BatchOf(target, MeshKind.Quad, atlas, layer).Quads.Add(quad);
            var max = new Vec3(quad.Origin.X + quad.Size.X, quad.Origin.Y + quad.Size.Y, quad.Origin.Z);
            target.Bounds = target.Bounds.Encapsulate(quad.Origin, max);
        }

        /// <summary>
        /// Adds quads of one atlas and layer, given relative to an offset, whole to the chunk of a
        /// level: one batch lookup and one bounds update for all of them. localMin and localMax bound
        /// the quads before the offset, as AddQuad bounds each quad.
        /// </summary>
        public void AddQuads(int levelIndex, int atlas, int layer, QuadInstance[] quads, float offsetX, float offsetY, Vec3 localMin, Vec3 localMax)
        {
            var target = chunks[ChunkSet.ChunkOfLevelIndex(levelIndex)];
            if (!target.Open || quads.Length == 0) return;
            var list = BatchOf(target, MeshKind.Quad, atlas, layer).Quads;
            for (var i = 0; i < quads.Length; i++)
            {
                var quad = quads[i];
                quad.Origin = new Vec3(quad.Origin.X + offsetX, quad.Origin.Y + offsetY, quad.Origin.Z);
                list.Add(quad);
            }
            target.Bounds = target.Bounds.Encapsulate(
                new Vec3(localMin.X + offsetX, localMin.Y + offsetY, localMin.Z),
                new Vec3(localMax.X + offsetX, localMax.Y + offsetY, localMax.Z));
        }

        /// <summary>Closes a chunk and returns its data. The chunk must be open.</summary>
        public ChunkData Finish(int chunk, int version)
        {
            var target = chunks[chunk];
            if (!target.Open) throw new InvalidOperationException("Chunk " + chunk + " was not cleared before Finish");
            target.Open = false;
            var batches = new List<ChunkBatch>(target.Used);
            for (var i = 0; i < target.Used; i++)
            {
                var batch = target.Batches[i];
                if (batch.Kind == MeshKind.Box && batch.Boxes.Count > 0)
                    batches.Add(new ChunkBatch(MeshKind.Box, batch.Atlas, batch.Layer, batch.Boxes.ToArray(), Array.Empty<QuadInstance>()));
                else if (batch.Kind == MeshKind.Quad && batch.Quads.Count > 0)
                    batches.Add(new ChunkBatch(MeshKind.Quad, batch.Atlas, batch.Layer, Array.Empty<BoxInstance>(), batch.Quads.ToArray()));
            }
            return new ChunkData(version, batches.ToArray(), target.Bounds);
        }

        void AddCut(int chunk, int atlas, int layer, in BoxInstance box)
        {
            var target = chunks[chunk];
            if (!target.Open) return;
            BatchOf(target, MeshKind.Box, atlas, layer).Boxes.Add(box);
            target.Bounds = target.Bounds.Encapsulate(box.Min, box.Max);
        }

        static Batch BatchOf(Chunk chunk, MeshKind kind, int atlas, int layer)
        {
            for (var i = 0; i < chunk.Used; i++)
            {
                var batch = chunk.Batches[i];
                if (batch.Kind == kind && batch.Atlas == atlas && batch.Layer == layer) return batch;
            }
            if (chunk.Used == chunk.Batches.Count) chunk.Batches.Add(new Batch());
            var added = chunk.Batches[chunk.Used++];
            added.Kind = kind;
            added.Atlas = atlas;
            added.Layer = layer;
            return added;
        }

        /// <summary>The chunk holding a y; with topEdge, a y exactly on a chunk's bottom belongs to the chunk below.</summary>
        static int ChunkOfY(float y, bool topEdge)
        {
            var index = (int)Math.Floor(y / WorldMap.FloorHeight) + 10;
            if (topEdge && y == WorldMap.FloorYOfIndex(index)) index--;
            var chunk = (int)Math.Floor(index / (double)ChunkSet.LevelsPerChunk);
            return Math.Min(Math.Max(chunk, 0), ChunkSet.ChunkCount - 1);
        }
    }
}
