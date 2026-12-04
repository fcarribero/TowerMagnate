using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of noticeText.test.ts and starsNotice.test.ts, and the notices fixture: every news rule through client-events.ts, notice-params.ts and noticeText.ts.</summary>
    public sealed class NoticeTextTests
    {
        static StringTable Strings => StringTableTests.Table;

        static JArray Fixture() => JArray.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "notices.json")));

        static EngineEvent Read(JToken token) => JsonConvert.DeserializeObject<EngineEvent>(token.ToString(), Serialization.Settings)!;

        static NewsEvent News(string key, NoticeParams? values = null, string? unitId = null, double step = 1) =>
            new NewsEvent { Key = key, Params = values ?? new NoticeParams(), UnitId = unitId, Step = step };

        static string Body(string key, NoticeParams values) => ClientEvents.ToNotice(News(key, values), 1, Strings)!.Text;

        [Test]
        public void EveryNewsRuleMatchesTheWeb()
        {
            var cases = Fixture();
            Assert.Greater(cases.Count, 100);
            var keys = new HashSet<string>();
            foreach (var entry in cases)
            {
                var step = (double)entry["step"]!;
                var expected = entry["expected"]!;
                var notice = ClientEvents.ToNotice(Read(entry["event"]!), step, Strings);
                var label = expected["key"] + " at " + step;
                Assert.IsNotNull(notice, label);
                Assert.AreEqual((string)expected["key"]!, notice!.Key, label);
                Assert.AreEqual((string)expected["text"]!, notice.Text, label);
                Assert.AreEqual((string)expected["stamp"]!, notice.Stamp, label);
                Assert.AreEqual((bool)expected["alert"]!, notice.Alert, label);
                Assert.AreEqual((string?)expected["unitId"], notice.UnitId, label);
                Assert.AreEqual(step, notice.Step, label);
                keys.Add(notice.Key);
            }
            var missing = NewsRules.NewsIds.Where(id => id != "news.decisionDefault" && !keys.Contains(id)).ToList();
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void StoredNoticesMatchTheWebToo()
        {
            foreach (var entry in Fixture())
            {
                var live = (NewsEvent)Read(entry["event"]!);
                var stored = new StoredNotice
                {
                    Id = "n1.0",
                    Key = live.Key,
                    Step = live.Step,
                    UnitId = live.UnitId,
                    Params = NoticesQuery.ParamTexts(live.Params),
                    Alert = NewsRules.Rules.TryGetValue(live.Key, out var rule) && rule != null && rule.Alert,
                };
                var notice = ClientEvents.FromStored(stored, Strings);
                var expected = entry["expected"]!;
                Assert.AreEqual((string)expected["text"]!, notice.Text, live.Key);
                Assert.AreEqual((string)expected["stamp"]!, notice.Stamp, live.Key);
                Assert.AreEqual((bool)expected["alert"]!, notice.Alert, live.Key);
                Assert.AreEqual("n1.0", notice.Id);
            }
        }

        [Test]
        public void FillsTheLevelOfABombBlast()
        {
            Assert.AreEqual("Explotó la bomba en el piso 7.", Body("news.bombExploded", new NoticeParams { Level = 7 }));
        }

        [Test]
        public void FillsTheBasementAndTheAmountOfATreasure()
        {
            Assert.AreEqual("¡Apareció un tesoro en el S3! Ganaste $50.000.", Body("news.treasure", new NoticeParams { Level = -3, Amount = 50000 }));
        }

        [Test]
        public void FillsTheLevelOfAFireAndOfCockroaches()
        {
            Assert.AreEqual("Incendio en el piso 12.", Body("news.fire", new NoticeParams { Level = 12 }));
            Assert.IsFalse(Body("news.cockroaches", new NoticeParams { Level = 4 }).Contains("{"));
        }

        [Test]
        public void ShowsTheStarCountTheEngineSends()
        {
            Assert.AreEqual("La torre llegó a 3 estrellas.", Body("news.starsUp", new NoticeParams { N = 3 }));
        }

        [Test]
        public void StampsTheWeekdayAndTheGameTime()
        {
            // Step 0 is Monday 00:00; 6 steps make a game minute.
            Assert.AreEqual("Lun 00:00", ClientEvents.ToNotice(News("news.santa"), 0, Strings)!.Stamp);
            Assert.AreEqual("Mar 08:30", ClientEvents.ToNotice(News("news.santa"), 8640 + 6 * (8 * 60 + 30), Strings)!.Stamp);
        }

        [Test]
        public void ShowsTheKeyWhenTheTableHasNoText()
        {
            var notice = ClientEvents.ToNotice(News("news.notInTheTable"), 1, Strings)!;
            Assert.AreEqual("news.notInTheTable", notice.Text);
        }

        [Test]
        public void TheClientWordsDecisionDefaultItself()
        {
            Assert.IsNull(ClientEvents.ToNotice(News("news.decisionDefault", new NoticeParams { Option = "pay" }), 1, Strings));
            Assert.IsFalse(ClientEvents.IsServerNotice("news.decisionDefault"));
            Assert.IsTrue(ClientEvents.IsServerNotice("news.fire"));
        }

        [Test]
        public void OtherEventsMakeNoNotice()
        {
            Assert.IsNull(ClientEvents.ToNotice(new WeddingCompletedEvent(), 1, Strings));
            Assert.IsNull(ClientEvents.ToNotice(new UnitMoneyEvent { UnitId = "u1", Amount = 5 }, 1, Strings));
        }

        [Test]
        public void EveryNewsTextOnlyUsesTheParametersTheHostSends()
        {
            var allowed = new HashSet<string> { "level", "amount", "n", "m", "option" };
            var wrong = NewsRules.NewsIds
                .Where(id => StringTable.Placeholders(Strings.Get(id)).Any(name => !allowed.Contains(name)))
                .ToList();
            CollectionAssert.IsEmpty(wrong);
        }

        [Test]
        public void AlertsAreFlagged()
        {
            var alerts = new[]
            {
                "news.bombThreat", "news.bombExploded", "news.fire", "news.balanceNegative", "news.upkeepNegative", "news.cockroaches",
                "news.starBlockedSecurity", "news.starBlockedVip", "news.starBlockedSuites", "news.starBlockedRecycling",
                "news.starBlockedMedical", "news.starBlockedParking", "news.starBlockedSubway",
            };
            foreach (var key in alerts) Assert.IsTrue(ClientEvents.ToNotice(News(key, new NoticeParams { Level = 1 }), 1, Strings)!.Alert, key);
            foreach (var key in new[] { "news.starsUp", "news.fireOut", "news.bombFound", "news.santa", "news.officeLeft" })
            {
                Assert.IsFalse(ClientEvents.ToNotice(News(key), 1, Strings)!.Alert, key);
            }
            var flagged = NewsRules.NewsIds.Where(id => NewsRules.Rules[id].Alert).OrderBy(id => id, StringComparer.Ordinal);
            CollectionAssert.AreEqual(alerts.OrderBy(id => id, StringComparer.Ordinal), flagged);
        }
    }
}
