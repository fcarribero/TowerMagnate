using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Ui;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>DigitText: one pooled label per character, written only when the character changes.</summary>
    public sealed class DigitTextTests
    {
        const int Frames = 300;

        UiTestPanel? panel;
        object? kept;

        [SetUp]
        public void SetUp() => panel = new UiTestPanel();

        [TearDown]
        public void TearDown()
        {
            panel?.Dispose();
            panel = null;
        }

        [UnityTest]
        public IEnumerator WritesOnlyChangedCharacters()
        {
            var digits = new DigitText();
            panel!.Root.Add(digits);
            digits.SetMoney(1234567, false);
            yield return null;
            Assert.AreEqual("$1.234.567", digits.Text);
            Assert.AreEqual(10, digits.Writes, "the first value writes each character");

            digits.Writes = 0;
            digits.SetMoney(1234568, false);
            Assert.AreEqual("$1.234.568", digits.Text);
            Assert.AreEqual(1, digits.Writes);

            digits.Writes = 0;
            digits.SetMoney(1234568, false);
            Assert.AreEqual(0, digits.Writes, "the same value writes nothing");

            digits.SetMoney(-5, false);
            Assert.AreEqual("-$5", digits.Text);
            digits.SetMoney(0, true);
            Assert.AreEqual("∞", digits.Text);
            digits.SetCount(2345);
            Assert.AreEqual("2.345", digits.Text);
            digits.SetTime(0);
            Assert.AreEqual("00:00", digits.Text);
            digits.SetTemperature(-3);
            Assert.AreEqual("-3°", digits.Text);
            digits.SetInt(42);
            Assert.AreEqual("42", digits.Text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SteadyWritesAllocateNothing()
        {
            var digits = new DigitText();
            panel!.Root.Add(digits);
            var values = new double[Frames];
            for (var index = 0; index < Frames; index++) values[index] = 1_000_000 + index * 7919.0;
            for (var index = 0; index < 5; index++)
            {
                digits.SetMoney(values[index], false);
                yield return null;
            }

            var recorder = Recorder.Get("GC.Alloc");
            Assert.IsTrue(recorder.isValid, "the GC.Alloc recorder exists");
            recorder.FilterToCurrentThread();

            // The recorder sees an allocation inside an enabled span.
            recorder.enabled = true;
            kept = new object[8];
            recorder.enabled = false;
            yield return null;
            Assert.Greater(recorder.sampleBlockCount, 0, "a known allocation is counted");

            var samples = 0;
            digits.Writes = 0;
            for (var frame = 0; frame < Frames; frame++)
            {
                recorder.enabled = true;
                digits.SetMoney(values[frame], false);
                recorder.enabled = false;
                yield return null;
                samples += recorder.sampleBlockCount;
            }
            Assert.AreEqual(0, samples, "GC.Alloc samples inside SetMoney over " + Frames + " frames");
            Assert.GreaterOrEqual(digits.Writes, Frames, "every frame wrote at least one character");
            Assert.IsNotNull(kept);
        }
    }
}
