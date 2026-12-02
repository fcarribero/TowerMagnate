using System.Collections.Generic;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    public class JsArrayTests
    {
        [Fact(DisplayName = "StableSort keeps input order for equal keys")]
        public void StableSortKeepsTies()
        {
            var list = new List<(int Key, int Order)>();
            for (var i = 0; i < 1000; i++) list.Add((i % 7, i));
            JsArray.StableSort(list, (a, b) => a.Key.CompareTo(b.Key));
            for (var i = 1; i < list.Count; i++)
            {
                Assert.True(list[i - 1].Key <= list[i].Key);
                if (list[i - 1].Key == list[i].Key) Assert.True(list[i - 1].Order < list[i].Order);
            }
        }

        [Fact(DisplayName = "SortStrings sorts by UTF-16 code unit")]
        public void SortStringsOrdinal()
        {
            var list = new List<string> { "b", "B", "a", "é", "Z" };
            JsArray.SortStrings(list);
            Assert.Equal(new[] { "B", "Z", "a", "b", "é" }, list);
        }
    }
}
