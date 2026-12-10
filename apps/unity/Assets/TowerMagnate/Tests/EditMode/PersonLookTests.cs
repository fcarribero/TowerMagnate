using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class PersonLookTests
    {
        static JObject? fixture;

        static JObject Fixture => fixture ??= JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "person-look.json")));

        [Test]
        public void MatchesTheTypeScriptLookFor2000Ids()
        {
            var looks = (JArray)Fixture["looks"]!;
            Assert.AreEqual(2000, looks.Count);
            foreach (var expected in looks)
            {
                var id = (string)expected["id"]!;
                var look = PersonLook.Compute(id, (string)expected["kind"]!, (bool)expected["carrying"]!, (bool)expected["uniform"]!);
                Assert.AreEqual((string)expected["model"]!, look.Model, id + " model");
                Assert.AreEqual((uint)expected["skin"]!, look.Skin, id + " skin");
                Assert.AreEqual((uint)expected["hair"]!, look.Hair, id + " hair");
                Assert.AreEqual((uint)expected["shirt"]!, look.Shirt, id + " shirt");
                Assert.AreEqual((uint)expected["pants"]!, look.Pants, id + " pants");
                // The fixture holds the pixel size over the 12 x 24 frame as a double; ScaleX and ScaleY are floats.
                Assert.AreEqual((double)expected["scaleX"]!, look.ScaleX, 1e-6, id + " scaleX");
                Assert.AreEqual((double)expected["scaleY"]!, look.ScaleY, 1e-6, id + " scaleY");
                var subjects = expected["subjects"]!;
                Assert.AreEqual((string)subjects["pants"]!, look.PantsSubject, id + " pants subject");
                Assert.AreEqual((string)subjects["shirt"]!, look.ShirtSubject, id + " shirt subject");
                Assert.AreEqual((string)subjects["skin"]!, look.SkinSubject, id + " skin subject");
                Assert.AreEqual((string)subjects["hair"]!, look.HairSubject, id + " hair subject");
                Assert.AreEqual((string)subjects["fixed"]!, look.FixedSubject, id + " fixed subject");
            }
        }

        [Test]
        public void HashIdMatchesTypeScript()
        {
            foreach (var expected in (JArray)Fixture["looks"]!)
            {
                Assert.AreEqual((uint)expected["hash"]!, PersonLook.HashId((string)expected["id"]!), (string)expected["id"]!);
            }
        }

        [Test]
        public void MultiplyColorsMatchesTypeScript()
        {
            var pairs = (JArray)Fixture["pairs"]!;
            Assert.AreEqual(50, pairs.Count);
            foreach (var pair in pairs)
            {
                Assert.AreEqual((uint)pair["result"]!, PersonLook.MultiplyColors((uint)pair["first"]!, (uint)pair["second"]!), pair.ToString());
            }
        }

        [Test]
        public void PersonLookPicksAllHairStyles()
        {
            var expected = new[]
            {
                "people/hair-man-short", "people/hair-man-curly", "people/hair-man-bald",
                "people/hair-woman-bob", "people/hair-woman-long", "people/hair-woman-bun",
                "people/shirt-man-tee", "people/shirt-man-jacket", "people/shirt-man-sweater",
                "people/shirt-woman-tee", "people/shirt-woman-jacket", "people/shirt-woman-sweater",
                "people/pants-trousers", "people/pants-shorts", "people/pants-skirt",
            };
            var seen = new System.Collections.Generic.HashSet<string>();
            for (var number = 1; number <= 200; number++)
            {
                var look = PersonLook.Compute("p" + number, "resident", false, false);
                seen.Add(look.HairSubject);
                seen.Add(look.ShirtSubject);
                seen.Add(look.PantsSubject);
            }
            foreach (var subject in expected)
            {
                Assert.IsTrue(seen.Contains(subject), subject);
            }
        }

        [Test]
        public void UniformsKeepTheirClothes()
        {
            for (var number = 1; number <= 50; number++)
            {
                var id = "p" + number;
                var guard = PersonLook.Compute(id, "police", false, true);
                Assert.AreEqual("people/shirt-" + guard.Model + "-jacket", guard.ShirtSubject, id);
                Assert.AreEqual("people/pants-trousers", guard.PantsSubject, id);
                var maid = PersonLook.Compute(id, "maid", false, true);
                Assert.AreEqual("people/shirt-woman-tee", maid.ShirtSubject, id);
                Assert.AreEqual("people/pants-skirt", maid.PantsSubject, id);
                foreach (var kind in new[] { "staff", "builder" })
                {
                    var crew = PersonLook.Compute(id, kind, false, true);
                    Assert.AreEqual("people/shirt-" + crew.Model + "-tee", crew.ShirtSubject, kind + " " + id);
                    Assert.AreEqual("people/pants-trousers", crew.PantsSubject, kind + " " + id);
                }
            }
        }

        [Test]
        public void HeightPixelsScaleWithTheFrame()
        {
            // A grown-up was 14 to 18 whole pixels tall on the 16 pixel frame. On the 24 pixel frame
            // the same person is that height times 1.5, so ScaleY * 24 equals the old ScaleY * 16 * 1.5.
            for (var number = 1; number <= 500; number++)
            {
                var look = PersonLook.Compute("p" + number, "resident", false, false);
                var oldHeight = look.ScaleY * PersonLook.FrameHeight / 1.5;
                Assert.AreEqual(System.Math.Round(oldHeight), oldHeight, 0.01, "p" + number);
                Assert.That(System.Math.Round(oldHeight), Is.InRange(14.0, 18.0), "p" + number);
            }
        }

        [Test]
        public void MaidsAndCleanersAreAlwaysWomen()
        {
            for (var number = 1; number <= 500; number++)
            {
                foreach (var kind in new[] { "maid", "cleaner" })
                {
                    Assert.AreEqual("woman", PersonLook.Compute("p" + number, kind, false, false).Model, kind + " p" + number);
                    Assert.AreEqual("woman", PersonLook.Compute("p" + number, kind, false, true).Model, kind + " p" + number + " in uniform");
                }
            }
        }
    }
}
