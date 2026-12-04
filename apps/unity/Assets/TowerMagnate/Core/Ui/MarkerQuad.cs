using System.Runtime.InteropServices;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// One flat quad drawn by MarkerRenderer in the overlay plane: 32 bytes, matched by MarkerQuad in
    /// Marker.shader. Color is RGBA packed as BoxInstance.Rgba (sRGB bytes, alpha in the top byte);
    /// the shader turns it linear.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MarkerQuad
    {
        /// <summary>The bottom-left corner in world units (a line's first end).</summary>
        public Vec3 Min;
        /// <summary>The top-right corner in world units (a line's second end).</summary>
        public Vec3 Max;
        public uint Color;
        /// <summary>
        /// 0 for a fill; above 0 the width of the line drawn inside the edge, in art pixels; below 0 a
        /// line that wide from Min to Max (then the two ends of the line, in any order: a slanted
        /// leg of the selection's path).
        /// </summary>
        public float Outline;

        public MarkerQuad(Vec3 min, Vec3 max, uint color, float outline)
        {
            Min = min;
            Max = max;
            Color = color;
            Outline = outline;
        }
    }
}
