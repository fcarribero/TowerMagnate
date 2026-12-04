using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Where the floating amounts rise from: the top center of what a command builds or removes.</summary>
    public sealed class CommandAnchorTests
    {
        static CellRect Footprint(Command command, LayoutSnapshot? layout = null)
        {
            Assert.IsTrue(CommandAnchor.TryFootprint(command, layout, out var footprint), command.Type);
            return footprint;
        }

        [Test]
        public void BuildsReadTheCommand()
        {
            Assert.AreEqual(new CellRect(10, 3, 6, 1), Footprint(new BuildFloorCommand { Level = 3, X0 = 15, X1 = 10 }));
            Assert.AreEqual(new CellRect(4, 1, 3, 2), Footprint(new BuildLobbyCommand { Level = 1, X0 = 4, X1 = 6, Height = 2 }));
            var office = Footprint(new BuildUnitCommand { UnitType = "office", X = 20, Level = 5 });
            Assert.AreEqual((20, 5, BuildPlan.WidthOf("office"), BuildPlan.FloorsOf("office")), (office.X, office.Level, office.Width, office.Floors));
            Assert.AreEqual(new CellRect(30, -2, BuildPlan.ShaftWidth(0), 4), Footprint(new BuildShaftCommand { ShaftType = "standard", X = 30, Bottom = -2, Top = 2 }), "no level 0");
        }

        [Test]
        public void DemolitionsReadTheLayout()
        {
            var layout = new UiTestTower().Unit("u1", "office", 40, 2).Shaft("s1", "standard", 10, 1, 9).Layout();
            Assert.AreEqual(new CellRect(40, 2, BuildPlan.WidthOf("office"), BuildPlan.FloorsOf("office")),
                Footprint(new DemolishCommand { Target = new DemolishUnit { Id = "u1" } }, layout));
            Assert.AreEqual(new CellRect(10, 1, BuildPlan.ShaftWidth(0), 9), Footprint(new DemolishCommand { Target = new DemolishShaft { Id = "s1" } }, layout));
            Assert.AreEqual(new CellRect(10, 1, BuildPlan.ShaftWidth(0), 12), Footprint(new ResizeShaftCommand { ShaftId = "s1", Bottom = 1, Top = 12 }, layout));
            Assert.AreEqual(new CellRect(5, 7, 4, 1), Footprint(new DemolishCommand { Target = new DemolishFloor { Level = 7, X0 = 8, X1 = 5 } }));
            Assert.IsFalse(CommandAnchor.TryFootprint(new DemolishCommand { Target = new DemolishUnit { Id = "gone" } }, layout, out _));
            Assert.IsFalse(CommandAnchor.TryFootprint(new TakeLoanCommand { Amount = 1 }, layout, out _));
        }

        [Test]
        public void TheAnchorIsTheTopCenter()
        {
            var anchor = CommandAnchor.TopCenter(new CellRect(10, 1, 4, 2));
            Assert.AreEqual(12f, anchor.X, 1e-5f);
            Assert.AreEqual(WorldMap.FloorY(3), anchor.Y, 1e-5f, "the top of level 2 is the floor of level 3");
        }
    }
}
