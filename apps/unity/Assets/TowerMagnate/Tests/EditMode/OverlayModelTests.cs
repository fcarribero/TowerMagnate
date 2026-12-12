using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of overlayModel.test.ts: the overlays' keys and legends.</summary>
    public sealed class OverlayModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        [Test]
        public void ShiftWithTheKeys1To7PicksTheOverlaysInOrder()
        {
            var keys = new[] { UiKey.Digit1, UiKey.Digit2, UiKey.Digit3, UiKey.Digit4, UiKey.Digit5, UiKey.Numpad6, UiKey.Digit7 };
            var picked = keys.Select(key => OverlayModel.ForAction(ShortcutKeys.Map(key, true, false, false, false, false, false))).ToArray();
            CollectionAssert.AreEqual(
                new OverlayKind?[] { OverlayKind.Normal, OverlayKind.Evaluation, OverlayKind.Price, OverlayKind.Hotel, OverlayKind.Noise, OverlayKind.Dirt, OverlayKind.Stress },
                picked);
        }

        [Test]
        public void OtherActionsPickNoOverlay()
        {
            Assert.IsNull(OverlayModel.ForAction(UiAction.None));
            Assert.IsNull(OverlayModel.ForAction(UiAction.Speed1));
            Assert.IsNull(OverlayModel.ForAction(UiAction.ToolInspect));
            Assert.IsNull(OverlayModel.ForAction(ShortcutKeys.Map(UiKey.Digit1, false, false, false, false, false, false)), "1 alone is a speed");
            Assert.IsNull(OverlayModel.ForAction(ShortcutKeys.Map(UiKey.Digit6, false, false, false, false, false, false)));
        }

        [Test]
        public void HasNoLinesInNormal()
        {
            var legend = OverlayModel.Legend(OverlayKind.Normal, Strings);
            Assert.AreEqual("Normal", legend.Name);
            CollectionAssert.IsEmpty(legend.Entries);
        }

        [Test]
        public void ListsFourLabeledColorsForEachOtherOverlay()
        {
            foreach (var kind in new[] { OverlayKind.Evaluation, OverlayKind.Price, OverlayKind.Hotel })
            {
                var legend = OverlayModel.Legend(kind, Strings);
                Assert.AreEqual(4, legend.Entries.Count, kind.ToString());
                Assert.IsTrue(legend.Entries.All(entry => entry.Label.Length > 0 && !entry.Label.Contains(".")), kind + " labels come from the table");
            }
            CollectionAssert.AreEqual(new[] { "Buena", "Regular", "Mala", "Sin evaluar" }, OverlayModel.Legend(OverlayKind.Evaluation, Strings).Entries.Select(e => e.Label));
            CollectionAssert.AreEqual(new[] { "Alto", "Normal", "Bajo", "Mínimo" }, OverlayModel.Legend(OverlayKind.Price, Strings).Entries.Select(e => e.Label));
            CollectionAssert.AreEqual(new[] { "Limpia", "Ocupada", "Sucia", "Con plaga" }, OverlayModel.Legend(OverlayKind.Hotel, Strings).Entries.Select(e => e.Label));
        }

        [Test]
        public void ListsThreeLabeledHeatStepsForNoiseAndDirt()
        {
            foreach (var kind in new[] { OverlayKind.Noise, OverlayKind.Dirt })
            {
                var legend = OverlayModel.Legend(kind, Strings);
                CollectionAssert.AreEqual(new[] { "Mucho", "Medio", "Poco" }, legend.Entries.Select(e => e.Label), kind.ToString());
                CollectionAssert.AreEqual(new[] { "cloth-red", "lamp", "leaf" }, legend.Entries.Select(e => e.ColorName), kind.ToString());
            }
            Assert.AreEqual("Ruido", OverlayModel.Legend(OverlayKind.Noise, Strings).Name);
            Assert.AreEqual("Suciedad", OverlayModel.Legend(OverlayKind.Dirt, Strings).Name);
        }

        [Test]
        public void StressListsTheSilhouetteRampFromRedToBlack()
        {
            var legend = OverlayModel.Legend(OverlayKind.Stress, Strings);
            Assert.AreEqual("Estrés", legend.Name);
            CollectionAssert.AreEqual(new[] { "Mucho", "Medio", "Poco" }, legend.Entries.Select(entry => entry.Label).ToArray());
            CollectionAssert.AreEqual(new[] { "#d81e2a", "#6c0f15", "#000000" }, legend.Entries.Select(entry => entry.Hex).ToArray());
        }

        [Test]
        public void MatchesTheSection7Colors()
        {
            CollectionAssert.AreEqual(new[] { "sky-deep", "lamp", "cloth-red", "gray" }, OverlayModel.Legend(OverlayKind.Evaluation, Strings).Entries.Select(e => e.ColorName));
            CollectionAssert.AreEqual(new[] { "cloth-red", "leaf", "sky-deep", "lamp" }, OverlayModel.Legend(OverlayKind.Price, Strings).Entries.Select(e => e.ColorName));
            CollectionAssert.AreEqual(new[] { "leaf", "sky-deep", "dusk", "cloth-red" }, OverlayModel.Legend(OverlayKind.Hotel, Strings).Entries.Select(e => e.ColorName));
            CollectionAssert.AreEqual(new[] { "#3d6fb6", "#f2d36b", "#b0353a", "#7b7a86" }, OverlayModel.Legend(OverlayKind.Evaluation, Strings).Entries.Select(e => e.Hex));
            CollectionAssert.AreEqual(new[] { "#4f8a3e", "#3d6fb6", "#e0875a", "#b0353a" }, OverlayModel.Legend(OverlayKind.Hotel, Strings).Entries.Select(e => e.Hex));
        }

        [Test]
        public void ShotIdsParseInTheSelectorOrder()
        {
            CollectionAssert.AreEqual(OverlayModel.Order, UiShotSpec.Overlays.Select(id => OverlayModel.Parse(id)!.Value));
            Assert.IsNull(OverlayModel.Parse("checker"));
        }
    }
}
