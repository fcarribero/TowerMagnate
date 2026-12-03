namespace TowerMagnate.Client.Core
{
    public enum EffectKind : byte
    {
        Flame,
        Front,
        Smoke,
        Roach,
        Bell,
    }

    /// <summary>
    /// One looping sprite of an event (EffectDrawing of eventPlan.ts), placed on a level. X is world
    /// art pixels from the left edge; Y is art pixels down from the top of the level, negative above it.
    /// Frames is one of EventPlan's shared frame lists, so a drawing allocates nothing.
    /// </summary>
    public struct EffectDrawing
    {
        public EffectKind Kind;
        public int Level;
        public int X;
        public int Y;
        public string[] Frames;
        public int FrameMs;
        /// <summary>Frames to skip, so neighbours do not move in step.</summary>
        public int Phase;
        /// <summary>The unit a roach or the bell belongs to; null for fire.</summary>
        public string? Owner;
        /// <summary>The column of a flame, front or smoke; the roach number in its room.</summary>
        public int Index;

        /// <summary>The key of eventPlan.ts, for tests: flame:level:column, roach:unit:n, bell:unit. Allocates.</summary>
        public string Key => Kind switch
        {
            EffectKind.Flame => "flame:" + Level + ":" + Index,
            EffectKind.Front => "front:" + Level + ":" + Index,
            EffectKind.Smoke => "smoke:" + Level + ":" + Index,
            EffectKind.Roach => "roach:" + Owner + ":" + Index,
            _ => "bell:" + Owner,
        };
    }
}
