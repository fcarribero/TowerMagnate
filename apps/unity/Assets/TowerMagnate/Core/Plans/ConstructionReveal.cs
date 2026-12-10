using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of apps/web/src/render/constructionReveal.ts: how a new build rises from the floor. The
    /// site reveal runs in TowerQuad.shader, which repeats BuildProgress, StaggerFor and
    /// RevealedHeight; these are the reference it is checked against.
    /// </summary>
    public static class ConstructionReveal
    {
        /// <summary>How long one tile or unit takes to rise from the floor to its full height.</summary>
        public const int BuildMs = 700;
        /// <summary>Delay between neighbouring tiles of a run, so the run builds as a wave.</summary>
        public const int BuildStaggerMs = 24;
        /// <summary>The wave never takes longer than this from its first tile to its last.</summary>
        public const int MaxStaggerMs = 500;
        /// <summary>The reveal grows in steps of this many pixels, which keeps the pixel art look.</summary>
        public const int RevealStep = 3;

        /// <summary>
        /// The period of the reveal clock: StartMs and the shader's _RevealMs are AnimationClock ms
        /// modulo this, so a float keeps 0.5 ms precision however long the game runs. A reveal lasts
        /// at most BuildMs + MaxStaggerMs and is taken off its quad once it ends, far inside one period.
        /// </summary>
        public const double ClockPeriodMs = AnimationClock.WrapMs;

        public const uint BuildEdgeColor = 0xffd400;
        public const int BuildEdgeHeight = 3;

        /// <summary>0 to 1 over BuildMs, easing out so a building starts fast and settles.</summary>
        public static double BuildProgress(double elapsedMs)
        {
            var t = Math.Min(Math.Max(elapsedMs / BuildMs, 0), 1);
            return 1 - (1 - t) * (1 - t);
        }

        /// <summary>Delay between the tiles of a run of length tiles.</summary>
        public static double StaggerFor(int length) =>
            length <= 1 ? 0 : Math.Min(BuildStaggerMs, MaxStaggerMs / (double)(length - 1));

        /// <summary>Unwrapped AnimationClock ms on the reveal clock, as StartMs and _RevealMs carry them.</summary>
        public static float WrapClock(double ms) => (float)(ms - ClockPeriodMs * Math.Floor(ms / ClockPeriodMs));

        /// <summary>Elapsed ms from a wrapped start to a wrapped now, as TowerQuad.shader takes it: modulo the period.</summary>
        public static float ElapsedMs(float nowMs, float startMs)
        {
            var elapsed = nowMs - startMs;
            return elapsed < 0 ? elapsed + (float)ClockPeriodMs : elapsed;
        }

        /// <summary>Time from the start of a run's reveal to the end of its last tile.</summary>
        public static double RunDurationMs(int length) => BuildMs + StaggerFor(length) * Math.Max(length - 1, 0);

        /// <summary>The visible height of a thing height pixels tall at a progress, in whole steps.</summary>
        public static int RevealedHeight(int height, double progress)
        {
            if (progress >= 1) return height;
            return Math.Min((int)Math.Floor(height * progress / RevealStep) * RevealStep, height);
        }

        /// <summary>Adds the runs of consecutive columns of sorted column numbers to into.</summary>
        public static void ColumnRuns(IReadOnlyList<int> columns, List<(int From, int To)> into)
        {
            var start = into.Count;
            foreach (var column in columns)
            {
                if (into.Count > start && into[into.Count - 1].To + 1 == column)
                {
                    into[into.Count - 1] = (into[into.Count - 1].From, column);
                }
                else
                {
                    into.Add((column, column));
                }
            }
        }
    }
}
