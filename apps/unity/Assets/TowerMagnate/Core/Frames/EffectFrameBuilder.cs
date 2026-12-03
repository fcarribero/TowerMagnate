using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Fills a render frame's looping event effects from the event views and the layout, on the
    /// simulation thread, with the people fill: the wedding tint rides on the people records, so the
    /// bell and the tint come from one read, and a copied frame keeps both. A looping effect's frame
    /// is worked out by the shader from the animation clock alone (EffectRecord), so copies and
    /// fills show the same frame at the same moment and the loops never jump.
    /// </summary>
    public static class EffectFrameBuilder
    {
        public const string EffectsAtlas = "effects";
        public const string EventsAtlas = "events";
        const int FirstCapacity = 64;

        /// <summary>Lists and sprites reused across calls; one per thread, as PeopleFrameBuilder keeps its own.</summary>
        [ThreadStatic] static Scratch? scratch;

        public static void Fill(RenderFrame back, EventViews events, LayoutSnapshot layout, AtlasCatalog catalog)
        {
            var work = scratch;
            if (work == null || !ReferenceEquals(work.Catalog, catalog)) scratch = work = new Scratch(catalog);
            var drawings = work.Drawings;
            drawings.Clear();
            EventPlan.PlanFire(events.Spans, drawings);
            EventPlan.PlanRoaches(layout.Units, drawings);
            if (events.Cathedral != null) EventPlan.PlanCathedral(events.Cathedral, layout.Units, drawings);

            var count = drawings.Count;
            if (back.Effects.Length < count)
            {
                var size = Math.Max(FirstCapacity, back.Effects.Length);
                while (size < count) size *= 2;
                back.Effects = new QuadInstance[size];
            }
            var written = 0;
            for (var index = 0; index < count; index++)
            {
                if (!work.InEventsAtlas(drawings[index].Kind)) back.Effects[written++] = work.Record(drawings[index]);
            }
            back.EffectSplit = written;
            for (var index = 0; index < count; index++)
            {
                if (work.InEventsAtlas(drawings[index].Kind)) back.Effects[written++] = work.Record(drawings[index]);
            }
            back.EffectCount = written;
            back.Water = EventPlan.WaterTargetOf(events.Spans);
            back.TowerTopLevel = EventPlan.TowerTopLevel(layout);
        }

        /// <summary>Copies the effects of `last` into `back`, for a publish between two fills. Grows `back.Effects` by doubling only.</summary>
        public static void Reuse(RenderFrame back, RenderFrame last)
        {
            var count = last.EffectCount;
            if (back.Effects.Length < count)
            {
                var size = Math.Max(FirstCapacity, back.Effects.Length);
                while (size < count) size *= 2;
                back.Effects = new QuadInstance[size];
            }
            Array.Copy(last.Effects, back.Effects, count);
            back.EffectCount = count;
            back.EffectSplit = last.EffectSplit;
            back.Water = last.Water;
            back.TowerTopLevel = last.TowerTopLevel;
        }

        /// <summary>A frame without effects: no tower or no atlas catalog.</summary>
        public static void None(RenderFrame back)
        {
            back.EffectCount = 0;
            back.EffectSplit = 0;
            back.Water = null;
            back.TowerTopLevel = 1;
        }

        /// <summary>The first frame of each effect kind in the catalog, with its size.</summary>
        sealed class Scratch
        {
            public readonly AtlasCatalog Catalog;
            public readonly List<EffectDrawing> Drawings = new List<EffectDrawing>();
            readonly SpriteRef[] firsts = new SpriteRef[5];
            readonly PixelRect[] sizes = new PixelRect[5];
            readonly bool[] inEvents = new bool[5];

            public Scratch(AtlasCatalog catalog)
            {
                Catalog = catalog;
                Resolve(EffectKind.Flame, EventPlan.FlameFrames);
                Resolve(EffectKind.Front, EventPlan.FrontFrames);
                Resolve(EffectKind.Smoke, EventPlan.SmokeFrames);
                Resolve(EffectKind.Roach, EventPlan.RoachFrames);
                Resolve(EffectKind.Bell, EventPlan.BellFrames);
            }

            /// <summary>Finds a kind's frames, which the shader steps through as consecutive sprites of one atlas.</summary>
            void Resolve(EffectKind kind, string[] frames)
            {
                var first = Catalog.Find(frames[0]);
                if (first.IsNone) throw new InvalidOperationException("The sprite " + frames[0] + " is missing");
                for (var index = 1; index < frames.Length; index++)
                {
                    var next = Catalog.Find(frames[index]);
                    if (next.Atlas != first.Atlas || next.Index != first.Index + index)
                        throw new InvalidOperationException("The frames of " + frames[0] + " do not follow each other in the atlas");
                }
                var atlas = Catalog.AtlasName(first.Atlas);
                if (atlas != EffectsAtlas && atlas != EventsAtlas) throw new InvalidOperationException(frames[0] + " is in the " + atlas + " atlas");
                firsts[(int)kind] = first;
                sizes[(int)kind] = Catalog.PixelsOf(first);
                inEvents[(int)kind] = atlas == EventsAtlas;
            }

            public bool InEventsAtlas(EffectKind kind) => inEvents[(int)kind];

            /// <summary>The drawing on its level at EffectRecord.Z, its sprite at its art size.</summary>
            public QuadInstance Record(in EffectDrawing drawing)
            {
                var kind = (int)drawing.Kind;
                var size = sizes[kind];
                var levelTop = WorldMap.FloorY(drawing.Level) + WorldMap.FloorHeight;
                var origin = new Vec3(drawing.X * WorldMap.ArtPixel, levelTop - (drawing.Y + size.H) * WorldMap.ArtPixel, EffectRecord.Z);
                return EffectRecord.Looping(origin, new Vec2(size.W * WorldMap.ArtPixel, size.H * WorldMap.ArtPixel), firsts[kind].Index, drawing.Frames.Length, drawing.FrameMs, drawing.Phase);
            }
        }
    }
}
