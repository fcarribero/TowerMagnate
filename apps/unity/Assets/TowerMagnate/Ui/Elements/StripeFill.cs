using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Diagonal stripes, as the web's repeating -45 degree gradients: bands of the stripe color
    /// StripeWidth thick (measured across the band), with gaps of the gap color as thick, running
    /// from bottom left to top right. Painted with Painter2D, each band clipped to the element.
    /// The colors are the custom properties <c>--stripe-color</c> and <c>--stripe-gap-color</c>
    /// (the classes <c>tm-stripe--hazard</c> and <c>tm-stripe--lock</c> set them).
    /// </summary>
    public sealed class StripeFill : VisualElement
    {
        public const string UssClassName = "tm-stripe";
        public const float HazardWidth = 6f;
        public const float LockWidth = 4f;

        static readonly CustomStyleProperty<Color> StripeProperty = new CustomStyleProperty<Color>("--stripe-color");
        static readonly CustomStyleProperty<Color> GapProperty = new CustomStyleProperty<Color>("--stripe-gap-color");
        static readonly float Root2 = Mathf.Sqrt(2f);

        float stripeWidth = HazardWidth;

        public StripeFill()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        /// <summary>The thickness of each band in UI pixels: 6 for the hazard stripe, 4 for the lock stripe.</summary>
        public float StripeWidth
        {
            get => stripeWidth;
            set
            {
                if (value <= 0f) throw new ArgumentOutOfRangeException(nameof(value), "the stripe width must be positive");
                if (value == stripeWidth) return;
                stripeWidth = value;
                MarkDirtyRepaint();
            }
        }

        public Color StripeColor { get; private set; }

        public Color GapColor { get; private set; }

        void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            var style = evt.customStyle;
            var stripe = style.TryGetValue(StripeProperty, out var a) ? a : Color.clear;
            var gap = style.TryGetValue(GapProperty, out var b) ? b : Color.clear;
            if (stripe == StripeColor && gap == GapColor) return;
            StripeColor = stripe;
            GapColor = gap;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (box.width <= 0f || box.height <= 0f) return;
            var painter = context.painter2D;
            Span<Vector2> polygon = stackalloc Vector2[8];
            Span<Vector2> scratch = stackalloc Vector2[8];

            painter.fillColor = GapColor;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMax));
            painter.LineTo(new Vector2(box.xMin, box.yMax));
            painter.ClosePath();
            painter.Fill();

            // A band is the set of points with s = x + y between two values; its thickness across is (b - a) / sqrt 2.
            var thick = stripeWidth * Root2;
            var period = 2f * thick;
            var first = box.xMin + box.yMin;
            var last = box.xMax + box.yMax;
            painter.fillColor = StripeColor;
            for (var start = first - period; start < last; start += period)
            {
                var count = ClipBand(box, start, start + thick, polygon, scratch);
                if (count < 3) continue;
                painter.BeginPath();
                painter.MoveTo(polygon[0]);
                for (var index = 1; index < count; index++) painter.LineTo(polygon[index]);
                painter.ClosePath();
                painter.Fill();
            }
        }

        /// <summary>The box clipped to low &lt;= x + y &lt;= high, written into polygon; returns the corner count.</summary>
        static int ClipBand(Rect box, float low, float high, Span<Vector2> polygon, Span<Vector2> scratch)
        {
            scratch[0] = new Vector2(box.xMin, box.yMin);
            scratch[1] = new Vector2(box.xMax, box.yMin);
            scratch[2] = new Vector2(box.xMax, box.yMax);
            scratch[3] = new Vector2(box.xMin, box.yMax);
            var count = ClipHalf(scratch, 4, polygon, low, 1f);
            count = ClipHalf(polygon, count, scratch, -high, -1f);
            for (var index = 0; index < count; index++) polygon[index] = scratch[index];
            return count;
        }

        /// <summary>Keeps the part of a polygon where sign * (x + y) &gt;= limit (Sutherland-Hodgman, one edge).</summary>
        static int ClipHalf(Span<Vector2> input, int count, Span<Vector2> output, float limit, float sign)
        {
            var written = 0;
            for (var index = 0; index < count; index++)
            {
                var current = input[index];
                var next = input[(index + 1) % count];
                var currentValue = sign * (current.x + current.y) - limit;
                var nextValue = sign * (next.x + next.y) - limit;
                if (currentValue >= 0f) output[written++] = current;
                if ((currentValue >= 0f) != (nextValue >= 0f))
                {
                    var t = currentValue / (currentValue - nextValue);
                    output[written++] = Vector2.Lerp(current, next, t);
                }
            }
            return written;
        }
    }
}
