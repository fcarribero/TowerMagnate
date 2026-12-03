using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The web's line icons, copied into IconPaths and read by IconPathParser.</summary>
    public sealed class IconPathsTests
    {
        const float Tolerance = 1e-4f;

        static readonly string ObraIconTsx = Path.GetFullPath("../web/src/ui/icons/ObraIcon.tsx");
        static readonly string ToolIconsTs = Path.GetFullPath("../web/src/ui/toolbar/toolIcons.ts");

        [Test]
        public void EveryIconParses()
        {
            Assert.IsNotEmpty(IconPaths.All);
            foreach (var pair in IconPaths.All)
            {
                Assert.Greater(pair.Value.Count, 0, pair.Key);
                Assert.AreEqual(IconCommandKind.MoveTo, FirstDrawn(pair.Value), pair.Key + " starts a path or is a circle or rect");
            }
        }

        [Test]
        public void EveryIconStaysInsideTheGrid()
        {
            Assert.IsNotEmpty(IconPaths.All);
            var problems = new List<string>();
            foreach (var pair in IconPaths.All)
            {
                var bounds = pair.Value.Bounds();
                if (bounds.MinX < -Tolerance || bounds.MinY < -Tolerance || bounds.MaxX > IconPaths.Grid + Tolerance || bounds.MaxY > IconPaths.Grid + Tolerance)
                {
                    problems.Add(pair.Key + ": " + bounds);
                }
                if (bounds.MaxX - bounds.MinX < 1f || bounds.MaxY - bounds.MinY < 1f) problems.Add(pair.Key + " is empty: " + bounds);
            }
            CollectionAssert.IsEmpty(problems);
        }

        [Test]
        public void ParserHandlesRelativeAndSmoothCommands()
        {
            // m after M, h, two s (the second reflects the first's control), a, z, then l with a repeated pair.
            var shape = IconPathParser.ParsePath("M2 3m1 1h4s4 4 4 0s4-4 4 0a2 2 0 0 1 4 0zl1 1 1 0");
            Assert.AreEqual(9, shape.Count);
            AssertPoint(shape[0], IconCommandKind.MoveTo, 2, 3);
            AssertPoint(shape[1], IconCommandKind.MoveTo, 3, 4);
            AssertPoint(shape[2], IconCommandKind.LineTo, 7, 4);
            AssertCubic(shape[3], 7, 4, 11, 8, 11, 4);
            AssertCubic(shape[4], 11, 0, 15, 0, 15, 4);
            var arc = shape[5];
            AssertPoint(arc, IconCommandKind.ArcTo, 19, 4);
            Assert.AreEqual(17f, arc.CenterX, Tolerance);
            Assert.AreEqual(4f, arc.CenterY, Tolerance);
            Assert.AreEqual(2f, arc.Rx, Tolerance);
            Assert.AreEqual(2f, arc.Ry, Tolerance);
            Assert.AreEqual(System.Math.PI, arc.StartAngle, Tolerance);
            Assert.AreEqual(System.Math.PI, arc.DeltaAngle, Tolerance, "sweep 1 turns clockwise on screen, through the top");
            Assert.AreEqual(IconCommandKind.Close, shape[6].Kind);
            // After z the pen is back at the start of the subpath, the m point.
            AssertPoint(shape[7], IconCommandKind.LineTo, 4, 5);
            AssertPoint(shape[8], IconCommandKind.LineTo, 5, 5);

            var top = IconPathParser.ParsePath("M15 4a2 2 0 0 1 4 0").Bounds();
            Assert.AreEqual(15f, top.MinX, Tolerance);
            Assert.AreEqual(19f, top.MaxX, Tolerance);
            Assert.AreEqual(2f, top.MinY, 1e-3f, "the arc bulges up to the top of its circle");
            Assert.AreEqual(4f, top.MaxY, Tolerance);

            var absolute = IconPathParser.ParsePath("M1 1H5V6C5 7 6 8 7 8S9 9 9 10L.5-.5A1 1 0 1 0 2.5-.5");
            AssertPoint(absolute[1], IconCommandKind.LineTo, 5, 1);
            AssertPoint(absolute[2], IconCommandKind.LineTo, 5, 6);
            AssertCubic(absolute[3], 5, 7, 6, 8, 7, 8);
            AssertCubic(absolute[4], 8, 8, 9, 9, 9, 10);
            AssertPoint(absolute[5], IconCommandKind.LineTo, 0.5f, -0.5f);
            AssertPoint(absolute[6], IconCommandKind.ArcTo, 2.5f, -0.5f);
            Assert.AreEqual(1.5f, absolute[6].CenterX, Tolerance);
            Assert.AreEqual(-System.Math.PI, absolute[6].DeltaAngle, Tolerance, "sweep 0 turns counterclockwise");

            var markup = IconPathParser.ParseMarkup("<rect x=\"5\" y=\"11\" width=\"14\" height=\"10\" rx=\"1\"/><circle cx=\"7\" cy=\"18\" r=\"2\"/>");
            Assert.AreEqual(2, markup.Count);
            Assert.AreEqual(IconCommandKind.Rect, markup[0].Kind);
            Assert.AreEqual(new[] { 5f, 11f, 14f, 10f, 1f }, new[] { markup[0].X, markup[0].Y, markup[0].Width, markup[0].Height, markup[0].Rx });
            Assert.AreEqual(IconCommandKind.Circle, markup[1].Kind);
            Assert.AreEqual(new[] { 7f, 18f, 2f }, new[] { markup[1].X, markup[1].Y, markup[1].Rx });
        }

        [Test]
        public void IconCountMatchesTheWeb()
        {
            var web = WebIcons();
            Assert.Greater(web.Count, 40, "ObraIcon.tsx parse");
            Assert.AreEqual(web.Count, IconPaths.All.Count, "one shape per name of OBRA_ICON_PATHS");
            CollectionAssert.AreEqual(web.Keys.ToList(), IconPaths.Names.ToList(), "same names in the same order");
            foreach (var pair in web) Assert.AreEqual(pair.Value, IconPaths.Markup[pair.Key], pair.Key + " is copied as written");

            // toolIcons.ts names icons for every tool and category; each one must exist.
            var toolText = File.ReadAllText(ToolIconsTs);
            var used = Regex.Matches(toolText, @":\s*'(\w+)',").Cast<Match>().Select(match => match.Groups[1].Value).Distinct().ToList();
            Assert.Greater(used.Count, 20, "toolIcons.ts parse");
            CollectionAssert.IsSubsetOf(used, IconPaths.Names.ToList());
        }

        /// <summary>The names and markup of OBRA_ICON_PATHS, in file order.</summary>
        static Dictionary<string, string> WebIcons()
        {
            var text = File.ReadAllText(ObraIconTsx);
            var start = text.IndexOf("OBRA_ICON_PATHS = {", System.StringComparison.Ordinal);
            var end = text.IndexOf("} as const", start, System.StringComparison.Ordinal);
            Assert.Greater(start, 0);
            Assert.Greater(end, start);
            var block = text.Substring(start, end - start);
            var icons = new Dictionary<string, string>();
            foreach (Match match in Regex.Matches(block, @"(\w+):\s*'([^']*)'")) icons.Add(match.Groups[1].Value, match.Groups[2].Value);
            return icons;
        }

        static IconCommandKind FirstDrawn(IconShape shape) => shape[0].Kind == IconCommandKind.Circle || shape[0].Kind == IconCommandKind.Rect ? IconCommandKind.MoveTo : shape[0].Kind;

        static void AssertPoint(IconCommand command, IconCommandKind kind, float x, float y)
        {
            Assert.AreEqual(kind, command.Kind);
            Assert.AreEqual(x, command.X, Tolerance, kind + " x");
            Assert.AreEqual(y, command.Y, Tolerance, kind + " y");
        }

        static void AssertCubic(IconCommand command, float x1, float y1, float x2, float y2, float x, float y)
        {
            AssertPoint(command, IconCommandKind.CubicTo, x, y);
            Assert.AreEqual(x1, command.X1, Tolerance, "first control x");
            Assert.AreEqual(y1, command.Y1, Tolerance, "first control y");
            Assert.AreEqual(x2, command.X2, Tolerance, "second control x");
            Assert.AreEqual(y2, command.Y2, Tolerance, "second control y");
        }
    }
}
