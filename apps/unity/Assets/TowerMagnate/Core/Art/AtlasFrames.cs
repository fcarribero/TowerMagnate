using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>The frames of one atlas in index order. Ids[i] names the frame at Pixels[i].</summary>
    public sealed class AtlasFrames
    {
        public string Name = "";
        public int Width, Height;
        public string[] Ids = Array.Empty<string>();
        public PixelRect[] Pixels = Array.Empty<PixelRect>();
    }
}
