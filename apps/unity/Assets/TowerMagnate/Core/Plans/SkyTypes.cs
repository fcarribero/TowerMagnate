namespace TowerMagnate.Client.Core
{
    /// <summary>A color with channels from 0 to 255, as the Rgb tuple of skyRows.ts.</summary>
    public readonly struct Rgb
    {
        public readonly double R, G, B;

        public Rgb(double r, double g, double b)
        {
            R = r;
            G = g;
            B = b;
        }

        /// <summary>From this color to <paramref name="to"/> by k.</summary>
        public Rgb Lerp(Rgb to, double k) => new Rgb(R + (to.R - R) * k, G + (to.G - G) * k, B + (to.B - B) * k);

        public Rgb Scale(double k) => new Rgb(R * k, G * k, B * k);

        public override string ToString() => "(" + R + ", " + G + ", " + B + ")";
    }

    /// <summary>A star of makeStars in skyRows.ts: x and y in web pixels (y down from the top of the sky), size in pixels.</summary>
    public readonly struct Star
    {
        public readonly double X, Y, Altitude;
        public readonly int Size;

        public Star(double x, double y, double altitude, int size)
        {
            X = x;
            Y = y;
            Altitude = altitude;
            Size = size;
        }
    }

    /// <summary>A cloud of makeClouds in skyRows.ts: x and y in web pixels (y down from the top of the sky).</summary>
    public readonly struct Cloud
    {
        public readonly double X, Y, Altitude, Scale, Alpha;
        public readonly bool Flip;

        public Cloud(double x, double y, double altitude, double scale, double alpha, bool flip)
        {
            X = x;
            Y = y;
            Altitude = altitude;
            Scale = scale;
            Alpha = alpha;
            Flip = flip;
        }
    }
}
