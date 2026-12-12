using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The small trend line of a header card: the last samples of a value, oldest on the left, on
    /// their own scale, with a faint fill under the line. The line takes the element's color. The
    /// samples are kept in a ring, so adding one allocates nothing.
    /// </summary>
    public sealed class TrendLine : VisualElement
    {
        public const string UssClassName = "tm-trend";
        public const int Capacity = 24;
        const float FillAlpha = 0.15f;
        const float LineWidth = 1.5f;

        readonly double[] samples = new double[Capacity];
        int count;
        int next;

        public TrendLine()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Samples held now, at most Capacity (tests).</summary>
        public int Count => count;

        /// <summary>Adds a sample; past Capacity the oldest goes.</summary>
        public void Add(double value)
        {
            samples[next] = value;
            next = (next + 1) % Capacity;
            if (count < Capacity) count++;
            MarkDirtyRepaint();
        }

        /// <summary>Forgets every sample (a new tower).</summary>
        public void Clear()
        {
            count = 0;
            next = 0;
            MarkDirtyRepaint();
        }

        double At(int index) => samples[(next - count + index + Capacity) % Capacity];

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (count < 2 || box.width <= 0f || box.height <= 0f) return;
            var min = double.MaxValue;
            var max = double.MinValue;
            for (var index = 0; index < count; index++)
            {
                var value = At(index);
                if (value < min) min = value;
                if (value > max) max = value;
            }
            var span = max - min;
            if (span <= 0) span = 1;
            Vector2 Point(int index)
            {
                var x = box.xMin + 1f + (box.width - 2f) * index / (count - 1);
                var y = box.yMax - 1f - (float)((At(index) - min) / span) * (box.height - 2f);
                return new Vector2(x, y);
            }

            var color = resolvedStyle.color;
            var painter = context.painter2D;
            painter.fillColor = new Color(color.r, color.g, color.b, color.a * FillAlpha);
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin + 1f, box.yMax));
            for (var index = 0; index < count; index++) painter.LineTo(Point(index));
            painter.LineTo(new Vector2(box.xMax - 1f, box.yMax));
            painter.ClosePath();
            painter.Fill();

            painter.strokeColor = color;
            painter.lineWidth = LineWidth;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(Point(0));
            for (var index = 1; index < count; index++) painter.LineTo(Point(index));
            painter.Stroke();
        }
    }
}
