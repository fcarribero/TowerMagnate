namespace TowerMagnate.Client.Core
{
    /// <summary>Where the far layers behind the tower go: the city of Task 28 and the sky effects of the events.</summary>
    public static class CityLayout
    {
        /// <summary>
        /// The scale that keeps a sprite at its art size on screen on a plane z units behind the tower
        /// front, seen by a camera cameraDistance from z = 0: the plane is cameraDistance + z away.
        /// </summary>
        public static float PlaneScale(float z, float cameraDistance) => (cameraDistance + z) / cameraDistance;
    }
}
