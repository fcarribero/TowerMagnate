using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Fills a render frame's car records and merges them with the last published frame by car key.
    /// Simulation thread. PeopleFrameBuilder calls it in the same fill as the people and copies the
    /// cars with the people, so the car and rider records always lerp over the same steps.
    /// </summary>
    public static class CarFrameBuilder
    {
        const int FirstCapacity = 64;

        /// <summary>
        /// One record per car into `back.Cars`, in increasing key, merged with `last`: a car of the
        /// last frame lerps from where it was drawn and takes its doors there as its "from" doors; a
        /// car new to the frame, or any car when `last` is null (after a Replace), snaps. Grows
        /// `back.Cars` by doubling only.
        /// </summary>
        public static void Fill(List<CarView> cars, RenderFrame back, RenderFrame? last)
        {
            var count = cars.Count;
            Ensure(back, count);
            var records = back.Cars;
            for (var index = 0; index < count; index++)
            {
                var car = cars[index];
                var y = WorldMap.FloorYOfIndex(car.Position);
                records[index] = new CarRecord
                {
                    x = car.X,
                    fromY = y,
                    toY = y,
                    shaftType = car.Type,
                    doorBits = car.DoorsOpen ? CarRecord.OpenAtTo : 0u,
                    load = (uint)car.Load,
                    carKey = car.Key,
                };
            }
            SortByKey(records, count);
            Merge(records, count, last);
            back.CarCount = count;
        }

        /// <summary>Copies the cars of `last` into `back`, for a publish that copies the last people fill.</summary>
        public static void Reuse(RenderFrame back, RenderFrame last)
        {
            var count = last.CarCount;
            Ensure(back, count);
            Array.Copy(last.Cars, back.Cars, count);
            back.CarCount = count;
        }

        /// <summary>Sets each car's from position and from doors against the last frame. Both lists are in increasing key.</summary>
        internal static void Merge(CarRecord[] cars, int count, RenderFrame? last)
        {
            var lastCars = last?.Cars;
            var lastCount = lastCars == null ? 0 : last!.CarCount;
            var j = 0;
            for (var index = 0; index < count; index++)
            {
                ref var car = ref cars[index];
                while (j < lastCount && lastCars![j].carKey < car.carKey) j++;
                if (j < lastCount && lastCars![j].carKey == car.carKey)
                {
                    car.fromY = lastCars[j].toY;
                    car.doorBits = (car.doorBits & CarRecord.OpenAtTo) | ((lastCars[j].doorBits & CarRecord.OpenAtTo) << 1);
                }
                else
                {
                    car.fromY = car.toY;
                    car.doorBits = (car.doorBits & CarRecord.OpenAtTo) * (CarRecord.OpenAtTo | CarRecord.OpenAtFrom);
                }
            }
        }

        /// <summary>The index of the car with `key` among the first `count` records, or -1.</summary>
        public static int IndexOf(CarRecord[]? cars, int count, uint key)
        {
            if (cars == null) return -1;
            int low = 0, high = count - 1;
            while (low <= high)
            {
                var middle = (low + high) >> 1;
                var at = cars[middle].carKey;
                if (at == key) return middle;
                if (at < key) low = middle + 1;
                else high = middle - 1;
            }
            return -1;
        }

        static void Ensure(RenderFrame back, int count)
        {
            if (back.Cars.Length >= count) return;
            var size = Math.Max(FirstCapacity, back.Cars.Length);
            while (size < count) size *= 2;
            back.Cars = new CarRecord[size];
        }

        /// <summary>An insertion sort: the shaft record is nearly always in id order already, so this is one pass.</summary>
        static void SortByKey(CarRecord[] cars, int count)
        {
            for (var index = 1; index < count; index++)
            {
                var car = cars[index];
                var at = index - 1;
                while (at >= 0 && cars[at].carKey > car.carKey)
                {
                    cars[at + 1] = cars[at];
                    at--;
                }
                cars[at + 1] = car;
            }
        }
    }
}
