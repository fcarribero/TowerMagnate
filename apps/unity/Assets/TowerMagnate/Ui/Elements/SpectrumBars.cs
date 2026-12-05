using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The spectrum of the Música window (the web's Spectrum in MusicWindow.tsx): 24 bars of 4 with
    /// a gap of 1, 32 high, drawn in cells of 2 (1 lit, 1 dark) like an LCD, green at the bottom
    /// through yellow at 0.6 to red at the top, each with a 1 pixel peak cap that falls slower than
    /// the bar. As the web's canvas, the 119 wide drawing is stretched to the element's width.
    /// Advance reads the music's spectrum into buffers made once; it repaints only while the music
    /// plays and while the bars still fall after a stop. Colors come from <c>--music-low</c>,
    /// <c>--music-mid</c>, <c>--music-high</c> and <c>--music-peak</c>, copied onto the element's
    /// class as <c>--spectrum-*</c> (customStyle does not see :root variables).
    /// </summary>
    public sealed class SpectrumBars : VisualElement
    {
        public const string UssClassName = "tm-spectrum";

        public const int BinCount = 256;
        public const int BarCount = 24;
        public const int BarWidth = 4;
        public const int BarGap = 1;
        public const int DrawWidth = BarCount * (BarWidth + BarGap) - BarGap;
        public const int DrawHeight = 32;
        const int Cell = 2;
        /// <summary>Pixels a bar and a peak fall per 60th of a second, as the web's per animation frame.</summary>
        const float BarFall = 2.5f;
        const float PeakFall = 0.6f;
        /// <summary>The web analyser's smoothingTimeConstant, minDecibels and maxDecibels.</summary>
        const float Smoothing = 0.7f;
        const float MinDecibels = -95f;
        const float MaxDecibels = -20f;
        const float MidStop = 0.6f;

        static readonly CustomStyleProperty<Color> LowProperty = new CustomStyleProperty<Color>("--spectrum-low");
        static readonly CustomStyleProperty<Color> MidProperty = new CustomStyleProperty<Color>("--spectrum-mid");
        static readonly CustomStyleProperty<Color> HighProperty = new CustomStyleProperty<Color>("--spectrum-high");
        static readonly CustomStyleProperty<Color> PeakProperty = new CustomStyleProperty<Color>("--spectrum-peak");

        /// <summary>The first and the end bin of each bar, on the web's rough log scale over the lower 45 percent of the bins.</summary>
        static readonly int[] BarFrom = new int[BarCount];
        static readonly int[] BarTo = new int[BarCount];

        readonly float[] bins = new float[BinCount];
        readonly float[] smoothed = new float[BinCount];
        readonly float[] levels = new float[BarCount];
        readonly float[] shown = new float[BarCount];
        readonly float[] peaks = new float[BarCount];
        Color low = new Color32(0x2f, 0xbf, 0x4a, 0xff);
        Color mid = new Color32(0xd8, 0xe8, 0x3a, 0xff);
        Color high = new Color32(0xff, 0x4b, 0x2b, 0xff);
        Color peakColor = new Color32(0xc8, 0xff, 0xd2, 0xff);
        bool falling;

        static SpectrumBars()
        {
            var usable = Math.Max(2, (int)Math.Floor(BinCount * 0.45));
            for (var bar = 0; bar < BarCount; bar++)
            {
                var from = (int)Math.Floor(Math.Pow(usable, (double)bar / BarCount));
                BarFrom[bar] = from;
                BarTo[bar] = Math.Max(from + 1, (int)Math.Floor(Math.Pow(usable, (double)(bar + 1) / BarCount)));
            }
        }

        public SpectrumBars()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        /// <summary>Times Advance asked for a repaint (tests).</summary>
        internal int Repaints { get; private set; }

        /// <summary>The bar heights drawn now, in pixels of the 32 high drawing (tests).</summary>
        internal float ShownHeight(int bar) => shown[bar];

        /// <summary>
        /// Bar levels from 0 to 1 from 256 spectrum magnitudes, as the web's analyser and
        /// spectrumBars: each magnitude is smoothed (70 percent of the last one), turned into
        /// decibels and mapped from -95..-20 dB to 0..1; each bar takes its loudest bin, tilted up
        /// toward the treble (0.75 at the first bar), and stops at 1.
        /// </summary>
        public static void Levels(float[] bins256, float[] smoothed256, float[] levels24)
        {
            if (bins256 == null || bins256.Length < BinCount) throw new ArgumentException("needs " + BinCount + " bins", nameof(bins256));
            if (smoothed256 == null || smoothed256.Length < BinCount) throw new ArgumentException("needs " + BinCount + " bins", nameof(smoothed256));
            if (levels24 == null || levels24.Length < BarCount) throw new ArgumentException("needs " + BarCount + " bars", nameof(levels24));
            for (var bin = 0; bin < BinCount; bin++)
            {
                smoothed256[bin] = Smoothing * smoothed256[bin] + (1f - Smoothing) * Math.Abs(bins256[bin]);
            }
            for (var bar = 0; bar < BarCount; bar++)
            {
                var peak = 0f;
                for (var bin = BarFrom[bar]; bin < BarTo[bar] && bin < BinCount; bin++) peak = Math.Max(peak, Scaled(smoothed256[bin]));
                var tilt = 0.75f + 0.9f * bar / BarCount;
                levels24[bar] = Math.Min(1f, peak * tilt);
            }
        }

        /// <summary>A magnitude on the analyser's byte scale, as 0..1.</summary>
        static float Scaled(float magnitude)
        {
            if (magnitude <= 0f) return 0f;
            var decibels = 20f * (float)Math.Log10(magnitude);
            return Mathf.Clamp01((decibels - MinDecibels) / (MaxDecibels - MinDecibels));
        }

        /// <summary>
        /// One animation step: the music's spectrum while it plays, else empty targets the bars fall
        /// to. Does nothing (no repaint) when the music is stopped and every bar is down.
        /// </summary>
        public void Advance(MusicPlayer music, float deltaSeconds)
        {
            if (music == null) throw new ArgumentNullException(nameof(music));
            var playing = music.SpectrumInto(bins);
            if (!playing && !falling) return;
            if (playing)
            {
                Levels(bins, smoothed, levels);
            }
            else
            {
                Array.Clear(smoothed, 0, BinCount);
                Array.Clear(levels, 0, BarCount);
            }
            var steps = Mathf.Clamp(deltaSeconds * 60f, 0f, 10f);
            var moving = false;
            for (var bar = 0; bar < BarCount; bar++)
            {
                var value = Math.Max(levels[bar] * DrawHeight, shown[bar] - BarFall * steps);
                var peak = Math.Max(value, peaks[bar] - PeakFall * steps);
                shown[bar] = Math.Max(0f, value);
                peaks[bar] = Math.Max(0f, peak);
                moving |= shown[bar] > 0f || peaks[bar] > 0f;
            }
            falling = moving;
            Repaints++;
            MarkDirtyRepaint();
        }

        void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            var style = evt.customStyle;
            if (style.TryGetValue(LowProperty, out var a)) low = a;
            if (style.TryGetValue(MidProperty, out var b)) mid = b;
            if (style.TryGetValue(HighProperty, out var c)) high = c;
            if (style.TryGetValue(PeakProperty, out var d)) peakColor = d;
            MarkDirtyRepaint();
        }

        /// <summary>The gradient at a height from the bottom, 0..1.</summary>
        Color GradientAt(float t)
        {
            if (t <= MidStop) return Color.Lerp(low, mid, t / MidStop);
            return Color.Lerp(mid, high, (t - MidStop) / (1f - MidStop));
        }

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (box.width <= 0f || box.height <= 0f) return;
            var cells = 0;
            for (var bar = 0; bar < BarCount; bar++) cells += Mathf.RoundToInt(shown[bar] / Cell) + 1;
            var mesh = context.Allocate(cells * 4, cells * 6);
            var scaleX = box.width / DrawWidth;
            var scaleY = box.height / DrawHeight;
            var vertex = 0;
            for (var bar = 0; bar < BarCount; bar++)
            {
                var x = bar * (BarWidth + BarGap);
                var count = Mathf.RoundToInt(shown[bar] / Cell);
                for (var cell = 0; cell < count; cell++)
                {
                    var y = DrawHeight - (cell + 1) * Cell;
                    var color = GradientAt((DrawHeight - y - 0.5f) / DrawHeight);
                    Quad(mesh, ref vertex, box, scaleX, scaleY, x, y, BarWidth, Cell - 1, color);
                }
                var peakY = DrawHeight - Math.Max(1, Mathf.RoundToInt(peaks[bar] / Cell)) * Cell;
                Quad(mesh, ref vertex, box, scaleX, scaleY, x, peakY, BarWidth, 1, peakColor);
            }
        }

        static void Quad(MeshWriteData mesh, ref int vertex, Rect box, float scaleX, float scaleY, float x, float y, float width, float height, Color color)
        {
            var left = box.xMin + x * scaleX;
            var right = box.xMin + (x + width) * scaleX;
            var top = box.yMin + y * scaleY;
            var bottom = box.yMin + (y + height) * scaleY;
            Color32 tint = color;
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, top, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, top, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(right, bottom, Vertex.nearZ), tint = tint });
            mesh.SetNextVertex(new Vertex { position = new Vector3(left, bottom, Vertex.nearZ), tint = tint });
            var first = (ushort)vertex;
            mesh.SetNextIndex(first);
            mesh.SetNextIndex((ushort)(first + 1));
            mesh.SetNextIndex((ushort)(first + 2));
            mesh.SetNextIndex(first);
            mesh.SetNextIndex((ushort)(first + 2));
            mesh.SetNextIndex((ushort)(first + 3));
            vertex += 4;
        }
    }
}
