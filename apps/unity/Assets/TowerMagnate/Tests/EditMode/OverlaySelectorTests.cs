using System;
using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The overlay selector's request bookkeeping against frames made by hand (no host thread runs).</summary>
    public sealed class OverlaySelectorTests
    {
        static LayoutSnapshot Layout(int version, OverlayKind overlay) => new LayoutSnapshot(
            version,
            new StructureRow?[LayoutSnapshot.LevelCount],
            0,
            new byte[LayoutSnapshot.LevelCount],
            Array.Empty<UnitVisual>(),
            Array.Empty<SiteVisual>(),
            Array.Empty<TransportVisual>(),
            Array.Empty<ShaftVisual>(),
            new HashSet<string>(),
            overlay);

        static RenderFrame Frame(int epoch, int version, OverlayKind overlay) => new RenderFrame
        {
            Phase = HostPhase.Running,
            TowerEpoch = epoch,
            Layout = Layout(version, overlay),
            LayoutVersion = version,
        };

        [Test]
        public void APendingOverlayIsDroppedWhenTheTowerChanges()
        {
            using var host = new SimHost(new SimHostOptions { Ticks = new FakeTicks(), Log = new TestLog(), InitialSpeed = 0 });
            var root = new VisualElement();
            var current = Frame(3, 10, OverlayKind.Normal);
            var selector = new OverlaySelectorPresenter(new VisualElement(), StringTableTests.Table, () => host, () => current, new TooltipPresenter(root));

            selector.Select(OverlayKind.Hotel);
            Assert.AreEqual(OverlayKind.Hotel, selector.Current);
            Assert.IsFalse(selector.Settled, "the host has not built Hotel yet");

            // A layout of the same tower without the request yet keeps the button on Hotel.
            current = Frame(3, 11, OverlayKind.Normal);
            selector.Refresh(current);
            Assert.AreEqual(OverlayKind.Hotel, selector.Current);
            Assert.IsFalse(selector.Settled);

            // Another tower (a new game) never builds the request: the selector follows its layout again.
            current = Frame(4, 1, OverlayKind.Normal);
            Assert.IsTrue(selector.Settled, "a request to a gone tower does not hold a shot");
            selector.Refresh(current);
            Assert.AreEqual(OverlayKind.Normal, selector.Current);
            Assert.IsTrue(selector.Settled);

            current = Frame(4, 2, OverlayKind.Price);
            selector.Refresh(current);
            Assert.AreEqual(OverlayKind.Price, selector.Current, "later layouts are followed");
        }
    }
}
