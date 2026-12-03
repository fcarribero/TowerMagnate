using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// One box drawn by TowerBox.shader: 48 bytes, matched by BoxInstance in TowerCommon.hlsl. The
    /// sprite goes on the faces named by the face mask, anchored at the bottom left of each face and
    /// repeated every sprite width and height. Every other face takes SideColor.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BoxInstance
    {
        /// <summary>The sprite index that means "no sprite": the faces use SideColor. SpriteRef.None maps to it.</summary>
        public const uint NoSprite = 0xFFFFFFFF;

        /// <summary>The front face is not drawn and the box is seen from inside: back wall, side walls, floor and ceiling.</summary>
        public const uint OpenFront = 1u << 0;
        /// <summary>Lit pixels of the night sprite glow (Task 28).</summary>
        public const uint NightEmissive = 1u << 1;
        /// <summary>The back face takes SideColor even when it is in the face mask.</summary>
        public const uint FlatBack = 1u << 2;
        /// <summary>
        /// A closed box seen from outside (slabs, edges, roofs). Reserved: the shader does not read it,
        /// because a box without OpenFront is drawn closed and faces outside the mask take SideColor anyway.
        /// </summary>
        public const uint ClosedSolid = 1u << 3;

        public const int FaceFront = 0;
        public const int FaceBack = 1;
        public const int FaceLeft = 2;
        public const int FaceRight = 3;
        public const int FaceTop = 4;
        public const int FaceBottom = 5;

        /// <summary>World units; z from 0 (front) to 3 (back) for rooms.</summary>
        public Vec3 Min;
        public Vec3 Max;
        /// <summary>Index in the batch's atlas rect buffer, or NoSprite.</summary>
        public uint BackSprite;
        /// <summary>Same atlas; equals BackSprite when there is no night variant.</summary>
        public uint NightSprite;
        /// <summary>RGBA8, red in the low byte, sRGB: side walls, floor and ceiling.</summary>
        public uint SideColor;
        /// <summary>Bit 0 open front, bit 1 night emissive, bit 2 flat back, bit 3 closed solid, bits 8-15 sprite face mask.</summary>
        public uint Flags;
        public uint Pad0;
        public uint Pad1;

        /// <summary>The face mask bit of a face (FaceFront to FaceBottom).</summary>
        public static uint SpriteOn(int face) => 1u << (8 + face);

        /// <summary>Packs an sRGB color as RGBA8 with red in the low byte.</summary>
        public static uint Rgba(byte r, byte g, byte b, byte a = 255) => r | ((uint)g << 8) | ((uint)b << 16) | ((uint)a << 24);
    }

    /// <summary>One quad drawn by TowerQuad.shader: 36 bytes, matched by QuadInstance in TowerCommon.hlsl. It faces -z.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct QuadInstance
    {
        public const uint FlipX = 1u << 0;

        /// <summary>Bottom-left corner, world units.</summary>
        public Vec3 Origin;
        /// <summary>World units (art pixels times 0.125).</summary>
        public Vec2 Size;
        /// <summary>Index in the batch's atlas rect buffer.</summary>
        public uint Sprite;
        /// <summary>RGBA8 multiply, red in the low byte.</summary>
        public uint Tint;
        /// <summary>Bit 0 flip X, bits 8-15 frame count, bits 16-31 frame length in 10 ms units (animated quads, Task 27).</summary>
        public uint Flags;
        /// <summary>Animation start on the _AnimMs clock; 0 for static quads.</summary>
        public float StartMs;
    }
}
