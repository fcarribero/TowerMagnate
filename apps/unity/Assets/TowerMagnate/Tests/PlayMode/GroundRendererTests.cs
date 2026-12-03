using System;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    public sealed class GroundRendererTests
    {
        /// <summary>A layout with only level -1, whose cells are a new string each time, as every layout version builds them.</summary>
        static LayoutSnapshot Layout(int version, string basement)
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            rows[WorldMap.LevelIndex(-1)] = new StructureRow(new string(basement.ToCharArray()));
            return new LayoutSnapshot(
                version, rows, 1, new byte[0], Array.Empty<UnitVisual>(), Array.Empty<SiteVisual>(),
                Array.Empty<TransportVisual>(), Array.Empty<ShaftVisual>(), new HashSet<string>());
        }

        [Test]
        public void SameBasementRowInANewLayoutKeepsTheMesh()
        {
            var ground = GroundRenderer.Create();
            try
            {
                var basement = new string('.', 100) + new string('f', 40) + new string('.', 235);
                ground.Apply(Layout(1, basement));
                var built = ground.BuildCount;

                ground.Apply(Layout(2, basement));
                Assert.AreEqual(built, ground.BuildCount, "an equal row in a new string does not rebuild");

                ground.Apply(Layout(3, new string('.', 90) + new string('f', 50) + new string('.', 235)));
                Assert.AreEqual(built + 1, ground.BuildCount, "a changed row rebuilds");
            }
            finally
            {
                Object.DestroyImmediate(ground.gameObject);
            }
        }
    }
}
