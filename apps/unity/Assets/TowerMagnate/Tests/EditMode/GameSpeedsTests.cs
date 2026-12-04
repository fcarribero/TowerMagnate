using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of the web's gameSpeed.test.ts (speedForKeyCode); the speed's storage is ClientSettingsTests.</summary>
    public sealed class GameSpeedsTests
    {
        [Test]
        public void TheDigitKeysOneToFivePickTheGameSpeeds()
        {
            UiKey[] digits = { UiKey.Digit1, UiKey.Digit2, UiKey.Digit3, UiKey.Digit4, UiKey.Digit5 };
            var multipliers = new int[digits.Length];
            for (var index = 0; index < digits.Length; index++)
            {
                var speed = GameSpeeds.ForKey(digits[index]);
                Assert.IsTrue(speed.HasValue, digits[index].ToString());
                multipliers[index] = GameSpeeds.Multipliers[speed!.Value];
            }
            CollectionAssert.AreEqual(new[] { 1, 2, 5, 10, 20 }, multipliers);
            Assert.AreEqual(5, GameSpeeds.ForKey(UiKey.Numpad5));
            Assert.AreEqual(1, GameSpeeds.ForKey(UiKey.Numpad1));
        }

        [Test]
        public void EveryOtherKeyPicksNoSpeed()
        {
            Assert.IsNull(GameSpeeds.ForKey(UiKey.Digit6));
            Assert.IsNull(GameSpeeds.ForKey(UiKey.Numpad6));
            Assert.IsNull(GameSpeeds.ForKey(UiKey.L));
            Assert.IsNull(GameSpeeds.ForKey(UiKey.Space));
        }

        [Test]
        public void MultipliersAreTheClocks()
        {
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 5, 10, 20 }, GameSpeeds.Multipliers);
            CollectionAssert.AreEqual(GameClock.Multipliers, GameSpeeds.Multipliers);
        }
    }
}
