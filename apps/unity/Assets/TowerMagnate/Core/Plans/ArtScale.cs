using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The art is drawn at 12 art pixels per tile, 1.5 times the old 8. ScalePx turns an old
    /// measurement into the new one with halves rounded up, as scalePx of tools/art/src/scale.mjs.
    /// </summary>
    public static class ArtScale
    {
        public static int ScalePx(int oldPixels) => (int)Math.Round(oldPixels * 1.5, MidpointRounding.AwayFromZero);
    }
}
