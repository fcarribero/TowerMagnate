using System;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>Where "Avanzar hasta..." runs the game to.</summary>
    public enum SkipTarget
    {
        /// <summary>The next 07:00.</summary>
        Tomorrow7,
        /// <summary>The next Monday 00:00.</summary>
        NextMonday,
        /// <summary>The first event that ends a skip.</summary>
        NextEvent,
    }

    /// <summary>
    /// A skip ahead, after the web's skipAhead.ts and useSkipAhead.ts: the game runs at x20 until
    /// the end step or the first event that ends a skip, then goes back to the speed the player
    /// had. Tick and OnEvent return that speed when the skip ends, else null. The caller ends a
    /// skip with Cancel when the player picks a speed or pauses.
    /// </summary>
    public sealed class SkipAhead
    {
        /// <summary>The speed index a skip runs at (x20).</summary>
        public const int SkipSpeed = GameSpeeds.Fastest;

        const double StepsPerDay = 24 * Calendar.StepsPerHour;
        const double StepsPerWeek = 7 * StepsPerDay;
        const double MorningStep = 7 * Calendar.StepsPerHour;

        double? endStep;

        public bool Running { get; private set; }

        /// <summary>The target of the running skip, or of the last one.</summary>
        public SkipTarget Target { get; private set; }

        /// <summary>The speed index (1 to 5) the skip goes back to.</summary>
        public int Previous { get; private set; } = GameSpeeds.Slowest;

        /// <summary>
        /// The step a skip ends at, always after step: the next 07:00 or the next Monday 00:00
        /// (step 0 is a Monday). Null for a skip that ends on the next event.
        /// </summary>
        public static double? EndStep(SkipTarget target, double step)
        {
            switch (target)
            {
                case SkipTarget.Tomorrow7:
                    var today = Math.Floor(step / StepsPerDay) * StepsPerDay + MorningStep;
                    return today > step ? today : today + StepsPerDay;
                case SkipTarget.NextMonday:
                    return (Math.Floor(step / StepsPerWeek) + 1) * StepsPerWeek;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Whether an event ends any skip: a decision, new stars, a disaster, the wedding, an alert
        /// notice, or a notice the automatic pause knows about, whether or not it is turned on.
        /// </summary>
        public static bool EndsSkip(EngineEvent engineEvent)
        {
            switch (engineEvent)
            {
                case DecisionOpenedEvent _:
                case StarsChangedEvent _:
                case DisasterEvent _:
                case WeddingCompletedEvent _:
                    return true;
                case NewsEvent news:
                    return IsAlert(news.Key) || AutoPause.TriggerOf(news) != null;
                default:
                    return false;
            }
        }

        static bool IsAlert(string key) => NewsRules.Rules.TryGetValue(key, out var rule) && rule != null && rule.Alert;

        /// <summary>
        /// Starts a skip at this step; currentSpeed (1 to 5) is the speed to go back to. A skip
        /// started while another runs keeps the first one's speed to go back to.
        /// </summary>
        public void Start(SkipTarget target, double step, int currentSpeed)
        {
            if (!Running) Previous = Math.Max(GameSpeeds.Slowest, Math.Min(GameSpeeds.Fastest, currentSpeed));
            Target = target;
            endStep = EndStep(target, step);
            Running = true;
        }

        /// <summary>The speed to set when the step reached the end step, else null.</summary>
        public int? Tick(double step)
        {
            if (!Running || !endStep.HasValue || step < endStep.Value) return null;
            return Finish();
        }

        /// <summary>The speed to set when the event ends the skip, else null.</summary>
        public int? OnEvent(EngineEvent engineEvent)
        {
            if (!Running || !EndsSkip(engineEvent)) return null;
            return Finish();
        }

        /// <summary>Stops the skip without a speed to go back to.</summary>
        public void Cancel()
        {
            Running = false;
            endStep = null;
        }

        int Finish()
        {
            Cancel();
            return Previous;
        }
    }
}
