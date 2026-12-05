using NUnit.Framework;
using TowerMagnate.Client.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// SpectrumBars.Levels, the port of MusicWindow.tsx spectrumBars with the analyser's smoothing
    /// (0.7) and decibel range (-95 to -20): silence draws nothing, a loud spectrum fills the bars
    /// up to the treble tilt, and each call keeps 70 percent of the last magnitude.
    /// </summary>
    public sealed class SpectrumBarsTests
    {
        static float Tilt(int bar) => 0.75f + 0.9f * bar / SpectrumBars.BarCount;

        [Test]
        public void SilenceGivesZeroBars()
        {
            var bins = new float[SpectrumBars.BinCount];
            var smoothed = new float[SpectrumBars.BinCount];
            var levels = new float[SpectrumBars.BarCount];
            for (var bar = 0; bar < levels.Length; bar++) levels[bar] = 0.5f;
            SpectrumBars.Levels(bins, smoothed, levels);
            CollectionAssert.AreEqual(new float[SpectrumBars.BarCount], levels);
        }

        [Test]
        public void FullScaleGivesFullBars()
        {
            var bins = new float[SpectrumBars.BinCount];
            for (var bin = 0; bin < bins.Length; bin++) bins[bin] = 1f;
            var smoothed = new float[SpectrumBars.BinCount];
            var levels = new float[SpectrumBars.BarCount];
            SpectrumBars.Levels(bins, smoothed, levels);
            for (var bar = 0; bar < levels.Length; bar++)
            {
                // Above -20 dB every bin is at the top; the web's tilt holds the bass bars under it.
                Assert.AreEqual(System.Math.Min(1f, Tilt(bar)), levels[bar], 1e-5f, "bar " + bar);
            }
            Assert.AreEqual(0.75f, levels[0], 1e-5f, "the first bar is tilted down to three quarters");
            Assert.AreEqual(1f, levels[SpectrumBars.BarCount - 1], 1e-5f, "the treble is full");
        }

        [Test]
        public void SmoothingKeepsSeventyPercent()
        {
            var bins = new float[SpectrumBars.BinCount];
            var smoothed = new float[SpectrumBars.BinCount];
            var levels = new float[SpectrumBars.BarCount];
            bins[10] = 0.1f;
            SpectrumBars.Levels(bins, smoothed, levels);
            Assert.AreEqual(0.03f, smoothed[10], 1e-6f, "the first call keeps 30 percent of the new magnitude");
            bins[10] = 0f;
            SpectrumBars.Levels(bins, smoothed, levels);
            Assert.AreEqual(0.021f, smoothed[10], 1e-6f, "silence keeps 70 percent of the last one");
            // 20 log10(0.021) = -33.6 dB, (95 - 33.6) / 75 of the height, in the bar that holds bin 10.
            var expected = (20f * (float)System.Math.Log10(0.021) + 95f) / 75f;
            var found = false;
            for (var bar = 0; bar < levels.Length; bar++)
            {
                if (levels[bar] == 0f) continue;
                Assert.IsFalse(found, "one bar holds bin 10");
                found = true;
                Assert.AreEqual(System.Math.Min(1f, expected * Tilt(bar)), levels[bar], 1e-4f);
            }
            Assert.IsTrue(found, "the smoothed bin still shows");
        }
    }
}
