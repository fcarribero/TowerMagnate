using System;
using System.Collections.Generic;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of apps/web/src/render/eventPlan.ts: what the active events draw. Every planner writes into
    /// a list the caller keeps, so a steady caller allocates nothing; lists are not cleared first.
    /// </summary>
    public static class EventPlan
    {
        public const int BlastMs = 600;
        public const int HelicopterCrossingMs = 6000;
        public const int WaterDropMs = 900;
        public const int SantaCrossingMs = 20000;

        public static readonly string[] FlameFrames = FrameIds("effects/fire/flame", 4);
        public static readonly string[] FrontFrames = FrameIds("effects/fire/front", 3);
        public static readonly string[] SmokeFrames = FrameIds("effects/smoke/puff", 4);
        public static readonly string[] RoachFrames = FrameIds("effects/roach/crawl", 3);
        public static readonly string[] BellFrames = FrameIds("events/wedding-bell/swing", 4);
        public static readonly string[] BlastFrames = FrameIds("effects/bomb/blast", 5);
        public static readonly string[] WaterFrames = FrameIds("effects/helicopter/water", 3);
        public static readonly string[] HelicopterFrames = FrameIds("effects/helicopter/fly", 3);
        public static readonly string[] SleighFrames = FrameIds("effects/santa/sleigh", 3);

        const int FlameHeight = 24;
        const int FrontHeight = 12;
        const int SmokeHeight = 15;
        const int RoachWidth = 12;
        const int RoachHeight = 8;
        /// <summary>Art pixels between a roach's feet and the bottom of the level.</summary>
        const int RoachLift = 2;
        const int RoachesPerRoom = 3;
        const int BellWidth = 48;
        const int BlastSize = 48;
        const int WaterSize = 24;
        const int HelicopterWidth = 38;
        const int HelicopterHeight = 20;
        /// <summary>Art pixels between the helicopter and the top of the level it flies over.</summary>
        const int HelicopterLift = 3;
        const int SleighWidth = 84;
        const int SleighHeight = 33;

        public const int FlameFrameMs = 140;
        public const int RoachFrameMs = 180;
        public const int BellFrameMs = 250;
        public const int HelicopterFrameMs = 80;
        public const int SleighFrameMs = 150;

        static string[] FrameIds(string prefix, int count)
        {
            var ids = new string[count];
            for (var index = 0; index < count; index++) ids[index] = prefix + "_" + (index + 1).ToString("00");
            return ids;
        }

        /// <summary>levelTop of levels.ts: world art pixels from the top of the world to the top of a level.</summary>
        public static int LevelTop(int level) => (LayoutSnapshot.LevelCount - 1 - WorldMap.LevelIndex(level)) * Metrics.FloorHeight;

        /// <summary>Math.round of JavaScript: halves round up.</summary>
        static int Round(double value) => (int)Math.Floor(value + 0.5);

        /// <summary>Math.floor of a / b for ints.</summary>
        static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);

        /// <summary>The burning spans of every active fire, from the decision or the disaster view.</summary>
        public static void FireSpansOf(IReadOnlyList<EventView> events, List<FireSpanView> into)
        {
            foreach (var view in events)
            {
                if (view.Kind == "wedding" || view.Spans == null) continue;
                foreach (var span in view.Spans) into.Add(new FireSpanView((int)span.Level, (int)span.X0, (int)span.X1, span.Out));
            }
        }

        /// <summary>Flames on every burning column, a front on the next column of each side, smoke once a level is out.</summary>
        public static void PlanFire(IReadOnlyList<FireSpanView> spans, List<EffectDrawing> into)
        {
            for (var s = 0; s < spans.Count; s++)
            {
                var span = spans[s];
                for (var column = span.X0; column <= span.X1; column++)
                {
                    into.Add(span.Out
                        ? Fire(EffectKind.Smoke, span.Level, column, SmokeHeight, SmokeFrames, FlameFrameMs * 2)
                        : Fire(EffectKind.Flame, span.Level, column, FlameHeight, FlameFrames, FlameFrameMs));
                }
                if (span.Out) continue;
                if (span.X0 - 1 >= 0 && span.X0 - 1 < Metrics.TowerWidthTiles)
                    into.Add(Fire(EffectKind.Front, span.Level, span.X0 - 1, FrontHeight, FrontFrames, FlameFrameMs));
                if (span.X1 + 1 >= 0 && span.X1 + 1 < Metrics.TowerWidthTiles)
                    into.Add(Fire(EffectKind.Front, span.Level, span.X1 + 1, FrontHeight, FrontFrames, FlameFrameMs));
            }
        }

        static EffectDrawing Fire(EffectKind kind, int level, int column, int height, string[] frames, int frameMs) => new EffectDrawing
        {
            Kind = kind,
            Level = level,
            X = column * Metrics.TileWidth,
            Y = Metrics.FloorHeight - height,
            Frames = frames,
            FrameMs = frameMs,
            Phase = column,
            Index = column,
        };

        /// <summary>Cockroaches crawling along the floor of every infested room.</summary>
        public static void PlanRoaches(IReadOnlyList<UnitVisual> units, List<EffectDrawing> into)
        {
            for (var u = 0; u < units.Count; u++)
            {
                var unit = units[u];
                if (unit.Variant != UnitVariant.Infested) continue;
                var width = unit.Width * Metrics.TileWidth;
                var spacing = FloorDiv(width, RoachesPerRoom);
                for (var roach = 0; roach < RoachesPerRoom; roach++)
                {
                    into.Add(new EffectDrawing
                    {
                        Kind = EffectKind.Roach,
                        Level = unit.Level,
                        X = unit.X * Metrics.TileWidth + roach * spacing + FloorDiv(spacing - RoachWidth, 2),
                        Y = Metrics.FloorHeight - RoachHeight - RoachLift,
                        Frames = RoachFrames,
                        FrameMs = RoachFrameMs,
                        Phase = roach,
                        Owner = unit.Id,
                        Index = roach,
                    });
                }
            }
        }

        /// <summary>The cathedral and the guest ids of the wedding, or null while no wedding is on. Allocates the set.</summary>
        public static (string Cathedral, HashSet<string> Guests)? WeddingOf(IReadOnlyList<EventView> events)
        {
            foreach (var view in events)
            {
                if (view.Kind == "wedding") return (view.Cathedral ?? "", new HashSet<string>(view.Guests ?? new List<string>()));
            }
            return null;
        }

        /// <summary>The bell swinging over the belfry of the cathedral that is hosting the wedding; nothing when the cathedral is unknown.</summary>
        public static void PlanCathedral(string cathedralId, IReadOnlyList<UnitVisual> units, List<EffectDrawing> into)
        {
            for (var u = 0; u < units.Count; u++)
            {
                var cathedral = units[u];
                if (cathedral.Id != cathedralId) continue;
                var width = cathedral.Width * Metrics.TileWidth;
                into.Add(new EffectDrawing
                {
                    Kind = EffectKind.Bell,
                    Level = cathedral.Level + Math.Max(1, cathedral.Height) - 1,
                    X = cathedral.X * Metrics.TileWidth + FloorDiv(width - BellWidth, 2),
                    Y = 0,
                    Frames = BellFrames,
                    FrameMs = BellFrameMs,
                    Phase = 0,
                    Owner = cathedralId,
                });
                return;
            }
        }

        /// <summary>The frame index a looping drawing shows at nowMs.</summary>
        public static int FrameIndexAt(in EffectDrawing drawing, double nowMs)
        {
            var tick = (long)Math.Floor(nowMs / drawing.FrameMs) + drawing.Phase;
            var count = drawing.Frames.Length;
            return (int)(((tick % count) + count) % count);
        }

        /// <summary>The frame a looping drawing shows at nowMs.</summary>
        public static string FrameAt(in EffectDrawing drawing, double nowMs) => drawing.Frames[FrameIndexAt(drawing, nowMs)];

        /// <summary>One blast sprite per four columns of every ruined range, stepping through the frames.</summary>
        public static void PlanBlast(IReadOnlyList<CellRange> cells, double elapsedMs, List<SpritePlacement> into)
        {
            if (elapsedMs < 0 || elapsedMs >= BlastMs) return;
            var frame = (int)Math.Floor(elapsedMs / BlastMs * BlastFrames.Length);
            const int columnsPerSprite = BlastSize / Metrics.TileWidth;
            for (var r = 0; r < cells.Count; r++)
            {
                var range = cells[r];
                for (var column = (int)range.X0; column <= range.X1; column += columnsPerSprite)
                {
                    into.Add(new SpritePlacement
                    {
                        Kind = PlacementKind.Blast,
                        Level = (int)range.Level,
                        X = column * Metrics.TileWidth,
                        Y = Metrics.FloorHeight - BlastSize,
                        Sprite = BlastFrames[frame],
                    });
                }
            }
        }

        /// <summary>The highest burning level's span middle, or null without spans. The first of equal levels wins.</summary>
        public static WaterTarget? WaterTargetOf(IReadOnlyList<FireSpanView> spans)
        {
            if (spans.Count == 0) return null;
            var highest = spans[0];
            for (var s = 1; s < spans.Count; s++)
            {
                if (spans[s].Level > highest.Level) highest = spans[s];
            }
            var middle = (highest.X0 + highest.X1 + 1) / 2.0 * Metrics.TileWidth;
            return new WaterTarget(highest.Level, Round(middle - WaterSize / 2.0));
        }

        static int HelicopterX(double elapsedMs)
        {
            var progress = elapsedMs / HelicopterCrossingMs;
            return Round(Metrics.WorldWidth - (Metrics.WorldWidth + HelicopterWidth) * progress);
        }

        /// <summary>When the helicopter is over the water target, in milliseconds after it enters.</summary>
        public static int WaterDropStartMs(WaterTarget target)
        {
            var progress = (Metrics.WorldWidth - target.X - (WaterSize - HelicopterWidth) / 2.0) / (Metrics.WorldWidth + HelicopterWidth);
            return Round(progress * HelicopterCrossingMs);
        }

        /// <summary>
        /// The helicopter crosses right to left one floor above the fire, or above the tower when no fire
        /// was known, and the water falls while it is overhead.
        /// </summary>
        public static void PlanHelicopter(double elapsedMs, WaterTarget? target, int towerTopLevel, List<SpritePlacement> into)
        {
            if (elapsedMs < 0 || elapsedMs >= HelicopterCrossingMs) return;
            var flightLevel = target?.Level ?? towerTopLevel;
            var frame = (int)Math.Floor(elapsedMs / HelicopterFrameMs) % HelicopterFrames.Length;
            into.Add(new SpritePlacement
            {
                Kind = PlacementKind.Helicopter,
                Sky = true,
                X = HelicopterX(elapsedMs),
                Y = LevelTop(flightLevel) - HelicopterHeight - HelicopterLift,
                Sprite = HelicopterFrames[frame],
            });
            if (target.HasValue) PlanWater(elapsedMs, target.Value, into);
        }

        /// <summary>The water of PlanHelicopter alone: it falls on the target while the helicopter is overhead.</summary>
        public static void PlanWater(double elapsedMs, WaterTarget target, List<SpritePlacement> into)
        {
            if (elapsedMs < 0 || elapsedMs >= HelicopterCrossingMs) return;
            var sinceDrop = elapsedMs - WaterDropStartMs(target);
            if (sinceDrop < 0 || sinceDrop >= WaterDropMs) return;
            into.Add(new SpritePlacement
            {
                Kind = PlacementKind.Water,
                Level = target.Level,
                X = target.X,
                Y = Metrics.FloorHeight - WaterSize,
                Sprite = WaterFrames[(int)Math.Floor(sinceDrop / WaterDropMs * WaterFrames.Length)],
            });
        }

        /// <summary>Papa Noel's sleigh from just past the right edge of the world to just past the left edge, over 20 seconds.</summary>
        public static void PlanSanta(double elapsedMs, int towerTopLevel, List<SpritePlacement> into)
        {
            if (elapsedMs < 0 || elapsedMs >= SantaCrossingMs) return;
            var progress = elapsedMs / SantaCrossingMs;
            into.Add(new SpritePlacement
            {
                Kind = PlacementKind.Santa,
                Sky = true,
                X = Round(Metrics.WorldWidth - (Metrics.WorldWidth + SleighWidth) * progress),
                Y = LevelTop(towerTopLevel) - SleighHeight - Metrics.FloorHeight,
                Sprite = SleighFrames[(int)Math.Floor(elapsedMs / SleighFrameMs) % SleighFrames.Length],
            });
        }

        /// <summary>The highest built level, at least 1 (towerTopLevelOf of eventSource.ts).</summary>
        public static int TowerTopLevel(LayoutSnapshot? layout)
        {
            var top = 1;
            if (layout == null) return top;
            for (var index = layout.Rows.Length - 1; index >= 0; index--)
            {
                if (layout.Rows[index] == null) continue;
                return Math.Max(top, WorldMap.LevelOfIndex(index));
            }
            return top;
        }
    }
}
