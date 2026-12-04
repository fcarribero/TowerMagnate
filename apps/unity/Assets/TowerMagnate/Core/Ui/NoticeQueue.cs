using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// What the news line shows (noticeModel.ts NewsQueue). Each notice stays at least
    /// <see cref="MinShownMs"/>. When more than <see cref="MaxWaiting"/> are waiting, the line
    /// jumps to the newest and the skipped ones are only in Avisos. Time is passed in as real
    /// milliseconds; nothing here reads a clock.
    /// </summary>
    public sealed class NoticeQueue
    {
        public const double MinShownMs = 4000;
        public const int MaxWaiting = 5;
        public const double MutedAfterMs = 20000;

        readonly List<Notice> waiting = new List<Notice>();
        Notice? shown;
        double shownAt;

        /// <summary>Raised when a notice becomes the one on the line.</summary>
        public event Action<Notice>? Shown;

        public void Push(Notice notice, double realMs)
        {
            waiting.Add(notice);
            var holding = shown != null && realMs - shownAt < MinShownMs ? 1 : 0;
            if (waiting.Count + holding > MaxWaiting)
            {
                waiting.Clear();
                waiting.Add(notice);
            }
            Tick(realMs);
        }

        /// <summary>Empties the line and drops every notice waiting for it (a new tower).</summary>
        public void Clear()
        {
            waiting.Clear();
            shown = null;
            shownAt = 0;
        }

        /// <summary>The notice on the line at this time: moves on to the next one once the current one had its time.</summary>
        public Notice? Current(double realMs)
        {
            Tick(realMs);
            return shown;
        }

        /// <summary>True when the line has shown the same notice for 20 seconds: it is drawn muted.</summary>
        public bool Muted(double realMs) => shown != null && realMs - shownAt >= MutedAfterMs;

        void Tick(double realMs)
        {
            if (waiting.Count == 0) return;
            if (shown != null && realMs - shownAt < MinShownMs) return;
            var next = waiting[0];
            waiting.RemoveAt(0);
            shown = next;
            shownAt = realMs;
            Shown?.Invoke(next);
        }
    }
}
