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

            Assert.Throws<System.ArgumentException>(() => shadowed.ShadowToken = "--shadow-block", "only the copied tokens are accepted");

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

        const float IconLeft = 16f;
        const float IconTop = 16f;
        const float IconScale = 4f;

        /// <summary>
        /// An icon at its game size, 24 UI pixels, on a panel at scale 4 (as on a large screen,
        /// so the stroke is tessellated in the same UI units as in the game), at UI (4, 4) of a
        /// 160 x 160 transparent texture, with a probe box at the top left.
        /// </summary>
        static (UiTestPanel Panel, ObraIcon Icon) RenderedIcon(string name)
        {
            var rendered = new UiTestPanel(160, 160, IconScale);
            var probe = new VisualElement();
            probe.style.position = Position.Absolute;
            probe.style.left = 0;
            probe.style.top = 0;
            probe.style.width = 2;
            probe.style.height = 2;
            probe.style.backgroundColor = Color.white;
            rendered.Root.Add(probe);
            var icon = new ObraIcon { Icon = name };
            icon.style.position = Position.Absolute;
            icon.style.left = IconLeft / IconScale;
            icon.style.top = IconTop / IconScale;
            icon.style.width = 24;
            icon.style.height = 24;
            rendered.Root.Add(icon);
            return (rendered, icon);
        }

        static Color Grid(UiTestPanel.Pixels pixels, float x, float y) => pixels.At(IconLeft + x * IconScale, IconTop + y * IconScale);

        static void AssertOrientation(UiTestPanel.Pixels pixels)
        {
            Assert.Greater(pixels.At(2, 2).a, 0.9f, "the probe box is at the top left of the read pixels");
            Assert.Less(pixels.At(2, 150).a, 0.1f, "nothing at the bottom left");
        }

        [UnityTest]
        public IEnumerator RoundedRectCornersStayOpen()
        {
            var (rendered, _) = RenderedIcon("lock");
            try
            {
                yield return null;
                yield return null;
                yield return null;
                var pixels = rendered.Read("lock");
                AssertOrientation(pixels);
                // The lock's body is rect x 5 to 19, y 11 to 21, rx 1; the stroke reaches 0.9 to each side.
                Assert.Greater(Grid(pixels, 12, 11).a, 0.9f, "top edge drawn");
                Assert.Greater(Grid(pixels, 5, 16).a, 0.9f, "left edge drawn");
                Assert.Less(Grid(pixels, 12, 16).a, 0.1f, "inside open");
                foreach (var (x, y) in new[] { (6.4f, 12.4f), (17.6f, 12.4f), (6.4f, 19.6f), (17.6f, 19.6f) })
                {
                    Assert.Less(Grid(pixels, x, y).a, 0.1f, "inner corner at (" + x + ", " + y + ") is open");
                }
                foreach (var (x, y) in new[] { (4.2f, 10.2f), (19.8f, 10.2f), (4.2f, 21.8f), (19.8f, 21.8f), (10f, 9.7f), (3.6f, 16f), (20.4f, 16f), (12f, 22.4f) })
                {
                    Assert.Less(Grid(pixels, x, y).a, 0.1f, "outside the stroke at (" + x + ", " + y + ") is empty");
                }
            }
            finally
            {
                rendered.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator ClosedCurveTipsHaveNoDots()
        {
            var (rendered, _) = RenderedIcon("eye");
            try
            {
                yield return null;
                yield return null;
                yield return null;
                var pixels = rendered.Read("eye");
                AssertOrientation(pixels);
                Assert.Greater(Grid(pixels, 2.5f, 12f).a, 0.9f, "the left tip is drawn");
                Assert.Greater(Grid(pixels, 21.5f, 12f).a, 0.9f, "the right tip is drawn");
                // The middle of the first curve (2,12) (2,12) (6,5) (12,5) is (4.75, 8.5): the shape is kept.
                Assert.Greater(Grid(pixels, 4.75f, 8.5f).a, 0.9f, "on the first curve");
                Assert.Greater(Grid(pixels, 19.25f, 15.5f).a, 0.9f, "on the third curve");
                // The round cap reaches x 1.1 and 22.9; nothing lies beyond.
                for (var y = 10.5f; y <= 13.5f; y += 0.25f)
                {
                    for (var x = 0f; x <= 0.7f; x += 0.25f)
                    {
                        Assert.Less(Grid(pixels, x, y).a, 0.1f, "left of the left tip at (" + x + ", " + y + ")");
                        Assert.Less(Grid(pixels, 24f - x, y).a, 0.1f, "right of the right tip at (" + (24f - x) + ", " + y + ")");
                    }
                }
            }
            finally
            {
                rendered.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator IconRepaintsWhenItsColorChanges()
        {
            var rendered = new UiTestPanel(160, 160);
            try
            {
                // .tm-gallery__icon-tile > .tm-gallery__icon--selected is yellow; .tm-icon alone is ink.
                var tile = new VisualElement();
                tile.AddToClassList("tm-gallery__icon-tile");
                tile.style.position = Position.Absolute;
                tile.style.left = 0;
                tile.style.top = 0;
                tile.style.paddingLeft = 0;
                tile.style.paddingTop = 0;
                tile.style.backgroundColor = Color.clear;
                var icon = new ObraIcon { Icon = "lupa" };
                icon.style.width = 96;
                icon.style.height = 96;
                tile.Add(icon);
                rendered.Root.Add(tile);
                yield return null;
                yield return null;
                // lupa's circle: center (10, 10), r 6, so its top is at (10, 4).
                var ink = rendered.Read().At(40, 16);
                Assert.Greater(ink.a, 0.9f);
                Assert.Less(ink.r, 0.2f, "ink first");

                icon.AddToClassList("tm-gallery__icon--selected");
                yield return null;
                yield return null;
                yield return null;
                var yellow = rendered.Read().At(40, 16);
                Assert.Greater(yellow.r, 0.8f, "yellow after the class change: " + yellow);
                Assert.Greater(yellow.g, 0.6f, "yellow after the class change: " + yellow);
                Assert.Less(yellow.b, 0.3f, "yellow after the class change: " + yellow);
            }
            finally
            {
                rendered.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator DropdownListUsesTheKitLook()
        {
            var field = new DropdownField(new System.Collections.Generic.List<string> { "a", "b", "c" }, 0);
            field.AddToClassList("tm-dropdown");
            field.style.width = 120;
            panel!.Root.Add(field);
            yield return null;
            yield return null;
            var menu = new GenericDropdownMenu();
            menu.AddItem("a", true, () => { });
            menu.AddItem("b", false, () => { });
            menu.AddItem("c", false, () => { });
            menu.DropDown(field.worldBound, field, DropdownMenuSizeMode.Fixed);
            yield return null;
            yield return null;
            var root = field.panel.visualTree;
            // While the list is open the field is :active; it keeps its white face and ink border.
            var input = field.Q(className: "unity-base-popup-field__input");
            Assert.AreEqual(Color.white, input.resolvedStyle.backgroundColor, "--obra-field while open");
            Assert.AreEqual((Color)new Color32(0x11, 0x11, 0x11, 0xff), input.resolvedStyle.borderTopColor, "ink border while open");
            var items = root.Query(className: "unity-base-dropdown__item").ToList();
            Assert.AreEqual(3, items.Count, "the menu is open");
            foreach (var item in items) Assert.AreEqual(14f, item.resolvedStyle.height, 0.01f, "rows are 14 tall");
            var inner = root.Q(className: "unity-base-dropdown__container-inner");
            Assert.IsNotNull(inner);
            Assert.AreEqual((Color)new Color32(0xff, 0xfa, 0xf0, 0xff), inner!.resolvedStyle.backgroundColor, "paper list");
            Assert.AreEqual((Color)new Color32(0x11, 0x11, 0x11, 0xff), inner.resolvedStyle.borderTopColor, "ink frame");
            Assert.AreEqual(2f, inner.resolvedStyle.borderTopWidth, "--border-window");
            var label = items[1].Q<Label>();
            Assert.IsNotNull(label);
            Assert.AreEqual("SpaceGrotesk700", label!.resolvedStyle.unityFontDefinition.fontAsset.name);
            Assert.AreEqual(9f, label.resolvedStyle.fontSize, "--text-body-strong");

            items[1].AddToClassList(ControlsUss.DropdownActiveItem);
            yield return null;
            Assert.AreEqual((Color)new Color32(0xff, 0xd4, 0x00, 0xff), items[1].resolvedStyle.backgroundColor, "the active row is yellow");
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
