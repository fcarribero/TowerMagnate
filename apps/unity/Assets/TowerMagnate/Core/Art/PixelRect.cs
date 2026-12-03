namespace TowerMagnate.Client.Core
{
    /// <summary>A frame rectangle in atlas pixels, y down from the top-left corner as TexturePacker writes it.</summary>
    public readonly struct PixelRect
    {
        public readonly int X, Y, W, H;

        public PixelRect(int x, int y, int w, int h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }
    }
}
