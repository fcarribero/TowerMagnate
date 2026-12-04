using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The customers-per-hour chart of a venue (the web's VenueChartView): the whole day across the
    /// element, today's line in red and the 7-day average in blue on one vertical scale, the hours
    /// the venue is closed under a dark veil and an axis line at the bottom. Painted with Painter2D
    /// in chart units (VenueChart, 160 x 48) scaled to the content box, with 2 units of margin as the
    /// web's viewBox. Colors come from <c>--chart-today</c>, <c>--chart-average</c>,
    /// <c>--chart-veil</c> (drawn at 35 percent, as the web's fill-opacity) and <c>--chart-axis</c>.
    /// </summary>
    public sealed class Sparkline : VisualElement
    {
        public const string UssClassName = "tm-sparkline";

        /// <summary>The web's viewBox margin around the plot, in chart units.</summary>
        const float Margin = 2f;
        const float LineWidth = 2f;
        const float VeilOpacity = 0.35f;

        static readonly CustomStyleProperty<Color> TodayProperty = new CustomStyleProperty<Color>("--chart-today");
        static readonly CustomStyleProperty<Color> AverageProperty = new CustomStyleProperty<Color>("--chart-average");
        static readonly CustomStyleProperty<Color> VeilProperty = new CustomStyleProperty<Color>("--chart-veil");
        static readonly CustomStyleProperty<Color> AxisProperty = new CustomStyleProperty<Color>("--chart-axis");

        readonly List<Vector2> today = new List<Vector2>();
        readonly List<Vector2> average = new List<Vector2>();
        readonly List<Vector2> veils = new List<Vector2>();
        Color todayColor = Color.red;
        Color averageColor = Color.blue;
        Color veilColor = new Color(0f, 0f, 0f, 0.35f);
        Color axisColor = Color.gray;

        public Sparkline()
        {
            AddToClassList(UssClassName);
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        /// <summary>Points of today's line drawn now, in chart units (tests).</summary>
        public int TodayPointCount => today.Count;

        /// <summary>Points of the average line drawn now (tests).</summary>
        public int AveragePointCount => average.Count;

        /// <summary>
        /// Customers per hour as one line on its own scale, from 00:00, with no veil and no average:
        /// the plain sparkline.
        /// </summary>
        public void SetValues(IReadOnlyList<int> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            today.Clear();
            average.Clear();
            veils.Clear();
            var max = 1;
            foreach (var value in values) max = Math.Max(max, value);
            var count = Math.Max(1, values.Count);
            for (var index = 0; index < values.Count; index++)
            {
                today.Add(new Vector2((index + 0.5f) / count * VenueChart.Width, VenueChart.Height - (float)values[index] / max * VenueChart.Height));
            }
            MarkDirtyRepaint();
        }

        /// <summary>Both lines and the closed hours of a venue's chart.</summary>
        public void SetChart(VenueChart chart)
        {
            if (chart == null) throw new ArgumentNullException(nameof(chart));
            today.Clear();
            average.Clear();
            veils.Clear();
            foreach (var point in chart.Today) today.Add(new Vector2(point.X, point.Y));
            foreach (var point in chart.Average) average.Add(new Vector2(point.X, point.Y));
            foreach (var span in chart.Closed) veils.Add(new Vector2(span.X, span.Width));
            MarkDirtyRepaint();
        }

        /// <summary>The chart x (0 to 160) under a local x of the element.</summary>
        public float ChartX(float localX)
        {
            var box = contentRect;
            if (box.width <= 0f) return 0f;
            return (localX - box.xMin) / box.width * (VenueChart.Width + 2 * Margin) - Margin;
        }

        /// <summary>The local x of a chart x.</summary>
        public float LocalX(float chartX)
        {
            var box = contentRect;
            return box.xMin + (chartX + Margin) / (VenueChart.Width + 2 * Margin) * box.width;
        }

        void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            var style = evt.customStyle;
            if (style.TryGetValue(TodayProperty, out var a)) todayColor = a;
            if (style.TryGetValue(AverageProperty, out var b)) averageColor = b;
            // The web's veil is the ink at fill-opacity 0.35.
            if (style.TryGetValue(VeilProperty, out var c)) veilColor = new Color(c.r, c.g, c.b, c.a * VeilOpacity);
            if (style.TryGetValue(AxisProperty, out var d)) axisColor = d;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (box.width <= 0f || box.height <= 0f) return;
            var scaleX = box.width / (VenueChart.Width + 2 * Margin);
            var scaleY = box.height / (VenueChart.Height + 2 * Margin);
            Vector2 At(float x, float y) => new Vector2(box.xMin + (x + Margin) * scaleX, box.yMin + (y + Margin) * scaleY);
            var painter = context.painter2D;

            painter.strokeColor = axisColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(At(0f, VenueChart.Height));
            painter.LineTo(At(VenueChart.Width, VenueChart.Height));
            painter.Stroke();

            painter.fillColor = veilColor;
            foreach (var span in veils)
            {
                painter.BeginPath();
                painter.MoveTo(At(span.x, -Margin));
                painter.LineTo(At(span.x + span.y, -Margin));
                painter.LineTo(At(span.x + span.y, VenueChart.Height + Margin));
                painter.LineTo(At(span.x, VenueChart.Height + Margin));
                painter.ClosePath();
                painter.Fill();
            }

            Line(painter, average, averageColor, At);
            Line(painter, today, todayColor, At);
        }

        static void Line(Painter2D painter, List<Vector2> points, Color color, Func<float, float, Vector2> at)
        {
            if (points.Count == 0) return;
            painter.strokeColor = color;
            painter.lineWidth = LineWidth;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(at(points[0].x, points[0].y));
            for (var index = 1; index < points.Count; index++) painter.LineTo(at(points[index].x, points[index].y));
            if (points.Count == 1)
            {
                // One hour so far: a short dash, as a lone polyline point would draw nothing.
                var point = at(points[0].x, points[0].y);
                painter.LineTo(point + new Vector2(LineWidth, 0f));
            }
            painter.Stroke();
        }
    }
}
