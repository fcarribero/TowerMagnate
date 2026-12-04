using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The notices Avisos lists: the last 50, newest first (noticeModel.ts addToAvisos), and the
    /// count of those that arrived while the window was closed (useUnreadCount.ts).
    /// </summary>
    public sealed class NoticeStore
    {
        public const int Kept = 50;

        readonly List<Notice> items = new List<Notice>();
        bool open;

        /// <summary>Raised for each notice added, never for a seeded one: the news line listens to this.</summary>
        public event Action<Notice>? Added;

        /// <summary>The notices, newest first.</summary>
        public IReadOnlyList<Notice> Items => items;

        /// <summary>Notices that arrived since Avisos was last open.</summary>
        public int Unread { get; private set; }

        /// <summary>Bumps when the list changes, so a window can refresh only then.</summary>
        public int Version { get; private set; }

        /// <summary>A notice with an id the store already has moves to the front and does not count as unread.</summary>
        public void Add(Notice notice)
        {
            var repeat = false;
            if (notice.Id != null)
            {
                for (var index = 0; index < items.Count; index++)
                {
                    if (items[index].Id == notice.Id)
                    {
                        items.RemoveAt(index);
                        repeat = true;
                        break;
                    }
                }
            }
            items.Insert(0, notice);
            if (items.Count > Kept) items.RemoveRange(Kept, items.Count - Kept);
            Version++;
            if (repeat) return;
            if (!open) Unread++;
            Added?.Invoke(notice);
        }

        /// <summary>Avisos opened or closed. While it is open nothing counts as unread; opening it clears the count.</summary>
        public void SetOpen(bool value)
        {
            open = value;
            if (value) Unread = 0;
        }

        public void MarkRead() => Unread = 0;

        /// <summary>Replaces the list with the stored notices (oldest first): no unread and no news line.</summary>
        public void Seed(IEnumerable<Notice> notices)
        {
            items.Clear();
            foreach (var notice in notices) items.Insert(0, notice);
            if (items.Count > Kept) items.RemoveRange(Kept, items.Count - Kept);
            Unread = 0;
            Version++;
        }

        public void Clear()
        {
            items.Clear();
            Unread = 0;
            Version++;
        }
    }
}
