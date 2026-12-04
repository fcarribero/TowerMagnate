using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The events that can pause a tower running faster than x1.</summary>
    public enum AutoPauseTrigger
    {
        Bomb,
        Fire,
        Vip,
    }

    /// <summary>
    /// The automatic pause, after the web's autoPause.ts: the bomb decision, the fire decision and
    /// the VIP's arrival pause the tower when it runs above x1, each when its setting is on.
    /// </summary>
    public sealed class AutoPause
    {
        const string VipArrives = "news.vipArrives";

        public bool Bomb { get; set; } = true;

        public bool Fire { get; set; } = true;

        public bool Vip { get; set; } = true;

        /// <summary>The trigger an event stands for, or null when it never pauses the tower.</summary>
        public static AutoPauseTrigger? TriggerOf(EngineEvent engineEvent)
        {
            switch (engineEvent)
            {
                case DecisionOpenedEvent decision:
                    if (decision.Kind == "bomb") return AutoPauseTrigger.Bomb;
                    if (decision.Kind == "fire") return AutoPauseTrigger.Fire;
                    return null;
                case NewsEvent news:
                    return news.Key == VipArrives ? AutoPauseTrigger.Vip : (AutoPauseTrigger?)null;
                default:
                    return null;
            }
        }

        /// <summary>Whether the event should pause a tower that runs at this speed index (0 is paused, 1 is x1).</summary>
        public bool ShouldPause(EngineEvent engineEvent, int speed)
        {
            if (speed <= GameSpeeds.Slowest) return false;
            var trigger = TriggerOf(engineEvent);
            if (!trigger.HasValue) return false;
            switch (trigger.Value)
            {
                case AutoPauseTrigger.Bomb:
                    return Bomb;
                case AutoPauseTrigger.Fire:
                    return Fire;
                default:
                    return Vip;
            }
        }
    }
}
