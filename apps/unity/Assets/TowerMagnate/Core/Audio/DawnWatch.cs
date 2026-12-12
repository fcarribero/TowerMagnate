using System;
using EngineClock = TowerMagnate.Engine.Clock;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Finds the frame where the game clock passes 6:00 (the dawn sound). Counts the 6:00 marks up to
    /// each frame's step and answers true when the count grows. The first frame of a tower, a step that
    /// goes back and a frame that is not running never sound, so loading a tower or jumping the clock
    /// back does not play it; a frame that skips several mornings sounds once.
    /// </summary>
    public sealed class DawnWatch
    {
        public const double DawnHour = 6;

        const double StepsPerHour = EngineClock.StepsPerDay / 24;

        double lastMark;
        int epoch;
        bool hasPrevious;

        public bool Passed(RenderFrame frame)
        {
            var mark = Math.Floor((frame.Step - DawnHour * StepsPerHour) / EngineClock.StepsPerDay);
            var passed = hasPrevious && epoch == frame.TowerEpoch && frame.Phase == HostPhase.Running && mark > lastMark;
            lastMark = mark;
            epoch = frame.TowerEpoch;
            hasPrevious = true;
            return passed;
        }
    }
}
