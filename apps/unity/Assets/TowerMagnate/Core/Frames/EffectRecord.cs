using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// An event effect as TowerQuad.shader draws it: a QuadInstance, with no field added. A looping
    /// effect (fire, smoke, roaches, the wedding bell) is an animated quad: Flags holds its frame count
    /// in bits 8-15 and its frame length in 10 ms units in bits 16-31, Sprite its first frame (the
    /// frames follow it in the atlas), and StartMs the moment its frame 0 began on the wrapped
    /// _AnimMs clock. The shader shows frame floor(elapsed / length) mod count, with elapsed taken
    /// modulo AnimationClock.WrapMs as a site reveal's is (ConstructionReveal.ElapsedMs). A transient
    /// effect (blast, water, helicopter, Santa) is a still quad whose sprite the main thread picks each frame.
    /// Every effect quad carries QuadInstance.Unlit: the web draws the event layer at its art colors.
    /// </summary>
    public static class EffectRecord
    {
        public const int FrameCountShift = 8;
        public const int FrameLengthShift = 16;
        public const int FrameLengthUnitMs = 10;

        /// <summary>The depth of the effects on the tower: in front of the rooms, behind the overlay checker (-1).</summary>
        public const float Z = -0.6f;
        /// <summary>The helicopter flies just in front of the effects, over the fire it waters (eventLayer.ts).</summary>
        public const float HelicopterZ = -0.65f;
        /// <summary>The sky layer Santa flies on, scaled by CityLayout.PlaneScale.</summary>
        public const float SkyZ = 1500f;
        /// <summary>No multiply.</summary>
        public const uint White = 0xFFFFFFFF;

        /// <summary>
        /// A looping effect whose frame 0 began phase frames before the clock's 0, so it shows frame
        /// (floor(now / frameMs) + phase) mod count, as frameAt of eventPlan.ts.
        /// </summary>
        public static QuadInstance Looping(Vec3 origin, Vec2 size, uint firstSprite, int frameCount, int frameMs, int phase)
        {
            if (frameCount < 1 || frameCount > 255) throw new ArgumentOutOfRangeException(nameof(frameCount));
            if (frameMs <= 0 || frameMs % FrameLengthUnitMs != 0 || frameMs / FrameLengthUnitMs > 0xFFFF) throw new ArgumentOutOfRangeException(nameof(frameMs));
            return new QuadInstance
            {
                Origin = origin,
                Size = size,
                Sprite = firstSprite,
                Tint = White,
                Flags = QuadInstance.Unlit | ((uint)frameCount << FrameCountShift) | ((uint)(frameMs / FrameLengthUnitMs) << FrameLengthShift),
                StartMs = ConstructionReveal.WrapClock(-(double)phase * frameMs),
            };
        }

        /// <summary>A quad that shows one sprite.</summary>
        public static QuadInstance Still(Vec3 origin, Vec2 size, uint sprite) =>
            new QuadInstance { Origin = origin, Size = size, Sprite = sprite, Tint = White, Flags = QuadInstance.Unlit };

        /// <summary>The top of the world, where levelTop of the web counts its pixels down from.</summary>
        static float WorldTopY => WorldMap.FloorYOfIndex(LayoutSnapshot.LevelCount);

        /// <summary>
        /// The still quad of a transient placement whose sprite is `sprite`, `pixels` in size. Blasts and
        /// water sit on their level at Z. The helicopter flies in the tower plane at HelicopterZ, at its
        /// place above the level it is over, as eventLayer.ts draws it. Santa flies on the sky layer at
        /// SkyZ, pushed back along the camera's ray through its place on the tower front and scaled by
        /// CityLayout.PlaneScale, so it keeps its art size and screen place and the tower hides it.
        /// </summary>
        public static QuadInstance Transient(in SpritePlacement placement, uint sprite, PixelRect pixels, Vec2 cameraCenter, float focusDistance)
        {
            var width = pixels.W * WorldMap.ArtPixel;
            var height = pixels.H * WorldMap.ArtPixel;
            var x = placement.X * WorldMap.ArtPixel;
            if (!placement.Sky)
            {
                var levelTop = WorldMap.FloorY(placement.Level) + WorldMap.FloorHeight;
                return Still(new Vec3(x, levelTop - placement.Y * WorldMap.ArtPixel - height, Z), new Vec2(width, height), sprite);
            }
            var bottom = WorldTopY - placement.Y * WorldMap.ArtPixel - height;
            if (placement.Kind != PlacementKind.Santa) return Still(new Vec3(x, bottom, HelicopterZ), new Vec2(width, height), sprite);
            var scale = CityLayout.PlaneScale(SkyZ, focusDistance);
            var origin = new Vec3(cameraCenter.X + (x - cameraCenter.X) * scale, cameraCenter.Y + (bottom - cameraCenter.Y) * scale, SkyZ);
            return Still(origin, new Vec2(width * scale, height * scale), sprite);
        }

        public static int FrameCount(in QuadInstance quad) => (int)((quad.Flags >> FrameCountShift) & 0xFF);

        /// <summary>
        /// The frame (0 to count - 1) an animated quad shows at animMs on the wrapped clock, as the
        /// shader works it out in floats; 0 for a still quad.
        /// </summary>
        public static int FrameAt(in QuadInstance quad, float animMs)
        {
            var count = FrameCount(quad);
            if (count == 0 || (quad.Flags & QuadInstance.Reveal) != 0) return 0;
            var length = (float)((quad.Flags >> FrameLengthShift) * FrameLengthUnitMs);
            var elapsed = ConstructionReveal.ElapsedMs(animMs, quad.StartMs);
            return (int)((uint)Math.Floor(elapsed / length) % (uint)count);
        }
    }
}
