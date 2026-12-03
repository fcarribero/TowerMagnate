using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class MainThreadRulesTests
    {
        static readonly Regex EngineCall =
            new Regex(@"\bEngineApi\b|using\s+TowerMagnate\.Engine\s*;|TowerMagnate\.Engine\.(?!Shared\b)");

        [Test]
        public void SceneAndDevNeverCallTheEngine()
        {
            var found = new List<string>();
            foreach (var folder in new[] { "Assets/TowerMagnate/Scene", "Assets/TowerMagnate/Dev" })
            {
                var root = Path.GetFullPath(folder);
                Assert.IsTrue(Directory.Exists(root), "missing " + root);
                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var lines = File.ReadAllLines(file);
                    for (var index = 0; index < lines.Length; index++)
                    {
                        if (EngineCall.IsMatch(lines[index])) found.Add(file + ":" + (index + 1) + ": " + lines[index].Trim());
                    }
                }
            }
            CollectionAssert.IsEmpty(found);
        }
    }
}
