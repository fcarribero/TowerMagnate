using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One look as the people shaders read it. The colors are RGB8; each frame field is the index of
    /// the subject's stand frame in the people rect buffer, and walk_01, walk_02, idle_01 and idle_02
    /// follow at +1 to +4.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PersonLookGpu
    {
        public uint skin, hair, shirt, pants;
        public float scaleX, scaleY;
        public uint pantsFrame, shirtFrame, skinFrame, hairFrame, fixedFrame;
        public uint pad;
    }
}
