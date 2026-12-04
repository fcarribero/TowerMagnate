using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using Notice = TowerMagnate.Client.Core.Ui.Notice;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The new-tower reset. The first time a frame or an engine event carries a TowerEpoch newer
    /// than the one the UI shows, it closes the tower-bound windows (WindowHost.CloseTowerBound,
    /// which also unwatches their entries), the fixed panel, the dialogs, the toast and the
    /// floating amounts; forgets the places windows were left at; empties the news line and
    /// Avisos; and goes back to the Lupa. The host already dropped every watch on its Replace.
    /// Then, for the first tower as for a new one, it asks the host for the stored notices and
    /// seeds Avisos with the newest 50. Tower-wide windows (Finanzas, the map, Estrellas,
    /// Pronóstico, Objetivos, Avisos) stay open and key their refresh on the epoch themselves.
    /// </summary>
    public sealed class UiEpoch
    {
        /// <summary>No tower seen yet.</summary>
        public const int None = int.MinValue;

        readonly WindowHost windows;
        readonly FixedUnitPanel fixedPanel;
        readonly DialogHost dialogs;
        readonly ToastPresenter toasts;
        readonly FloatingAmounts floats;
        readonly NoticeQueue queue;
        readonly NoticeStore store;
        readonly BuildBarPresenter buildBar;
        readonly StringTable strings;
        readonly Func<SimHost?> host;
        bool asked;

        public UiEpoch(WindowHost windows, FixedUnitPanel fixedPanel, DialogHost dialogs, ToastPresenter toasts, FloatingAmounts floats,
            NoticeQueue queue, NoticeStore store, BuildBarPresenter buildBar, StringTable strings, Func<SimHost?> host)
        {
            this.windows = windows ?? throw new ArgumentNullException(nameof(windows));
            this.fixedPanel = fixedPanel ?? throw new ArgumentNullException(nameof(fixedPanel));
            this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            this.toasts = toasts ?? throw new ArgumentNullException(nameof(toasts));
            this.floats = floats ?? throw new ArgumentNullException(nameof(floats));
            this.queue = queue ?? throw new ArgumentNullException(nameof(queue));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.buildBar = buildBar ?? throw new ArgumentNullException(nameof(buildBar));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>The TowerEpoch the UI shows, or None.</summary>
        public int Current { get; private set; } = None;

        /// <summary>The epoch whose stored notices Avisos was seeded with, or None.</summary>
        public int SeededEpoch { get; private set; } = None;

        /// <summary>
        /// Takes the epoch of a frame or an event: a newer one resets the UI and seeds Avisos.
        /// False for an epoch older than the current one (an event of a tower that is gone).
        /// </summary>
        public bool Observe(int epoch)
        {
            if (epoch == Current)
            {
                // The host may not have been ready when the epoch came.
                if (!asked) Seed(epoch);
                return true;
            }
            if (Current != None && epoch < Current) return false;
            var first = Current == None;
            Current = epoch;
            asked = false;
            if (!first) Reset();
            Seed(epoch);
            return true;
        }

        void Reset()
        {
            fixedPanel.Close();
            windows.CloseTowerBound();
            windows.Stack.ForgetPlaces();
            dialogs.CloseAll();
            toasts.Clear();
            floats.Clear();
            queue.Clear();
            store.Clear();
            buildBar.ResetToInspect();
        }

        /// <summary>Asks for the stored notices; an answer for a tower that is gone by then is dropped.</summary>
        void Seed(int epoch)
        {
            var target = host();
            if (target == null) return;
            asked = true;
            target.Ask(new NoticesQuery(), stored =>
            {
                if (epoch != Current) return;
                store.Seed(Newest(stored, strings));
                SeededEpoch = epoch;
            }, error => Debug.LogWarning("UiEpoch: the notices query failed: " + error));
        }

        /// <summary>The newest NoticeStore.Kept of the stored notices the server words, oldest first.</summary>
        internal static List<Notice> Newest(StoredNotice[] stored, StringTable strings)
        {
            var notices = new List<Notice>(Math.Min(stored.Length, NoticeStore.Kept));
            for (var index = stored.Length - 1; index >= 0 && notices.Count < NoticeStore.Kept; index--)
            {
                if (ClientEvents.IsServerNotice(stored[index].Key)) notices.Add(ClientEvents.FromStored(stored[index], strings));
            }
            notices.Reverse();
            return notices;
        }
    }
}
