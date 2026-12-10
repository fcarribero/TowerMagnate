using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>How far a construction site is drawn: BuildStage of constructionStages.ts.</summary>
    public readonly struct BuildStage
    {
        /// <summary>0 is the bare site; later indexes are the scaffolded unit, each showing more of it.</summary>
        public readonly int Index;
        /// <summary>Share of the unit's height already built, from the bottom, 0 to 1.</summary>
        public readonly double Built;

        public BuildStage(int index, double built)
        {
            Index = index;
            Built = built;
        }
    }

    /// <summary>A rectangle of a building site in art pixels, y down, with its 0xRRGGBB color: SiteRect of constructionStages.ts.</summary>
    public readonly struct SiteRect
    {
        public readonly int X, Y, W, H;
        public readonly uint Color;

        public SiteRect(int x, int y, int w, int h, uint color)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
            Color = color;
        }
    }

    /// <summary>Port of apps/web/src/render/constructionStages.ts: the stages of a site and its fence, crane and scaffolding.</summary>
    public static class ConstructionStages
    {
        /// <summary>Below this percent the site is only a marked zone with a fence and a crane.</summary>
        public const int BareSitePercent = 8;
        /// <summary>The unit is revealed in steps of this many percent, so it is redrawn rarely.</summary>
        public const int StagePercent = 4;

        public const uint Ground = 0x6b5a45;
        public const uint Pole = 0x9a9a9a;
        public const uint Plank = 0xc9a063;
        public const uint TapeYellow = 0xffd400;
        public const uint TapeBlack = 0x111111;
        public const uint Crane = 0xe8892b;
        const int PoleGap = 36;
        const int PlankGap = 15;
        const int TapeBlock = 6;
        /// <summary>Art pixels of the dirt strip, the tape, the pole and plank thickness, the fence post gap and the scaffold over the built top.</summary>
        const int Dirt = 5;
        const int Tape = 5;
        const int Bar = 3;
        const int FenceGap = 24;
        const int TapeLowest = 9;
        const int ScaffoldOver = 9;

        /// <summary>
        /// What a site looks like at percent built (0 to 100): a marked zone first, then the empty unit
        /// rising behind scaffolding. At 100 the site is a unit and has no stage.
        /// </summary>
        public static BuildStage? BuildStageFor(int percent)
        {
            if (percent >= 100) return null;
            if (percent < BareSitePercent) return new BuildStage(0, 0);
            var step = (int)Math.Floor(percent / (double)StagePercent);
            return new BuildStage(step, Math.Min(step * StagePercent / 100.0, 0.96));
        }

        /// <summary>The stage index at a percent, -1 when the site is done.</summary>
        public static int StageIndexOf(int percent) => BuildStageFor(percent)?.Index ?? -1;

        /// <summary>The art pixels of a box of height pixels a stage shows built, from the bottom: what the web masks the unit sprite to.</summary>
        public static int BuiltPixels(BuildStage stage, int height) => Round(height * stage.Built);

        /// <summary>
        /// Adds the rectangles of the building site over a unit box (x, y the top left, y down): a dirt
        /// strip, then a fence with hazard tape and a small crane while the site is bare, and
        /// scaffolding up to the built height after.
        /// </summary>
        public static void SiteRects(BuildStage stage, int x, int y, int width, int height, List<SiteRect> into)
        {
            var bottom = y + height;
            into.Add(new SiteRect(x, bottom - Dirt, width, Dirt, Ground));
            if (stage.Index == 0)
            {
                var tapeY = bottom - Math.Max(Round(height * 0.3), TapeLowest);
                for (var at = 0; at < width; at += TapeBlock)
                {
                    into.Add(new SiteRect(x + at, tapeY, Math.Min(TapeBlock, width - at), Tape, (at / TapeBlock) % 2 == 0 ? TapeYellow : TapeBlack));
                }
                for (var at = 0; at < width; at += FenceGap)
                {
                    into.Add(new SiteRect(x + at, tapeY, Bar, bottom - Dirt - tapeY, Crane));
                }
                var craneX = x + Round(width * 0.25);
                var craneTop = y + Round(height * 0.15);
                into.Add(new SiteRect(craneX, craneTop, Bar, bottom - Dirt - craneTop, Crane));
                into.Add(new SiteRect(craneX, craneTop, Round(width * 0.4), Bar, Crane));
                return;
            }
            var builtTop = bottom - BuiltPixels(stage, height);
            var scaffoldTop = Math.Max(y, builtTop - ScaffoldOver);
            // The poles in the order a Set of x, x + width - Bar and the gaps keeps them, without repeats.
            var poleHeight = bottom - Dirt - scaffoldTop;
            var right = x + width - Bar;
            into.Add(new SiteRect(x, scaffoldTop, Bar, poleHeight, Pole));
            if (right != x) into.Add(new SiteRect(right, scaffoldTop, Bar, poleHeight, Pole));
            for (var at = PoleGap; at < width - Bar; at += PoleGap)
            {
                if (x + at != right) into.Add(new SiteRect(x + at, scaffoldTop, Bar, poleHeight, Pole));
            }
            for (var at = bottom - Dirt - PlankGap; at >= scaffoldTop; at -= PlankGap)
            {
                into.Add(new SiteRect(x, at, width, Bar, Plank));
            }
        }

        /// <summary>Math.round of JavaScript: halves round up.</summary>
        static int Round(double value) => (int)Math.Floor(value + 0.5);
    }
}
