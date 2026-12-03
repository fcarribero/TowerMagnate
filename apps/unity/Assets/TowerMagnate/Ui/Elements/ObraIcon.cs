using System;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// One of the web's line icons (IconPaths), stroked with Painter2D at the element's size: the
    /// 24 x 24 grid is fitted into the content box, the stroke is 1.8 grid units with round caps
    /// and joins, and the color is the element's resolved <c>color</c>, so USS picks it.
    /// </summary>
    public sealed class ObraIcon : VisualElement
    {
        public const string UssClassName = "tm-icon";

        /// <summary>Line segments for an arc that is not a circle (none of the web's icons has one).</summary>
        const int EllipseSegments = 16;

        string? icon;
        IconShape? shape;

        public ObraIcon()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>An icon name of IconPaths, or null to draw nothing. Unknown names throw.</summary>
        public string? Icon
        {
            get => icon;
            set
            {
                if (value == icon) return;
                IconShape? next = null;
                if (value != null && !IconPaths.All.TryGetValue(value, out next)) throw new ArgumentException("No icon named " + value, nameof(value));
                icon = value;
                shape = next;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            if (shape == null) return;
            var box = contentRect;
            var size = Mathf.Min(box.width, box.height);
            if (size <= 0f) return;
            var scale = size / IconPaths.Grid;
            var origin = new Vector2(box.x + (box.width - size) * 0.5f, box.y + (box.height - size) * 0.5f);
            Vector2 At(float x, float y) => new Vector2(origin.x + x * scale, origin.y + y * scale);

            var painter = context.painter2D;
            painter.strokeColor = resolvedStyle.color;
            painter.lineWidth = IconPaths.StrokeWidth * scale;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            for (var index = 0; index < shape.Count; index++)
            {
                var command = shape[index];
                switch (command.Kind)
                {
                    case IconCommandKind.MoveTo:
                        painter.MoveTo(At(command.X, command.Y));
                        break;
                    case IconCommandKind.LineTo:
                        painter.LineTo(At(command.X, command.Y));
                        break;
                    case IconCommandKind.CubicTo:
                        painter.BezierCurveTo(At(command.X1, command.Y1), At(command.X2, command.Y2), At(command.X, command.Y));
                        break;
                    case IconCommandKind.ArcTo:
                        if (command.Rx <= 0f)
                        {
                            painter.LineTo(At(command.X, command.Y));
                        }
                        else if (Mathf.Abs(command.Rx - command.Ry) < 1e-4f)
                        {
                            painter.Arc(At(command.CenterX, command.CenterY), command.Rx * scale, Angle.Radians(command.StartAngle),
                                Angle.Radians(command.StartAngle + command.DeltaAngle), command.DeltaAngle >= 0f ? ArcDirection.Clockwise : ArcDirection.CounterClockwise);
                        }
                        else
                        {
                            for (var step = 1; step <= EllipseSegments; step++)
                            {
                                var point = command.ArcPoint(step / (float)EllipseSegments);
                                painter.LineTo(At(point.X, point.Y));
                            }
                        }
                        break;
                    case IconCommandKind.Close:
                        painter.ClosePath();
                        break;
                    case IconCommandKind.Circle:
                        painter.MoveTo(At(command.X + command.Rx, command.Y));
                        painter.Arc(At(command.X, command.Y), command.Rx * scale, Angle.Degrees(0f), Angle.Degrees(360f));
                        painter.ClosePath();
                        break;
                    case IconCommandKind.Rect:
                        DrawRect(painter, command, origin, scale);
                        break;
                }
            }
            painter.Stroke();
        }

        static void DrawRect(Painter2D painter, IconCommand rect, Vector2 origin, float scale)
        {
            Vector2 at(float x, float y) => new Vector2(origin.x + x * scale, origin.y + y * scale);

            var left = rect.X;
            var top = rect.Y;
            var right = rect.X + rect.Width;
            var bottom = rect.Y + rect.Height;
            var r = Mathf.Min(rect.Rx, rect.Width * 0.5f, rect.Height * 0.5f);
            if (r <= 0f)
            {
                painter.MoveTo(at(left, top));
                painter.LineTo(at(right, top));
                painter.LineTo(at(right, bottom));
                painter.LineTo(at(left, bottom));
                painter.ClosePath();
                return;
            }
            var radius = r * scale;
            painter.MoveTo(at(left + r, top));
            painter.LineTo(at(right - r, top));
            painter.Arc(at(right - r, top + r), radius, Angle.Degrees(-90f), Angle.Degrees(0f));
            painter.LineTo(at(right, bottom - r));
            painter.Arc(at(right - r, bottom - r), radius, Angle.Degrees(0f), Angle.Degrees(90f));
            painter.LineTo(at(left + r, bottom));
            painter.Arc(at(left + r, bottom - r), radius, Angle.Degrees(90f), Angle.Degrees(180f));
            painter.LineTo(at(left, top + r));
            painter.Arc(at(left + r, top + r), radius, Angle.Degrees(180f), Angle.Degrees(270f));
            painter.ClosePath();
        }
    }
}
