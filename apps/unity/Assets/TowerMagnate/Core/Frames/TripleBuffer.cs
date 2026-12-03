using System;
using System.Threading;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Lock-free handoff of frames. The simulation thread fills Back and calls Publish only when
    /// CanPublish; the main thread calls TryTake and reads Front. Publishes and takes alternate,
    /// so every published frame is taken.
    /// </summary>
    public sealed class TripleBuffer<T> where T : class
    {
        T back;
        T ready;
        T front;
        int fresh;

        public TripleBuffer(T a, T b, T c)
        {
            back = a;
            ready = b;
            front = c;
        }

        /// <summary>The frame the simulation thread is filling.</summary>
        public T Back => back;

        /// <summary>True when the main thread has taken the last published frame.</summary>
        public bool CanPublish => Volatile.Read(ref fresh) == 0;

        /// <summary>Hands Back to the main thread. Throws when the last published frame was not taken yet.</summary>
        public void Publish()
        {
            if (Volatile.Read(ref fresh) != 0)
                throw new InvalidOperationException("Publish called while the last published frame is still untaken");
            back = Interlocked.Exchange(ref ready, back);
            Volatile.Write(ref fresh, 1);
        }

        public bool TryTake(out T frame)
        {
            if (Volatile.Read(ref fresh) == 0)
            {
                frame = front;
                return false;
            }
            front = Interlocked.Exchange(ref ready, front);
            Volatile.Write(ref fresh, 0);
            frame = front;
            return true;
        }

        /// <summary>The frame last taken by the main thread. Main thread only.</summary>
        public T Front => front;
    }
}
