namespace TowerMagnate.Client.Core
{
    /// <summary>A 3D point or direction. Core cannot use UnityEngine.Vector3.</summary>
    public readonly struct Vec3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
    }
}
