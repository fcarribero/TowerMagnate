namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The tower art colors the overlays draw with (OVERLAY_HEX of overlayColors.ts), as RGBA8 for
    /// the checker quads and as hex for the legend squares.
    /// </summary>
    public static class OverlayPalette
    {
        public const string SkyDeepHex = "#3d6fb6";
        public const string LampHex = "#f2d36b";
        public const string ClothRedHex = "#b0353a";
        public const string GrayHex = "#7b7a86";
        public const string LeafHex = "#4f8a3e";
        public const string DuskHex = "#e0875a";
        public const string CharcoalHex = "#2e2c36";

        public static readonly uint SkyDeep = BoxInstance.Rgba(0x3d, 0x6f, 0xb6);
        public static readonly uint Lamp = BoxInstance.Rgba(0xf2, 0xd3, 0x6b);
        public static readonly uint ClothRed = BoxInstance.Rgba(0xb0, 0x35, 0x3a);
        public static readonly uint Gray = BoxInstance.Rgba(0x7b, 0x7a, 0x86);
        public static readonly uint Leaf = BoxInstance.Rgba(0x4f, 0x8a, 0x3e);
        public static readonly uint Dusk = BoxInstance.Rgba(0xe0, 0x87, 0x5a);
        public static readonly uint Charcoal = BoxInstance.Rgba(0x2e, 0x2c, 0x36);
    }
}
