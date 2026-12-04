using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>How a site's newest stage rises: from StartMs on the reveal clock, over the pixels shown before it.</summary>
    public readonly struct SiteReveal
    {
        /// <summary>No reveal: the stage is drawn whole.</summary>
        public static readonly SiteReveal None = new SiteReveal(float.NaN, 0);

        /// <summary>AnimationClock.NowMs when the stage was first built into a chunk, wrapped by ConstructionReveal.WrapClock; NaN for none.</summary>
        public readonly float StartMs;
        /// <summary>Art pixels of the unit already shown by the stage before, which do not rise again.</summary>
        public readonly int ShownBefore;

        public SiteReveal(float startMs, int shownBefore)
        {
            StartMs = startMs;
            ShownBefore = shownBefore;
        }

        public bool IsNone => float.IsNaN(StartMs);
    }

    /// <summary>
    /// A construction site as unitLayer.ts draws it: the unit's sprite on the back wall, cut to the
    /// share its stage has built (ConstructionStages.BuiltPixels), and the site rectangles (dirt,
    /// fence, crane, scaffolding) as flat quads between the wall and the people inside. A stage that was just reached
    /// rises in TowerQuad.shader as constructionReveal.ts reveals a run, with the yellow build edge on
    /// top, from the reveal's start; the CPU does nothing per frame. Simulation thread; each thread
    /// reuses its own rectangle list.
    /// </summary>
    public static class SiteGeometry
    {
        /// <summary>
        /// The wall's Sprite: the day sprite, with the night sprite packed above it (QuadInstance.NightSprite)
        /// when it is another sprite of the same atlas, as unitLayer.ts shows the _night sprite of a site
        /// after dark.
        /// </summary>
        internal static uint WallSprite(UnitSprites sprites, out bool night)
        {
            night = !sprites.Night.IsNone && sprites.Night.Atlas == sprites.Day.Atlas && sprites.Night.Index != sprites.Day.Index;
            return night ? sprites.Day.Index | ((uint)sprites.Night.Index << QuadInstance.NightSpriteShift) : sprites.Day.Index;
        }

        /// <summary>The back wall of a site, just in front of the floor's own back wall at z = 3.</summary>
        public const float WallZ = StructureGeometry.BackZ - 0.01f;

        /// <summary>
        /// The dirt, fence, crane and scaffolding: behind the people inside the site (z = 1 in
        /// PeopleCommon.hlsl), as the web draws the people layer over the units, and in front of the wall.
        /// </summary>
        public const float RectZ = 2f;

        const float Px = WorldMap.ArtPixel;
        const uint White = 0xFFFFFFFF;

        [ThreadStatic] static List<SiteRect>? rects;

        public static void Add(SiteVisual site, UnitSprites sprites, ChunkAccumulator into, SiteReveal reveal)
        {
            var catalog = into.Catalog ?? throw new InvalidOperationException("ChunkAccumulator.Catalog is not set");
            var found = ConstructionStages.BuildStageFor(site.Percent);
            if (found == null) return;
            var stage = found.Value;
            var levelIndex = WorldMap.LevelIndex(site.Level);
            var floorY = WorldMap.FloorY(site.Level);
            var widthPixels = site.Width * Metrics.TileWidth;
            var heightPixels = site.Height * Metrics.FloorHeight;

            var built = ConstructionStages.BuiltPixels(stage, heightPixels);
            if (stage.Index > 0 && built > 0)
            {
                var wall = new QuadInstance
                {
                    Origin = new Vec3(site.X, floorY, WallZ),
                    Size = new Vec2(site.Width, built * Px),
                    Tint = White,
                    Flags = QuadInstance.Cropped,
                };
                if (!reveal.IsNone)
                {
                    wall.Flags |= QuadInstance.Reveal | ((uint)Math.Min(Math.Max(reveal.ShownBefore, 0), built) << QuadInstance.RevealShownShift);
                    wall.StartMs = reveal.StartMs;
                }
                int atlas;
                if (sprites.Day.IsNone)
                {
                    var flat = FrontMarks.FlatSprite(catalog);
                    atlas = flat.Atlas;
                    wall.Sprite = flat.Index;
                    wall.Tint = sprites.FlatColor;
                    wall.Flags |= QuadInstance.Flat;
                }
                else
                {
                    atlas = sprites.Day.Atlas;
                    wall.Sprite = WallSprite(sprites, out var night);
                    if (night) wall.Flags |= QuadInstance.NightSprite;
                }
                if (atlas != ushort.MaxValue) into.AddQuad(levelIndex, atlas, ChunkBatch.LayerQuad, wall);
            }

            var scaffold = FrontMarks.FlatSprite(catalog);
            if (scaffold.IsNone) return;
            var list = rects ??= new List<SiteRect>();
            list.Clear();
            ConstructionStages.SiteRects(stage, site.X * Metrics.TileWidth, 0, widthPixels, heightPixels, list);
            foreach (var rect in list)
            {
                into.AddQuad(levelIndex, scaffold.Atlas, ChunkBatch.LayerQuad, new QuadInstance
                {
                    // The rectangles are y down from the top of the footprint.
                    Origin = new Vec3(rect.X * Px, floorY + (heightPixels - rect.Y - rect.H) * Px, RectZ),
                    Size = new Vec2(rect.W * Px, rect.H * Px),
                    Sprite = scaffold.Index,
                    Tint = BoxInstance.Rgba((byte)(rect.Color >> 16), (byte)(rect.Color >> 8), (byte)rect.Color),
                    Flags = QuadInstance.Flat,
                });
            }
        }
    }
}
