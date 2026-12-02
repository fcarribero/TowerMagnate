using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine
{
    /// <summary>JavaScript Array.prototype.sort semantics.</summary>
    public static class JsArray
    {
        /// <summary>Stable sort: items that compare equal keep their input order.</summary>
        public static void StableSort<T>(List<T> list, Comparison<T> compare)
        {
            var count = list.Count;
            var items = new T[count];
            var order = new int[count];
            for (var i = 0; i < count; i++)
            {
                items[i] = list[i];
                order[i] = i;
            }
            Array.Sort(order, (a, b) =>
            {
                var result = compare(items[a], items[b]);
                return result != 0 ? result : a.CompareTo(b);
            });
            for (var i = 0; i < count; i++) list[i] = items[order[i]];
        }

        /// <summary>Default JS sort on strings: UTF-16 code unit order.</summary>
        public static void SortStrings(List<string> list) =>
            StableSort(list, string.CompareOrdinal);
    }
}
