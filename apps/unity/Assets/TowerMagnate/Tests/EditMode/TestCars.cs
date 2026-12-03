using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The car views of a whole tower, in the order of its shaft record.</summary>
    internal static class TestCars
    {
        public static List<CarView> Of(TowerState state)
        {
            var shafts = new List<Shaft>(state.Shafts.Values);
            var cars = new List<CarView>();
            CarViews.Collect(shafts, cars);
            return cars;
        }
    }
}
