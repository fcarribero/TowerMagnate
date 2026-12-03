using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The UI fonts, the USS tokens and the theme made by Task 2.</summary>
    public sealed class UiAssetsTests
    {
        const string FontsFolder = "Assets/TowerMagnate/Ui/Fonts";
        const string UssFolder = "Assets/TowerMagnate/Ui/Resources/Uss";
        const string TokensUssPath = UssFolder + "/tokens.uss";
        const string ThemePath = "Assets/TowerMagnate/Ui/Resources/TowerMagnateTheme.tss";
        static readonly string TokensCssPath = Path.GetFullPath("../web/src/ui/tokens.css");

        static readonly string[] FontAssetNames = { "ArchivoBlack", "SpaceGrotesk500", "SpaceGrotesk700", "IBMPlexMono600" };

        /// <summary>Names of tokens.css whose value USS cannot hold. tokens.uss keeps a stand-in for each.</summary>
        static readonly Dictionary<string, string> Excluded = new Dictionary<string, string>
        {
            ["--size-hazard-stripe-image"] = "a repeating gradient; the stand-in is the stripe width, StripeFill draws the stripes",
            ["--size-lock-stripe"] = "a repeating gradient; the stand-in is the stripe width, StripeFill draws the stripes",
            ["--tm-outline"] = "a list of text shadows; the stand-in is the outline width",
            ["--text-status-value"] = "a font shorthand; the stand-in is the font size",
            ["--text-status-label"] = "a font shorthand; the stand-in is the font size",
            ["--text-news"] = "a font shorthand; the stand-in is the font size",
            ["--text-window-title"] = "a font shorthand; the stand-in is the font size",
            ["--text-window-subtitle"] = "a font shorthand; the stand-in is the font size",
            ["--text-dialog-title"] = "a font shorthand; the stand-in is the font size",
            ["--text-body"] = "a font shorthand; the stand-in is the font size",
            ["--text-body-strong"] = "a font shorthand; the stand-in is the font size",
            ["--text-button"] = "a font shorthand; the stand-in is the font size",
            ["--text-tile-label"] = "a font shorthand; the stand-in is the font size",
            ["--text-price"] = "a font shorthand; the stand-in is the font size",
            ["--text-number-large"] = "a font shorthand; the stand-in is the font size",
            ["--font-display"] = "a CSS font family list; USS holds the font asset URL",
            ["--font-text"] = "a CSS font family list; USS holds the font asset URL",
            ["--font-mono"] = "a CSS font family list; USS holds the font asset URL",
        };

        /// <summary>The text sizes of the UI spec (Global Constraints), held by the --text-* stand-ins.</summary>
        static readonly Dictionary<string, string> TextSizes = new Dictionary<string, string>
        {
            ["--text-status-value"] = "11px",
            ["--text-status-label"] = "8px",
            ["--text-news"] = "10px",
            ["--text-window-title"] = "12px",
            ["--text-window-subtitle"] = "8px",
            ["--text-dialog-title"] = "16px",
            ["--text-body"] = "9px",
            ["--text-body-strong"] = "9px",
            ["--text-button"] = "9px",
            ["--text-tile-label"] = "8px",
            ["--text-price"] = "8px",
            ["--text-number-large"] = "14px",
        };

        /// <summary>Tokens that hold a border; USS keeps the width.</summary>
        static readonly HashSet<string> BorderTokens = new HashSet<string> { "--border-control", "--border-window", "--border-dialog" };

        /// <summary>Tokens that hold a hard shadow; USS keeps the offset.</summary>
        static readonly HashSet<string> ShadowTokens = new HashSet<string> { "--shadow-control", "--shadow-window", "--shadow-dialog", "--block-shadow" };

        static readonly Regex Comment = new Regex(@"/\*.*?\*/", RegexOptions.Singleline);
        static readonly Regex Declaration = new Regex(@"(--[A-Za-z0-9_-]+)\s*:\s*([^;]*);");
        static readonly Regex Var = new Regex(@"var\(\s*(--[A-Za-z0-9_-]+)\s*\)");
        static readonly Regex InnerCalc = new Regex(@"calc\(([^()]*)\)");

        [Test]
        public void EachFaceHasADynamicSdfFontAsset()
        {
            foreach (var name in FontAssetNames)
            {
                var path = FontsFolder + "/" + name + ".asset";
                var font = AssetDatabase.LoadAssetAtPath<FontAsset>(path);
                Assert.IsNotNull(font, "missing " + path);
                Assert.AreEqual(AtlasPopulationMode.Dynamic, font.atlasPopulationMode, path);
                Assert.AreEqual(GlyphRenderMode.SDFAA, font.atlasRenderMode, path);
                Assert.AreEqual(64f, font.faceInfo.pointSize, path);
                Assert.AreEqual(8, font.atlasPadding, path);
                Assert.IsNotNull(font.sourceFontFile, path + " has no source font");
                Assert.Less(new FileInfo(path).Length, 200 * 1024, path + " is too large: dynamic data not cleared");
            }
        }

        [Test]
        public void TokensUssDefinesEveryTokenOfTokensCss()
        {
            var css = ParseDeclarations(File.ReadAllText(TokensCssPath));
            Assert.Greater(css.Count, 50, "tokens.css parse");
            var uss = ParseDeclarations(File.ReadAllText(TokensUssPath));
            var problems = new List<string>();
            foreach (var name in css.Keys)
            {
                if (!uss.TryGetValue(name, out var ussValue))
                {
                    problems.Add(name + ": missing from tokens.uss");
                    continue;
                }
                if (Excluded.ContainsKey(name)) continue;
                var expected = Normalize(name, css);
                var color = expected.StartsWith("#", StringComparison.Ordinal) || expected.StartsWith("rgb", StringComparison.Ordinal);
                var same = color
                    ? string.Equals(expected, ussValue, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(expected, ussValue, StringComparison.Ordinal);
                if (!same) problems.Add(name + ": tokens.css gives " + expected + ", tokens.uss has " + ussValue);
            }
            foreach (var name in Excluded.Keys)
            {
                if (!css.ContainsKey(name)) problems.Add(name + ": excluded but not in tokens.css");
            }
            foreach (var pair in TextSizes)
            {
                if (uss.TryGetValue(pair.Key, out var size) && size != pair.Value) problems.Add(pair.Key + ": stand-in " + size + ", expected " + pair.Value);
            }
            CollectionAssert.IsEmpty(problems);
        }

        [Test]
        public void ComponentUssHasNoLiteralColorsOrSizes()
        {
            var root = Path.GetFullPath(UssFolder);
            if (!Directory.Exists(root)) return;
            var found = new List<string>();
            foreach (var file in Directory.GetFiles(root, "*.uss", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) == "tokens.uss") continue;
                found.AddRange(LiteralProblems(File.ReadAllText(file)).Select(problem => Path.GetFileName(file) + ": " + problem));
            }
            CollectionAssert.IsEmpty(found);
        }

        [TestCase(".a { color: #ffd400; }", 1)]
        [TestCase(".a { background-color: rgba(0, 0, 0, 0.5); }", 1)]
        [TestCase(".a { color: rgb(1, 2, 3); }", 1)]
        [TestCase("#face { color: var(--obra-ink); }", 0)]
        [TestCase(".a { margin: 0; padding-left: 0px; }", 0)]
        [TestCase(".a { margin-top: 4px; }", 1)]
        [TestCase(".a { padding: var(--space-2) 2px; }", 1)]
        [TestCase(".a { border-left-width: 2px; }", 1)]
        [TestCase(".a { border: 2px solid var(--obra-ink); }", 1)]
        [TestCase(".a { border-left: 3px solid var(--obra-ink); }", 1)]
        [TestCase(".a { border-top: var(--border-control) solid var(--obra-ink); }", 0)]
        [TestCase(".a { border: 0; border-color: var(--obra-ink); border-top-left-radius: 4px; }", 0)]
        [TestCase(".a { border-width: var(--border-control); margin: var(--space-1); }", 0)]
        [TestCase(".a { width: 20px; height: 18px; }", 0)]
        [TestCase("/* color: #fff; */ .a { left: 8px; }", 0)]
        public void LiteralRuleFlagsColorsAndSpacings(string uss, int problems)
        {
            Assert.AreEqual(problems, LiteralProblems(uss).Count);
        }

        [Test]
        public void ThemeImportsTheDefaultThemeFirst()
        {
            var text = Comment.Replace(File.ReadAllText(ThemePath), "");
            var imports = Regex.Matches(text, @"@import\s+url\(\s*""([^""]*)""\s*\)\s*;").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.IsNotEmpty(imports);
            Assert.AreEqual("unity-theme://default", imports[0]);
            CollectionAssert.Contains(imports, "Uss/tokens.uss");
        }

        static List<string> LiteralProblems(string uss)
        {
            var problems = new List<string>();
            var text = Comment.Replace(uss, "");
            foreach (Match block in Regex.Matches(text, @"\{([^{}]*)\}"))
            {
                foreach (var part in block.Groups[1].Value.Split(';'))
                {
                    var colon = part.IndexOf(':');
                    if (colon < 0) continue;
                    var property = part.Substring(0, colon).Trim();
                    var value = part.Substring(colon + 1).Trim();
                    if (Regex.IsMatch(value, @"#[0-9A-Fa-f]{3,8}\b") || Regex.IsMatch(value, @"\brgba?\("))
                    {
                        problems.Add(property + ": literal color " + value);
                        continue;
                    }
                    // The border shorthands count too: their only number is the width.
                    if (!Regex.IsMatch(property, @"^(border(-(left|top|right|bottom))?(-width)?|margin(-[a-z]+)?|padding(-[a-z]+)?)$")) continue;
                    var bare = Var.Replace(value, "");
                    foreach (Match number in Regex.Matches(bare, @"-?\d*\.?\d+"))
                    {
                        if (double.Parse(number.Value, CultureInfo.InvariantCulture) != 0)
                        {
                            problems.Add(property + ": literal size " + value);
                            break;
                        }
                    }
                }
            }
            return problems;
        }

        static Dictionary<string, string> ParseDeclarations(string text)
        {
            var result = new Dictionary<string, string>();
            foreach (Match match in Declaration.Matches(Comment.Replace(text, "")))
            {
                result[match.Groups[1].Value] = Regex.Replace(match.Groups[2].Value, @"\s+", " ").Trim();
            }
            return result;
        }

        /// <summary>The value a CSS token takes in USS: lengths resolved to px, borders and shadows to their first length.</summary>
        static string Normalize(string name, Dictionary<string, string> css)
        {
            var value = css[name];
            value = Var.Replace(value, match =>
            {
                var other = match.Groups[1].Value;
                if (other == "--tm-px") return "1px";
                if (!css.ContainsKey(other)) return match.Value;
                var resolved = Normalize(other, css);
                return Regex.IsMatch(resolved, @"^-?\d*\.?\d+px$") ? resolved : match.Value;
            });
            while (true)
            {
                var next = InnerCalc.Replace(value, match => Evaluate(match.Groups[1].Value));
                if (next == value) break;
                value = next;
            }
            if (BorderTokens.Contains(name) || ShadowTokens.Contains(name)) value = value.Split(' ')[0];
            return value;
        }

        /// <summary>Sums terms like "2 * 1px" or "27px" joined by + and -.</summary>
        static string Evaluate(string expression)
        {
            var total = 0.0;
            var collapsed = Regex.Replace(expression, @"\s+", " ").Trim();
            foreach (var raw in Regex.Split(collapsed, @"\s(?=[+-]\s)"))
            {
                var term = raw;
                var sign = 1.0;
                if (term.StartsWith("+ ", StringComparison.Ordinal)) term = term.Substring(2);
                else if (term.StartsWith("- ", StringComparison.Ordinal))
                {
                    sign = -1.0;
                    term = term.Substring(2);
                }
                var product = 1.0;
                foreach (var factor in term.Split('*'))
                {
                    var trimmed = factor.Trim();
                    if (trimmed.EndsWith("px", StringComparison.Ordinal)) trimmed = trimmed.Substring(0, trimmed.Length - 2);
                    product *= double.Parse(trimmed, CultureInfo.InvariantCulture);
                }
                total += sign * product;
            }
            return total.ToString("0.###", CultureInfo.InvariantCulture) + "px";
        }
    }
}
