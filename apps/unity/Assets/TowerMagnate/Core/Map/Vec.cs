namespace TowerMagnate.Client.Core
{
    /// <summary>A 2D point or size. Core cannot use UnityEngine.Vector2.</summary>
    public readonly struct Vec2
    {
        public readonly float X;
        public readonly float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public override string ToString() => "(" + X + ", " + Y + ")";
    }
}
