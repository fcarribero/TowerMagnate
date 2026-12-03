using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class MainThreadRulesTests
    {
        static readonly Regex EngineCall = new Regex(
            @"\bEngineApi\b|using\s+(\w+\s*=\s*)?(global::)?TowerMagnate\.Engine\s*;|TowerMagnate\.Engine\.(?!Shared\b)");

        [Test]
        public void SceneAndDevNeverCallTheEngine()
        {
            var found = new List<string>();
            // Ui references the engine for its command and event types only (TowerMagnate.Engine.Shared).
            foreach (var folder in new[] { "Assets/TowerMagnate/Scene", "Assets/TowerMagnate/Dev", "Assets/TowerMagnate/Ui" })
            {
                var root = Path.GetFullPath(folder);
                Assert.IsTrue(Directory.Exists(root), "missing " + root);
                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var code = StripCommentsAndStrings(File.ReadAllText(file));
                    foreach (Match match in EngineCall.Matches(code))
                    {
                        var line = 1;
                        for (var index = 0; index < match.Index; index++) if (code[index] == '\n') line++;
                        found.Add(file + ":" + line + ": " + match.Value);
                    }
                }
            }
            CollectionAssert.IsEmpty(found);
        }

        [TestCase("using TowerMagnate.Engine;", true)]
        [TestCase("using  TowerMagnate.Engine ;", true)]
        [TestCase("using E = global::TowerMagnate.Engine;", true)]
        [TestCase("using TowerMagnate.Engine.Shared;", false)]
        [TestCase("var tower = EngineApi.NewTower(1);", true)]
        [TestCase("var state = TowerMagnate.Engine.State.CreateTower(1);", true)]
        [TestCase("global::TowerMagnate.Engine.People.Count(state);", true)]
        [TestCase("TowerMagnate.Engine.Shared.CommandResult result;", false)]
        [TestCase("// EngineApi is not called here", false)]
        [TestCase("/* TowerMagnate.Engine.Step */ var x = 1;", false)]
        [TestCase("var text = \"EngineApi\";", false)]
        [TestCase("var text = @\"use \"\"TowerMagnate.Engine.Step\"\"\";", false)]
        [TestCase("var c = '\"'; var d = EngineApi.NewTower(1);", true)]
        public void RuleFlagsEngineUseOutsideCommentsAndStrings(string line, bool flagged)
        {
            Assert.AreEqual(flagged, EngineCall.IsMatch(StripCommentsAndStrings(line)), line);
        }

        /// <summary>
        /// Blanks out comments, string literals and char literals, keeping line breaks so match
        /// positions keep their line numbers. Interpolated strings are blanked as a whole.
        /// </summary>
        internal static string StripCommentsAndStrings(string code)
        {
            var output = new StringBuilder(code.Length);
            var index = 0;
            while (index < code.Length)
            {
                var c = code[index];
                var next = index + 1 < code.Length ? code[index + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (index < code.Length && code[index] != '\n') index++;
                }
                else if (c == '/' && next == '*')
                {
                    index += 2;
                    while (index < code.Length && !(code[index] == '*' && index + 1 < code.Length && code[index + 1] == '/'))
                    {
                        if (code[index] == '\n') output.Append('\n');
                        index++;
                    }
                    index += 2;
                    output.Append(' ');
                }
                else if (c == '"' || c == '\'' || ((c == '@' || c == '$') && (next == '"' || next == '@' || next == '$')))
                {
                    var verbatim = false;
                    while (code[index] == '@' || code[index] == '$')
                    {
                        if (code[index] == '@') verbatim = true;
                        index++;
                    }
                    var quote = code[index];
                    index++;
                    while (index < code.Length)
                    {
                        var d = code[index];
                        if (verbatim && d == quote && index + 1 < code.Length && code[index + 1] == quote) { index += 2; continue; }
                        if (!verbatim && d == '\\') { index += 2; continue; }
                        if (d == quote) { index++; break; }
                        if (d == '\n') output.Append('\n');
                        index++;
                    }
                    output.Append("\"\"");
                }
                else
                {
                    output.Append(c);
                    index++;
                }
            }
            return output.ToString();
        }
    }
}
