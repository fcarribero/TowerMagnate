using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TowerMagnate.Client.Core.Ui
{
    public enum IconCommandKind
    {
        MoveTo,
        LineTo,
        CubicTo,
        ArcTo,
        Close,
        Circle,
        Rect,
    }

    /// <summary>
    /// One drawing step of an icon, in absolute 24 x 24 grid units with y down. X and Y are the end
    /// point of MoveTo, LineTo, CubicTo and ArcTo, the center of a Circle and the top left of a Rect.
    /// </summary>
    public readonly struct IconCommand
    {
        public readonly IconCommandKind Kind;
        public readonly float X;
        public readonly float Y;

        /// <summary>CubicTo: the first control point.</summary>
        public readonly float X1;
        public readonly float Y1;

        /// <summary>CubicTo: the second control point.</summary>
        public readonly float X2;
        public readonly float Y2;

        /// <summary>ArcTo: the radii after SVG's scale-up for arcs too short to reach. Circle: the radius. Rect: the corner radius.</summary>
        public readonly float Rx;
        public readonly float Ry;

        /// <summary>ArcTo: the x axis rotation in radians.</summary>
        public readonly float Rotation;

        /// <summary>Rect: the size.</summary>
        public readonly float Width;
        public readonly float Height;

        /// <summary>ArcTo: the ellipse center.</summary>
        public readonly float CenterX;
        public readonly float CenterY;

        /// <summary>ArcTo: the start angle and the turn in radians, y down, so a positive turn is clockwise on screen.</summary>
        public readonly float StartAngle;
        public readonly float DeltaAngle;

        IconCommand(IconCommandKind kind, float x, float y, float x1 = 0, float y1 = 0, float x2 = 0, float y2 = 0, float rx = 0, float ry = 0,
            float rotation = 0, float width = 0, float height = 0, float centerX = 0, float centerY = 0, float startAngle = 0, float deltaAngle = 0)
        {
            Kind = kind;
            X = x;
            Y = y;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Rx = rx;
            Ry = ry;
            Rotation = rotation;
            Width = width;
            Height = height;
            CenterX = centerX;
            CenterY = centerY;
            StartAngle = startAngle;
            DeltaAngle = deltaAngle;
        }

        public static IconCommand MoveTo(float x, float y) => new IconCommand(IconCommandKind.MoveTo, x, y);

        public static IconCommand LineTo(float x, float y) => new IconCommand(IconCommandKind.LineTo, x, y);

        public static IconCommand CubicTo(float x1, float y1, float x2, float y2, float x, float y) =>
            new IconCommand(IconCommandKind.CubicTo, x, y, x1, y1, x2, y2);

        public static IconCommand ArcTo(float x, float y, float rx, float ry, float rotation, float centerX, float centerY, float startAngle, float deltaAngle) =>
            new IconCommand(IconCommandKind.ArcTo, x, y, rx: rx, ry: ry, rotation: rotation, centerX: centerX, centerY: centerY, startAngle: startAngle, deltaAngle: deltaAngle);

        public static IconCommand Close(float x, float y) => new IconCommand(IconCommandKind.Close, x, y);

        public static IconCommand Circle(float cx, float cy, float r) => new IconCommand(IconCommandKind.Circle, cx, cy, rx: r, ry: r);

        public static IconCommand Rect(float x, float y, float width, float height, float rx) =>
            new IconCommand(IconCommandKind.Rect, x, y, rx: rx, ry: rx, width: width, height: height);

        /// <summary>ArcTo: the point at a turn of t (0 to 1) along the arc.</summary>
        public (float X, float Y) ArcPoint(float t)
        {
            var angle = StartAngle + DeltaAngle * t;
            var cos = (float)Math.Cos(Rotation);
            var sin = (float)Math.Sin(Rotation);
            var ex = Rx * (float)Math.Cos(angle);
            var ey = Ry * (float)Math.Sin(angle);
            return (CenterX + cos * ex - sin * ey, CenterY + sin * ex + cos * ey);
        }
    }

    /// <summary>An icon's drawing steps, in order. Each Circle and Rect is a closed shape of its own.</summary>
    public sealed class IconShape : IReadOnlyList<IconCommand>
    {
        const int CurveSamples = 32;

        readonly IconCommand[] commands;

        public IconShape(IconCommand[] commands)
        {
            this.commands = commands;
        }

        public IconCommand this[int index] => commands[index];

        public int Count => commands.Length;

        public IEnumerator<IconCommand> GetEnumerator() => ((IEnumerable<IconCommand>)commands).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>The box of the drawn lines (curves and arcs sampled), without the stroke width.</summary>
        public (float MinX, float MinY, float MaxX, float MaxY) Bounds()
        {
            var minX = float.MaxValue;
            var minY = float.MaxValue;
            var maxX = float.MinValue;
            var maxY = float.MinValue;
            void Add(float x, float y)
            {
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }

            float penX = 0, penY = 0;
            foreach (var command in commands)
            {
                switch (command.Kind)
                {
                    case IconCommandKind.MoveTo:
                    case IconCommandKind.LineTo:
                        Add(command.X, command.Y);
                        break;
                    case IconCommandKind.CubicTo:
                        for (var step = 1; step <= CurveSamples; step++)
                        {
                            var t = step / (float)CurveSamples;
                            var u = 1 - t;
                            Add(u * u * u * penX + 3 * u * u * t * command.X1 + 3 * u * t * t * command.X2 + t * t * t * command.X,
                                u * u * u * penY + 3 * u * u * t * command.Y1 + 3 * u * t * t * command.Y2 + t * t * t * command.Y);
                        }
                        break;
                    case IconCommandKind.ArcTo:
                        for (var step = 0; step <= CurveSamples; step++)
                        {
                            var point = command.ArcPoint(step / (float)CurveSamples);
                            Add(point.X, point.Y);
                        }
                        break;
                    case IconCommandKind.Circle:
                        Add(command.X - command.Rx, command.Y - command.Rx);
                        Add(command.X + command.Rx, command.Y + command.Rx);
                        break;
                    case IconCommandKind.Rect:
                        Add(command.X, command.Y);
                        Add(command.X + command.Width, command.Y + command.Height);
                        break;
                }
                penX = command.X;
                penY = command.Y;
            }
            return (minX, minY, maxX, maxY);
        }
    }

    /// <summary>
    /// Reads the web's icon markup: <c>path</c> (commands M, L, H, V, C, S, A, Z in both cases, with
    /// repeated argument groups), <c>circle</c> and <c>rect</c> with <c>rx</c>.
    /// </summary>
    public static class IconPathParser
    {
        static readonly Regex Element = new Regex(@"<(path|circle|rect)\b([^>]*)/?>");
        static readonly Regex Attribute = new Regex(@"([\w-]+)\s*=\s*""([^""]*)""");

        /// <summary>A run of elements as the web writes them inside its svg.</summary>
        public static IconShape ParseMarkup(string markup)
        {
            var commands = new List<IconCommand>();
            foreach (Match element in Element.Matches(markup))
            {
                var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (Match attribute in Attribute.Matches(element.Groups[2].Value)) attributes[attribute.Groups[1].Value] = attribute.Groups[2].Value;
                switch (element.Groups[1].Value)
                {
                    case "path":
                        AddPath(Required(attributes, "d"), commands);
                        break;
                    case "circle":
                        commands.Add(IconCommand.Circle(Number(attributes, "cx"), Number(attributes, "cy"), Number(attributes, "r")));
                        break;
                    case "rect":
                        commands.Add(IconCommand.Rect(Number(attributes, "x"), Number(attributes, "y"), Number(attributes, "width"), Number(attributes, "height"),
                            attributes.ContainsKey("rx") ? Number(attributes, "rx") : 0f));
                        break;
                }
            }
            if (commands.Count == 0) throw new FormatException("No icon element in " + markup);
            return new IconShape(commands.ToArray());
        }

        /// <summary>One path's <c>d</c>.</summary>
        public static IconShape ParsePath(string d)
        {
            var commands = new List<IconCommand>();
            AddPath(d, commands);
            return new IconShape(commands.ToArray());
        }

        static void AddPath(string d, List<IconCommand> into)
        {
            var reader = new Reader(d);
            float x = 0, y = 0, startX = 0, startY = 0;
            // The second control point of the last C or S, for the reflection of S.
            float lastControlX = 0, lastControlY = 0;
            var lastWasCubic = false;
            var command = '\0';
            while (reader.SkipSeparators())
            {
                if (reader.AtCommand)
                {
                    command = reader.Command();
                }
                else if (command == '\0' || command == 'Z' || command == 'z')
                {
                    throw new FormatException("Numbers without a command at " + reader.Position + " of " + d);
                }
                var relative = char.IsLower(command);
                var baseX = relative ? x : 0;
                var baseY = relative ? y : 0;
                var cubic = false;
                switch (char.ToUpperInvariant(command))
                {
                    case 'M':
                        x = baseX + reader.Number();
                        y = baseY + reader.Number();
                        startX = x;
                        startY = y;
                        into.Add(IconCommand.MoveTo(x, y));
                        // Further pairs after a moveto are linetos.
                        command = relative ? 'l' : 'L';
                        break;
                    case 'L':
                        x = baseX + reader.Number();
                        y = baseY + reader.Number();
                        into.Add(IconCommand.LineTo(x, y));
                        break;
                    case 'H':
                        x = baseX + reader.Number();
                        into.Add(IconCommand.LineTo(x, y));
                        break;
                    case 'V':
                        y = baseY + reader.Number();
                        into.Add(IconCommand.LineTo(x, y));
                        break;
                    case 'C':
                    {
                        var x1 = baseX + reader.Number();
                        var y1 = baseY + reader.Number();
                        var x2 = baseX + reader.Number();
                        var y2 = baseY + reader.Number();
                        x = baseX + reader.Number();
                        y = baseY + reader.Number();
                        into.Add(IconCommand.CubicTo(x1, y1, x2, y2, x, y));
                        lastControlX = x2;
                        lastControlY = y2;
                        cubic = true;
                        break;
                    }
                    case 'S':
                    {
                        var x1 = lastWasCubic ? 2 * x - lastControlX : x;
                        var y1 = lastWasCubic ? 2 * y - lastControlY : y;
                        var x2 = baseX + reader.Number();
                        var y2 = baseY + reader.Number();
                        x = baseX + reader.Number();
                        y = baseY + reader.Number();
                        into.Add(IconCommand.CubicTo(x1, y1, x2, y2, x, y));
                        lastControlX = x2;
                        lastControlY = y2;
                        cubic = true;
                        break;
                    }
                    case 'A':
                    {
                        var rx = reader.Number();
                        var ry = reader.Number();
                        var rotation = reader.Number();
                        var large = reader.Flag();
                        var sweep = reader.Flag();
                        var endX = baseX + reader.Number();
                        var endY = baseY + reader.Number();
                        into.Add(Arc(x, y, rx, ry, rotation, large, sweep, endX, endY));
                        x = endX;
                        y = endY;
                        break;
                    }
                    case 'Z':
                        into.Add(IconCommand.Close(startX, startY));
                        x = startX;
                        y = startY;
                        break;
                    default:
                        throw new FormatException("Unknown path command " + command + " in " + d);
                }
                lastWasCubic = cubic;
            }
        }

        /// <summary>SVG's endpoint arc to the center form (SVG 1.1 appendix F.6.5), radii scaled up when too short.</summary>
        static IconCommand Arc(float x1, float y1, float rxIn, float ryIn, float rotationDegrees, bool large, bool sweep, float x2, float y2)
        {
            double rx = Math.Abs(rxIn);
            double ry = Math.Abs(ryIn);
            var phi = rotationDegrees * Math.PI / 180.0;
            if (rx == 0 || ry == 0 || (x1 == x2 && y1 == y2))
            {
                return IconCommand.ArcTo(x2, y2, 0, 0, 0, x1, y1, 0, 0);
            }
            var cos = Math.Cos(phi);
            var sin = Math.Sin(phi);
            var dx = (x1 - x2) / 2.0;
            var dy = (y1 - y2) / 2.0;
            var x1p = cos * dx + sin * dy;
            var y1p = -sin * dx + cos * dy;
            var lambda = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
            if (lambda > 1)
            {
                var scale = Math.Sqrt(lambda);
                rx *= scale;
                ry *= scale;
            }
            var numerator = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p;
            var denominator = rx * rx * y1p * y1p + ry * ry * x1p * x1p;
            var factor = Math.Sqrt(Math.Max(0, numerator / denominator));
            if (large == sweep) factor = -factor;
            var cxp = factor * rx * y1p / ry;
            var cyp = -factor * ry * x1p / rx;
            var cx = cos * cxp - sin * cyp + (x1 + x2) / 2.0;
            var cy = sin * cxp + cos * cyp + (y1 + y2) / 2.0;
            var start = Math.Atan2((y1p - cyp) / ry, (x1p - cxp) / rx);
            var end = Math.Atan2((-y1p - cyp) / ry, (-x1p - cxp) / rx);
            var delta = end - start;
            if (sweep && delta < 0) delta += 2 * Math.PI;
            else if (!sweep && delta > 0) delta -= 2 * Math.PI;
            return IconCommand.ArcTo(x2, y2, (float)rx, (float)ry, (float)phi, (float)cx, (float)cy, (float)start, (float)delta);
        }

        static string Required(Dictionary<string, string> attributes, string name) =>
            attributes.TryGetValue(name, out var value) ? value : throw new FormatException("Icon element without " + name);

        static float Number(Dictionary<string, string> attributes, string name) =>
            float.Parse(Required(attributes, name), NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>Reads the tokens of a path: command letters, numbers (<c>-.5-8</c> is two) and arc flags.</summary>
        struct Reader
        {
            readonly string text;
            int index;

            public Reader(string text)
            {
                this.text = text;
                index = 0;
            }

            public int Position => index;

            public bool AtCommand => char.IsLetter(text[index]) && text[index] != 'e' && text[index] != 'E';

            /// <summary>Skips spaces and commas; false at the end.</summary>
            public bool SkipSeparators()
            {
                while (index < text.Length && (char.IsWhiteSpace(text[index]) || text[index] == ',')) index += 1;
                return index < text.Length;
            }

            public char Command() => text[index++];

            public float Number()
            {
                if (!SkipSeparators()) throw new FormatException("Path ends where a number is due: " + text);
                var start = index;
                if (text[index] == '-' || text[index] == '+') index += 1;
                var dot = false;
                while (index < text.Length)
                {
                    var c = text[index];
                    if (char.IsDigit(c)) index += 1;
                    else if (c == '.' && !dot)
                    {
                        dot = true;
                        index += 1;
                    }
                    else break;
                }
                if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
                {
                    index += 1;
                    if (index < text.Length && (text[index] == '-' || text[index] == '+')) index += 1;
                    while (index < text.Length && char.IsDigit(text[index])) index += 1;
                }
                if (index == start) throw new FormatException("Expected a number at " + start + " of " + text);
                return float.Parse(text.Substring(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            /// <summary>An arc flag is one character, 0 or 1, and may touch the next number.</summary>
            public bool Flag()
            {
                if (!SkipSeparators()) throw new FormatException("Path ends where an arc flag is due: " + text);
                var c = text[index++];
                if (c == '0') return false;
                if (c == '1') return true;
                throw new FormatException("Arc flag " + c + " in " + text);
            }
        }
    }
}
