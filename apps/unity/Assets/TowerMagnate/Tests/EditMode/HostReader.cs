using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// Stands in for the main thread: a thread that takes frames and drains results in a loop, so
    /// every callback of the host runs on it. It never calls the engine.
    /// </summary>
    public sealed class HostReader : IDisposable
    {
        /// <summary>The fields of a taken frame, copied while the reader owns it.</summary>
        public readonly struct Snapshot
        {
            public readonly long Sequence;
            public readonly int TowerEpoch;
            public readonly double Step;
            public readonly double FromStep;
            public readonly HostPhase Phase;
            public readonly int Speed;
            public readonly double Money;
            public readonly int Population;
            public readonly int LayoutVersion;
            public readonly int UnitStateVersion;
            /// <summary>The overlay of the frame's layout; Normal while there is none.</summary>
            public readonly OverlayKind Overlay;
            public readonly byte HeatKind;
            public readonly SaveStatus Save;
            public readonly int PeopleCount;
            public readonly int CarCount;
            public readonly int LookCount;
            public readonly float PublishMs;
            public readonly long AllocSteps;
            public readonly long PublishAllocBytes;
            // The UI state blocks: their versions and the values the tests check.
            public readonly int StatusVersion;
            public readonly int ForecastVersion;
            public readonly int FinanceVersion;
            public readonly int FollowedVersion;
            public readonly int GoalsVersion;
            public readonly int RequestersVersion;
            public readonly int MinuteIndex;
            public readonly int DayIndex;
            public readonly int ForecastFirstDay;
            public readonly double LoanOwed;
            public readonly bool InfiniteMoney;
            public readonly int InspectionsVersion;
            /// <summary>Every inspection slot: units, then people, shafts and the lobby.</summary>
            public readonly SlotSnapshot[] Slots;

            public Snapshot(RenderFrame frame)
            {
                Sequence = frame.Sequence;
                TowerEpoch = frame.TowerEpoch;
                Step = frame.Step;
                FromStep = frame.FromStep;
                Phase = frame.Phase;
                Speed = frame.Speed;
                Money = frame.Money;
                Population = frame.Population;
                LayoutVersion = frame.LayoutVersion;
                UnitStateVersion = frame.UnitStateVersion;
                Overlay = frame.Layout?.Overlay ?? OverlayKind.Normal;
                HeatKind = frame.HeatKind;
                Save = frame.Save;
                PeopleCount = frame.PeopleCount;
                CarCount = frame.CarCount;
                LookCount = frame.LookCount;
                PublishMs = frame.PublishMs;
                AllocSteps = frame.AllocSteps;
                PublishAllocBytes = frame.PublishAllocBytes;
                var ui = frame.Ui;
                StatusVersion = ui.Status.Version;
                ForecastVersion = ui.Forecast.Version;
                FinanceVersion = ui.Finance.Version;
                FollowedVersion = ui.Followed.Version;
                GoalsVersion = ui.Goals.Version;
                RequestersVersion = ui.Requesters.Version;
                MinuteIndex = ui.Status.MinuteIndex;
                DayIndex = ui.Status.DayIndex;
                ForecastFirstDay = ui.Forecast.Days.Count > 0 ? ui.Forecast.Days[0].DayIndex : -1;
                LoanOwed = ui.Status.LoanOwed;
                InfiniteMoney = ui.Status.InfiniteMoney;
                var inspections = ui.Inspections;
                InspectionsVersion = inspections.Version;
                var slots = new List<SlotSnapshot>();
                foreach (var slot in inspections.Units) slots.Add(new SlotSnapshot(slot.Target, slot.Status, slot.Version, slot.View, slot.Status == SlotStatus.Live ? slot.View.Name : null));
                foreach (var slot in inspections.People) slots.Add(new SlotSnapshot(slot.Target, slot.Status, slot.Version, slot.View, null));
                foreach (var slot in inspections.Shafts) slots.Add(new SlotSnapshot(slot.Target, slot.Status, slot.Version, slot.View, null));
                foreach (var slot in inspections.Lobbies) slots.Add(new SlotSnapshot(slot.Target, slot.Status, slot.Version, slot.View, null));
                Slots = slots.ToArray();
            }

            /// <summary>The slot that watches this target, or null.</summary>
            public SlotSnapshot? SlotOf(InspectTarget target)
            {
                foreach (var slot in Slots)
                {
                    if (slot.Status != SlotStatus.Empty && slot.Target == target) return slot;
                }
                return null;
            }

            public override string ToString() =>
                "frame " + Sequence + " epoch " + TowerEpoch + " step " + Step + " phase " + Phase + " speed " + Speed + " save " + Save;
        }

        /// <summary>One inspection slot of a taken frame. View is the frame's own object, kept only to compare by reference.</summary>
        public readonly struct SlotSnapshot
        {
            public readonly InspectTarget Target;
            public readonly SlotStatus Status;
            public readonly int Version;
            public readonly object View;
            /// <summary>A Live unit slot's name.</summary>
            public readonly string? UnitName;

            public SlotSnapshot(InspectTarget target, SlotStatus status, int version, object view, string? unitName)
            {
                Target = target;
                Status = status;
                Version = version;
                View = view;
                UnitName = unitName;
            }
        }

        readonly SimHost host;
        readonly Thread thread;
        readonly object gate = new object();
        volatile bool stop;
        Snapshot latest;
        bool any;

        public HostReader(SimHost host)
        {
            this.host = host;
            thread = new Thread(Loop) { IsBackground = true, Name = "TestMainThread" };
            thread.Start();
        }

        public int ThreadId => thread.ManagedThreadId;

        void Loop()
        {
            while (!stop)
            {
                if (host.TryTakeFrame(out var frame))
                {
                    lock (gate)
                    {
                        latest = new Snapshot(frame);
                        any = true;
                        Monitor.PulseAll(gate);
                    }
                }
                host.DrainResults();
                Thread.Sleep(1);
            }
        }

        /// <summary>Waits for a taken frame that meets the condition and returns it.</summary>
        public Snapshot WaitFor(Func<Snapshot, bool> condition, double seconds = 10)
        {
            var clock = Stopwatch.StartNew();
            lock (gate)
            {
                while (!(any && condition(latest)))
                {
                    var left = TimeSpan.FromSeconds(seconds) - clock.Elapsed;
                    if (left <= TimeSpan.Zero) Assert.Fail("no matching frame within " + seconds + " s; last " + (any ? latest.ToString() : "none"));
                    Monitor.Wait(gate, left);
                }
                return latest;
            }
        }

        /// <summary>Waits until the condition holds, polling it.</summary>
        public static void Until(Func<bool> condition, string what, double seconds = 10)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.Elapsed.TotalSeconds > seconds) Assert.Fail("timed out waiting for " + what);
                Thread.Sleep(2);
            }
        }

        public void Dispose()
        {
            stop = true;
            thread.Join(2000);
        }
    }
}
