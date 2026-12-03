using System.Collections;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>Shadowed, StripeFill and ObraIcon read their sizes and colors from the theme.</summary>
    public sealed class DrawnElementsTests
    {
        UiTestPanel? panel;

        [SetUp]
        public void SetUp() => panel = new UiTestPanel();

        [TearDown]
        public void TearDown()
        {
            panel?.Dispose();
            panel = null;
        }

        [UnityTest]
        public IEnumerator ShadowedReadsItsTokenAndLifts()
        {
            var shadowed = new Shadowed { ShadowToken = "--shadow-window" };
            shadowed.Face.style.width = 40;
            shadowed.Face.style.height = 20;
            panel!.Root.Add(shadowed);
            yield return null;
            yield return null;
            Assert.AreEqual(5f, shadowed.ShadowSize, "--shadow-window of tokens.uss");
            Assert.AreEqual(5f, shadowed.Shadow.resolvedStyle.left);
            Assert.AreEqual(5f, shadowed.Shadow.resolvedStyle.top);
            Assert.AreEqual(40f, shadowed.Shadow.resolvedStyle.width);
            Assert.AreEqual(20f, shadowed.Shadow.resolvedStyle.height);

            shadowed.ShadowToken = "--shadow-dialog";
            yield return null;
            yield return null;
            Assert.AreEqual(8f, shadowed.ShadowSize);
            shadowed.ShadowToken = "--shadow-control";
            yield return null;
            yield return null;
            Assert.AreEqual(2f, shadowed.ShadowSize);

            shadowed.AddToClassList("tm-lift");
            shadowed.AddToClassList("tm-lifted");
            yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
            var translate = shadowed.Face.resolvedStyle.translate;
            Assert.AreEqual(-2f, translate.x, "--motion-hover-offset");
            Assert.AreEqual(-2f, translate.y);
            var duration = shadowed.Face.resolvedStyle.transitionDuration.First();
            Assert.AreEqual(0.08f, duration.value, 1e-4f, "--motion-hover");
        }

        [UnityTest]
        public IEnumerator StripeFillTakesItsColorsFromTheTheme()
        {
            var hazard = new StripeFill { StripeWidth = 6 };
            hazard.AddToClassList("tm-stripe--hazard");
            var locked = new StripeFill { StripeWidth = 4 };
            locked.AddToClassList("tm-stripe--lock");
            panel!.Root.Add(hazard);
            panel.Root.Add(locked);
            yield return null;
            yield return null;
            Assert.AreEqual((Color)new Color32(0xff, 0xd4, 0x00, 0xff), hazard.StripeColor);
            Assert.AreEqual((Color)new Color32(0x11, 0x11, 0x11, 0xff), hazard.GapColor);
            Assert.AreEqual((Color)new Color32(0xff, 0xfa, 0xf0, 0xff), locked.StripeColor);
            Assert.AreEqual((Color)new Color32(0xe6, 0xe1, 0xd4, 0xff), locked.GapColor);
        }

        [UnityTest]
        public IEnumerator ObraIconDrawsEveryIcon()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            panel!.Root.Add(row);
            foreach (var name in IconPaths.Names)
            {
                var icon = new ObraIcon { Icon = name };
                icon.style.width = 24;
                icon.style.height = 24;
                row.Add(icon);
            }
            Assert.AreEqual(IconPaths.All.Count, row.childCount);
            Assert.Greater(row.childCount, 40);
            yield return null;
            yield return null;
            LogAssert.NoUnexpectedReceived();
            Assert.Throws<System.ArgumentException>(() => new ObraIcon { Icon = "no-such-icon" });
        }
    }
}
