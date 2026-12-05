using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Finds the frame where a car's doors go from closed to open (the elevator ding). Keeps the doors of
    /// the previous frame in two reused arrays; cars come in increasing key, as CarFrameBuilder writes them.
    /// </summary>
    public sealed class CarDoorWatch
    {
        uint[] keys = new uint[16];
        bool[] open = new bool[16];
        uint[] nextKeys = new uint[16];
        bool[] nextOpen = new bool[16];
        int count;
        int epoch;
        bool hasPrevious;

        public bool Opened(RenderFrame frame)
        {
            var n = frame.CarCount;
            if (nextKeys.Length < n)
            {
                var size = Math.Max(n, nextKeys.Length * 2);
                nextKeys = new uint[size];
                nextOpen = new bool[size];
            }
            var cars = frame.Cars;
            for (var i = 0; i < n; i++)
            {
                nextKeys[i] = cars[i].carKey;
                nextOpen[i] = (cars[i].doorBits & (CarRecord.OpenAtTo | CarRecord.OpenAtFrom)) != 0;
            }

            var opened = false;
            if (hasPrevious && epoch == frame.TowerEpoch)
            {
                var p = 0;
                for (var i = 0; i < n; i++)
                {
                    while (p < count && keys[p] < nextKeys[i]) p++;
                    if (p < count && keys[p] == nextKeys[i] && !open[p] && nextOpen[i]) opened = true;
                }
            }

            (keys, nextKeys) = (nextKeys, keys);
            (open, nextOpen) = (nextOpen, open);
            count = n;
            epoch = frame.TowerEpoch;
            hasPrevious = true;
            return opened;
        }
    }
}
