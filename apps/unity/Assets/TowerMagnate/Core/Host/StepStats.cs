using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>The times of the last 600 engine steps, in milliseconds. Simulation thread only.</summary>
    public sealed class StepStats
    {
        public const int Capacity = 600;

        readonly float[] ring = new float[Capacity];
        readonly float[] sorted = new float[Capacity];
        int count;
        int next;

        public float Last { get; private set; }

        public void Add(float milliseconds)
        {
            Last = milliseconds;
            ring[next] = milliseconds;
            next = (next + 1) % Capacity;
            if (count < Capacity) count++;
        }

        /// <summary>The median of the kept times, 0 when there are none. Sorts a copy, without allocating.</summary>
        public float Median
        {
            get
            {
                if (count == 0) return 0;
                Array.Copy(ring, sorted, count);
                Array.Sort(sorted, 0, count);
                var middle = count / 2;
                return count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
            }
        }

        public float Max
        {
            get
            {
                var max = 0f;
                for (var index = 0; index < count; index++)
                {
                    if (ring[index] > max) max = ring[index];
                }
                return max;
            }
        }
    }
}
