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

        /// <summary>
        /// Line segments for each rounded corner of a rect. Painter2D's arc folds when its radius is
        /// barely more than half the stroke (rx 1 against 0.9), which filled the inner corners of
        /// lock, cab and transport; short straight segments with round joins do not.
        /// </summary>
        const int CornerSegments = 4;

        /// <summary>How far a control point that sits on its end point moves toward the other one.</summary>
        const float Nudge = 0.01f;

        /// <summary>Points closer than this (grid units) are the same point.</summary>
        const float Same = 1e-4f;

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
            // The pen and the start of the subpath, in grid units.
            float penX = 0f, penY = 0f, startX = 0f, startY = 0f;
            for (var index = 0; index < shape.Count; index++)
            {
                var command = shape[index];
                switch (command.Kind)
                {
                    case IconCommandKind.MoveTo:
                        painter.MoveTo(At(command.X, command.Y));
                        startX = command.X;
                        startY = command.Y;
                        break;
                    case IconCommandKind.LineTo:
                        painter.LineTo(At(command.X, command.Y));
                        break;
                    case IconCommandKind.CubicTo:
                    {
                        // A control point on its end point leaves the curve without a direction there,
                        // and the stroke drew a stray dot (the eye's tips). Moving it 1 percent toward
                        // the other control point gives the direction the curve tends to, and keeps the shape.
                        var x1 = command.X1;
                        var y1 = command.Y1;
                        var x2 = command.X2;
                        var y2 = command.Y2;
                        if (Near(x1, y1, penX, penY))
                        {
                            x1 += (command.X2 - command.X1) * Nudge;
                            y1 += (command.Y2 - command.Y1) * Nudge;
                        }
                        if (Near(x2, y2, command.X, command.Y))
                        {
                            x2 += (command.X1 - command.X2) * Nudge;
                            y2 += (command.Y1 - command.Y2) * Nudge;
                        }
                        if (Near(x1, y1, penX, penY) || Near(x2, y2, command.X, command.Y)) painter.LineTo(At(command.X, command.Y));
                        else painter.BezierCurveTo(At(x1, y1), At(x2, y2), At(command.X, command.Y));
                        break;
                    }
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
                        // A path that already ends on its start gets no zero-length closing segment: it drew dots.
                        if (!Near(penX, penY, startX, startY)) painter.ClosePath();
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
                penX = command.X;
                penY = command.Y;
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
            painter.MoveTo(at(left + r, top));
            painter.LineTo(at(right - r, top));
            Corner(painter, at(right - r, top + r), r * scale, -90f);
            painter.LineTo(at(right, bottom - r));
            Corner(painter, at(right - r, bottom - r), r * scale, 0f);
            painter.LineTo(at(left + r, bottom));
            Corner(painter, at(left + r, bottom - r), r * scale, 90f);
            painter.LineTo(at(left, top + r));
            Corner(painter, at(left + r, top + r), r * scale, 180f);
            painter.ClosePath();
        }

        /// <summary>A quarter turn clockwise on screen from the given angle, as short lines.</summary>
        static void Corner(Painter2D painter, Vector2 center, float radius, float fromDegrees)
        {
            for (var step = 1; step <= CornerSegments; step++)
            {
                var angle = (fromDegrees + 90f * step / CornerSegments) * Mathf.Deg2Rad;
                painter.LineTo(new Vector2(center.x + radius * Mathf.Cos(angle), center.y + radius * Mathf.Sin(angle)));
            }
        }

        static bool Near(float ax, float ay, float bx, float by) => Mathf.Abs(ax - bx) < Same && Mathf.Abs(ay - by) < Same;
    }
}
