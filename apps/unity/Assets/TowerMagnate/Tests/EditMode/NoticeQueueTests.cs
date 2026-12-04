using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of noticeModel.test.ts and useUnreadCount.test.tsx: the news line queue and the Avisos store, with times passed in as real milliseconds.</summary>
    public sealed class NoticeQueueTests
    {
        static Notice Make(int n, bool alert = false) => new Notice { Id = "n" + n, Key = "news.santa", Step = n, Alert = alert };

        [Test]
        public void EachNoticeStaysFourSeconds()
        {
            var queue = new NoticeQueue();
            queue.Push(Make(1), 0);
            queue.Push(Make(2), 1000);
            Assert.AreEqual("n1", queue.Current(1000)!.Id);
            Assert.AreEqual("n1", queue.Current(3999)!.Id);
            Assert.AreEqual("n2", queue.Current(4000)!.Id);
        }

        [Test]
        public void ClearEmptiesTheLineAndTheWaitingNotices()
        {
            var queue = new NoticeQueue();
            queue.Push(Make(1), 0);
            queue.Push(Make(2), 10);
            queue.Clear();
            Assert.IsNull(queue.Current(5000));
            Assert.IsFalse(queue.Muted(30000));
            queue.Push(Make(3), 5000);
            Assert.AreEqual("n3", queue.Current(5000)!.Id, "a notice after Clear shows at once");
        }

        [Test]
        public void ShowsTheFirstNoticeAtOnceAndRaisesShown()
        {
            var queue = new NoticeQueue();
            Assert.IsNull(queue.Current(0));
            var shown = new List<string>();
            queue.Shown += notice => shown.Add(notice.Id!);
            queue.Push(Make(1), 10);
            queue.Push(Make(2), 20);
            CollectionAssert.AreEqual(new[] { "n1" }, shown);
            queue.Current(4010);
            queue.Current(4011);
            CollectionAssert.AreEqual(new[] { "n1", "n2" }, shown);
        }

        [Test]
        public void MoreThanFiveWaitingJumpsToTheNewest()
        {
            var queue = new NoticeQueue();
            for (var n = 1; n <= 6; n++) queue.Push(Make(n), n);
            Assert.AreEqual("n1", queue.Current(5)!.Id, "the shown one is never cut short");
            Assert.AreEqual("n6", queue.Current(4001)!.Id);
            Assert.AreEqual("n6", queue.Current(9000)!.Id);
        }

        [Test]
        public void FiveInARowAreAllShownInOrder()
        {
            var queue = new NoticeQueue();
            for (var n = 1; n <= 5; n++) queue.Push(Make(n), n);
            Assert.AreEqual("n2", queue.Current(4001)!.Id);
            Assert.AreEqual("n3", queue.Current(8001)!.Id);
        }

        [Test]
        public void MutedAfterTwentySeconds()
        {
            var queue = new NoticeQueue();
            Assert.IsFalse(queue.Muted(50000), "nothing shown yet");
            queue.Push(Make(1), 0);
            Assert.IsFalse(queue.Muted(19999));
            Assert.IsTrue(queue.Muted(20000));
            queue.Push(Make(2), 20000);
            Assert.IsFalse(queue.Muted(20001));
        }

        [Test]
        public void StoreKeepsFifty()
        {
            var store = new NoticeStore();
            for (var n = 1; n <= NoticeStore.Kept + 1; n++) store.Add(Make(n));
            Assert.AreEqual(50, store.Items.Count);
            Assert.AreEqual("n51", store.Items[0].Id);
            Assert.AreEqual("n2", store.Items[49].Id);
        }

        [Test]
        public void StoreDropsAnOlderCopyOfTheSameId()
        {
            var store = new NoticeStore();
            store.Add(Make(1));
            store.Add(Make(2));
            store.Add(Make(1));
            Assert.AreEqual(2, store.Items.Count);
            Assert.AreEqual("n1", store.Items[0].Id);
            Assert.AreEqual(2, store.Unread, "a repeat is not news");
        }

        [Test]
        public void UnreadCountsSinceLastOpen()
        {
            var store = new NoticeStore();
            store.Add(Make(1));
            store.Add(Make(2));
            Assert.AreEqual(2, store.Unread);
            store.MarkRead();
            Assert.AreEqual(0, store.Unread);
            store.Add(Make(3));
            Assert.AreEqual(1, store.Unread);
        }

        [Test]
        public void NothingCountsWhileAvisosIsOpen()
        {
            var store = new NoticeStore();
            store.Add(Make(1));
            store.SetOpen(true);
            Assert.AreEqual(0, store.Unread);
            store.Add(Make(2));
            Assert.AreEqual(0, store.Unread);
            store.SetOpen(false);
            store.Add(Make(3));
            Assert.AreEqual(1, store.Unread);
        }

        [Test]
        public void SeedAddsNoUnread()
        {
            var store = new NoticeStore();
            var added = 0;
            store.Added += _ => added++;
            var oldestFirst = new List<Notice>();
            for (var n = 1; n <= 60; n++) oldestFirst.Add(Make(n));
            store.Seed(oldestFirst);
            Assert.AreEqual(0, store.Unread);
            Assert.AreEqual(0, added, "a seeded notice never reaches the news line");
            Assert.AreEqual(50, store.Items.Count);
            Assert.AreEqual("n60", store.Items[0].Id);
            Assert.AreEqual("n11", store.Items[49].Id);
        }

        [Test]
        public void SeedReplacesWhatWasThereAndClearEmpties()
        {
            var store = new NoticeStore();
            store.Add(Make(9));
            store.Seed(new[] { Make(1), Make(2) });
            Assert.AreEqual(2, store.Items.Count);
            Assert.AreEqual("n2", store.Items[0].Id);
            store.Add(Make(3));
            store.Clear();
            Assert.AreEqual(0, store.Items.Count);
            Assert.AreEqual(0, store.Unread);
        }

        [Test]
        public void AddRaisesAddedForTheNewsLine()
        {
            var store = new NoticeStore();
            var seen = new List<string>();
            store.Added += notice => seen.Add(notice.Id!);
            store.Add(Make(1));
            store.Add(Make(1));
            CollectionAssert.AreEqual(new[] { "n1" }, seen);
        }
    }
}
