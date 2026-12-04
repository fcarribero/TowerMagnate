using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The notices UiEpoch seeds Avisos with (useNotices.ts: the server's notices only, the newest 50).</summary>
    public sealed class UiEpochTests
    {
        static StringTable Strings => StringTableTests.Table;

        static StoredNotice Stored(int index, string key = "news.santa") =>
            new StoredNotice { Id = "n" + index, Key = key, Step = index, Params = new Dictionary<string, string>() };

        [Test]
        public void NewestKeepsTheLastFiftyServerNoticesOldestFirst()
        {
            var stored = new List<StoredNotice>();
            for (var index = 0; index < 60; index++) stored.Add(Stored(index));
            // Decisions that ran out of time are worded by the client: the stored lines are dropped.
            stored.Add(Stored(60, "news.decisionDefault"));
            stored.Insert(30, Stored(100, "news.decisionDefault"));

            var notices = UiEpoch.Newest(stored.ToArray(), Strings);

            Assert.AreEqual(NoticeStore.Kept, notices.Count);
            CollectionAssert.AreEqual(Enumerable.Range(10, 50).Select(index => "n" + index).ToList(), notices.Select(notice => notice.Id).ToList());
            Assert.IsFalse(notices.Any(notice => notice.Key == "news.decisionDefault"));
        }

        [Test]
        public void NewestOfAFewKeepsThemAll()
        {
            var notices = UiEpoch.Newest(new[] { Stored(1), Stored(2, "news.decisionDefault"), Stored(3) }, Strings);
            CollectionAssert.AreEqual(new[] { "n1", "n3" }, notices.Select(notice => notice.Id).ToList());
        }
    }
}
