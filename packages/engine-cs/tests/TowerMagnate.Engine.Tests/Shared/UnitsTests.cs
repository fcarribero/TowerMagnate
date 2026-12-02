using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class UnitsTests
    {
        [Fact(DisplayName = "map to the elevator units of the catalog")]
        public void ShaftTypesMapToElevatorUnits()
        {
            foreach (var shaftType in Units.ShaftTypes)
            {
                var type = Units.ShaftUnitTypes[shaftType];
                Assert.Equal("shaft", Balance.UnitCatalog[type].Height.Kind);
            }
        }
    }
}
