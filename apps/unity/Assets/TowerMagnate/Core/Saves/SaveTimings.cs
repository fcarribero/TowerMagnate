namespace TowerMagnate.Client.Core
{
    /// <summary>How long the two halves of a save took, in milliseconds: the clone on the simulation thread and the gzip of the clone.</summary>
    public readonly struct SaveTimings
    {
        public SaveTimings(double cloneMs, double gzipMs)
        {
            CloneMs = cloneMs;
            GzipMs = gzipMs;
        }

        /// <summary>SavePipeline.CloneForSave, on the simulation thread.</summary>
        public double CloneMs { get; }

        /// <summary>SavePipeline.SerializeAsync, from the call until the bytes are ready (on the save worker when SavePipeline.SerializeOnWorker).</summary>
        public double GzipMs { get; }
    }
}
