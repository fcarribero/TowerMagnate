using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Which frame of a person's sprite People.shader draws, as an offset from the stand frame
    /// (AtlasCatalog's people frame order: stand, walk_01, walk_02, idle_01, idle_02). The C#
    /// reference for PeopleFrames.hlsl, checked against it by PersonFramesShaderTests.
    /// </summary>
    public static class PersonFrames
    {
        public const int Stand = 0;
        public const int Walk = 1;
        public const int Idle = 3;
        /// <summary>IDLE_FRAME_MS in peopleLayer.ts.</summary>
        public const double IdleFrameMs = 500;

        /// <summary>
        /// A walker shows walk_01 or walk_02 by the column it is drawn at, as floorSprite does with
        /// floor(column * 2) % 2, so the legs move with the distance walked. Someone standing still
        /// alternates the idle frames on the animation clock, each person from their own phase.
        /// </summary>
        public static int Frame(bool walking, bool idle, double column, double animMs, uint id)
        {
            // Columns left of 0 count as 0: the TypeScript would give frame 0 there, which is no walk frame.
            if (walking) return Walk + (int)(Math.Floor(Math.Max(column, 0) * 2) % 2);
            if (idle) return Idle + (int)(((long)Math.Floor(animMs / IdleFrameMs) + IdlePhase(id)) % 2);
            return Stand;
        }

        /// <summary>idlePhase of peopleLayer.ts over "p" + id.</summary>
        public static int IdlePhase(uint id)
        {
            // The decimal digits of id, most significant first, without making a string.
            var hash = 'p' % 1009;
            uint place = 1;
            while (id / place >= 10) place *= 10;
            for (; place > 0; place /= 10) hash = (hash * 31 + '0' + (int)(id / place % 10)) % 1009;
            return hash;
        }
    }
}
