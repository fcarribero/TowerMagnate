using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Plays every track once in a random order, then shuffles again. A new round never starts
    /// with the track that ended the last one, so no track plays twice in a row. Port of
    /// apps/web/src/audio/musicPlaylist.ts.
    /// </summary>
    public sealed class MusicPlaylist
    {
        readonly Random random;
        int[] order;
        int position;

        public MusicPlaylist(int count, Random random)
        {
            Count = Math.Max(0, count);
            this.random = random;
            order = Shuffled();
        }

        public int Count { get; }

        /// <summary>Index of the current track, or -1 with no tracks.</summary>
        public int Current => Count == 0 ? -1 : order[position];

        public int Next()
        {
            if (Count == 0) return -1;
            if (position + 1 < order.Length)
            {
                position++;
                return Current;
            }
            var last = Current;
            var shuffled = Shuffled();
            if (Count > 1 && shuffled[0] == last)
            {
                (shuffled[0], shuffled[1]) = (shuffled[1], shuffled[0]);
            }
            order = shuffled;
            position = 0;
            return Current;
        }

        /// <summary>Goes back one track in this round; on the first track it stays there.</summary>
        public int Previous()
        {
            if (position > 0) position--;
            return Current;
        }

        /// <summary>Fisher-Yates shuffle of 0..Count-1.</summary>
        int[] Shuffled()
        {
            var result = new int[Count];
            for (var i = 0; i < Count; i++) result[i] = i;
            for (var i = Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (result[i], result[j]) = (result[j], result[i]);
            }
            return result;
        }
    }
}
