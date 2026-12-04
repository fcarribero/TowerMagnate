using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What a DevRequest may touch: the state, the step budget, the infinite-money switch and the
    /// outbound queue. The host owns one and keeps it across towers. Simulation thread only.
    /// </summary>
    internal sealed class DevContext
    {
        readonly Action<Action> answer;
        TowerState? state;

        internal DevContext(ILog log, Action<Action> answer)
        {
            Log = log;
            this.answer = answer;
        }

        internal ILog Log { get; }

        internal TowerState State => state ?? throw new InvalidOperationException("No tower is loaded");

        /// <summary>True when the loaded tower is a local-only session (dev towers are).</summary>
        internal bool IsDevTower { get; private set; }

        /// <summary>Steps the host runs now, on top of the clock. Each step taken counts one off.</summary>
        internal int StepBudget { get; set; }

        internal bool InfiniteMoney { get; private set; }

        /// <summary>The heat map drawn over the tower: HeatOverlay.Off, Noise or Dirt. Kept across towers.</summary>
        internal byte HeatKind { get; set; }

        /// <summary>
        /// The overlay the layout is built for (SimHost.SetOverlay, and the console's checker through
        /// DevRequest.UnitChecker). A change asks for one new layout version. Ruido and Suciedad turn
        /// their heat map on; leaving them turns it off. Kept across towers.
        /// </summary>
        internal OverlayKind Overlay
        {
            get => overlay;
            set
            {
                if (value == overlay) return;
                var wasHeat = OverlayModel.IsHeat(overlay);
                overlay = value;
                LayoutWanted = true;
                if (value == OverlayKind.Noise) HeatKind = HeatOverlay.Noise;
                else if (value == OverlayKind.Dirt) HeatKind = HeatOverlay.Dirt;
                else if (wasHeat) HeatKind = HeatOverlay.Off;
            }
        }

        OverlayKind overlay;

        /// <summary>Set when a request changed what the layout draws; the host builds a new layout version and clears it.</summary>
        internal bool LayoutWanted { get; set; }

        /// <summary>The money the tower really has while infinite money is on, else null. A save carries it (Task 18).</summary>
        internal double? RealMoney { get; private set; }

        /// <summary>
        /// Engine events a request made (an event the console opened). The host raises them as it
        /// raises a step's events, drops the transport graph and rebuilds the layout, then clears the list.
        /// </summary>
        internal List<EngineEvent> Events { get; } = new List<EngineEvent>();

        /// <summary>Queues a callback that DrainResults runs on the main thread, in order with the results.</summary>
        internal void Answer(Action callback) => answer(callback);

        internal void TowerLoaded(TowerState loaded, bool devTower)
        {
            state = loaded;
            IsDevTower = devTower;
            StepBudget = 0;
            RealMoney = InfiniteMoney ? loaded.Money : (double?)null;
            TopUpMoney();
        }

        internal void TowerUnloaded()
        {
            state = null;
            StepBudget = 0;
            RealMoney = null;
        }

        /// <summary>As tower-runner.ts: on keeps the real money aside, off puts it back.</summary>
        internal void SetInfiniteMoney(bool on)
        {
            InfiniteMoney = on;
            var current = State;
            if (on && RealMoney == null)
            {
                RealMoney = current.Money;
            }
            else if (!on && RealMoney != null)
            {
                current.Money = RealMoney.Value;
                RealMoney = null;
            }
            TopUpMoney();
        }

        /// <summary>Shows the cap as the tower's money while infinite money is on. Called after every engine call.</summary>
        internal void TopUpMoney()
        {
            if (state != null && RealMoney != null && state.Money != Balance.MoneyCap) state.Money = Balance.MoneyCap;
        }
    }
}
