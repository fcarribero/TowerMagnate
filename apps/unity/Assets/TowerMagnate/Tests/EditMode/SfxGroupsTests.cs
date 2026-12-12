using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SfxGroupsTests
    {
        [Test]
        public void AGroupSoundsOnceAtItsFirstAcceptedCommand()
        {
            var groups = new SfxGroups();
            var refused = new BuildUnitCommand();
            var first = new BuildUnitCommand();
            var second = new BuildUnitCommand();
            groups.Join(refused, "a");
            groups.Join(first, "a");
            groups.Join(second, "a");
            Assert.IsNull(groups.Admit(refused, null), "a refusal has no sound and does not use up the group's");
            Assert.AreEqual(SfxTriggers.BuildPlace, groups.Admit(first, SfxTriggers.BuildPlace));
            Assert.IsNull(groups.Admit(second, SfxTriggers.BuildPlace));
        }

        [Test]
        public void CommandsOutsideAGroupAndOtherGroupsSoundAsUsual()
        {
            var groups = new SfxGroups();
            var a = new BuildUnitCommand();
            var b = new BuildUnitCommand();
            groups.Join(a, "a");
            groups.Join(b, "b");
            Assert.AreEqual(SfxTriggers.BuildPlace, groups.Admit(new BuildUnitCommand(), SfxTriggers.BuildPlace));
            Assert.AreEqual(SfxTriggers.BuildPlace, groups.Admit(a, SfxTriggers.BuildPlace));
            Assert.AreEqual(SfxTriggers.BuildPlace, groups.Admit(b, SfxTriggers.BuildPlace));
        }
    }
}
