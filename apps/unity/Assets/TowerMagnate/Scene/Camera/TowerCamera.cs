using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The narrow-angle dolly camera. It looks straight along +z at the tower front (z = 0) from
    /// <see cref="FocusDistance"/> units away, so a zoom stop is a distance, not a field of view.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TowerCamera : MonoBehaviour
    {
        public const int DefaultStop = 2;

        [SerializeField, Range(6f, 120f)] float fovDegrees = CameraMath.DefaultFovDegrees;

        Camera? cam;
        Vec2 center;
        float distance;
        float easeFromDistance;
        float easeTime = CameraMath.ZoomEaseSeconds;
        Vec2 easeAnchor;
        float orbitYaw;
        float orbitPitch;
        float targetStop = DefaultStop;
        bool started;

        Camera Cam => cam != null ? cam : (cam = GetComponent<Camera>());

        /// <summary>Vertical field of view in degrees, 6 to 120 (above 30 only from the dev console).</summary>
        public float FovDegrees
        {
            get => fovDegrees;
            set => fovDegrees = Mathf.Clamp(value, 6f, 120f);
        }

        /// <summary>The dev orbit around the point at the middle of the view: yaw and pitch in degrees, 0 0 when off.</summary>
        public Vector2 OrbitAngles => new Vector2(orbitYaw, orbitPitch);

        /// <summary>True while the dev orbit turns the camera off the straight-on view.</summary>
        public bool Orbiting => orbitYaw != 0f || orbitPitch != 0f;

        /// <summary>
        /// Dev only: turns the camera around the point at the middle of the view on z = 0, keeping its
        /// distance. Yaw and pitch each stay within 89 degrees of straight on. The sky, the city and the
        /// rain are placed for the straight-on view and do not follow.
        /// </summary>
        public void Orbit(float yawDegrees, float pitchDegrees)
        {
            orbitYaw = Mathf.Clamp(orbitYaw + yawDegrees, -89f, 89f);
            orbitPitch = Mathf.Clamp(orbitPitch + pitchDegrees, -89f, 89f);
            Apply();
        }

        /// <summary>Back to the straight-on view.</summary>
        public void ResetOrbit()
        {
            orbitYaw = 0f;
            orbitPitch = 0f;
            Apply();
        }

        /// <summary>
        /// Back to the view a game starts with: the default field of view and zoom stop, straight on,
        /// at the start position, with no zoom ease running. TowerBootstrap calls it each time a tower launches.
        /// </summary>
        public void ResetView()
        {
            fovDegrees = CameraMath.DefaultFovDegrees;
            orbitYaw = 0f;
            orbitPitch = 0f;
            targetStop = DefaultStop;
            easeTime = CameraMath.ZoomEaseSeconds;
            distance = TargetDistance();
            easeFromDistance = distance;
            center = CameraMath.StartCenter(Visible);
            Apply();
        }

        /// <summary>Camera distance to z = 0.</summary>
        public float FocusDistance => distance;

        /// <summary>Screen pixels per eighth of a unit right now (CameraMath.ZoomStops), between stops while an ease runs.</summary>
        public float Zoom => ScreenHeight / (8f * 2f * distance * Mathf.Tan(fovDegrees * Mathf.Deg2Rad / 2f));

        /// <summary>The world point at the middle of the view, on z = 0.</summary>
        public Vec2 Center => center;

        /// <summary>Screen pixels at the bottom covered by the UI. 0 until project 4.</summary>
        public float BottomInsetPixels { get; set; }

        /// <summary>The visible width and height in world units at z = 0.</summary>
        public Vec2 Visible => CameraMath.VisibleSize(ScreenWidth, ScreenHeight, distance, fovDegrees);

        /// <summary>World units per screen pixel at z = 0.</summary>
        public float UnitsPerPixel => Visible.Y / ScreenHeight;

        /// <summary>
        /// The size of the image the camera renders when it is not the screen, such as a screenshot of
        /// a set size. The zoom, the limits and the aspect then follow it instead of the screen; null
        /// follows the screen.
        /// </summary>
        public Vector2Int? RenderSize
        {
            get => renderSize;
            set
            {
                renderSize = value;
                if (!started) return;
                if (easeTime >= CameraMath.ZoomEaseSeconds) distance = TargetDistance();
                Apply();
            }
        }

        Vector2Int? renderSize;

        float ScreenWidth => renderSize.HasValue ? renderSize.Value.x : Screen.width > 0 ? Screen.width : 1920f;
        float ScreenHeight => renderSize.HasValue ? renderSize.Value.y : Screen.height > 0 ? Screen.height : 1080f;

        void Awake()
        {
            Cam.orthographic = false;
            distance = TargetDistance();
            easeFromDistance = distance;
            center = CameraMath.StartCenter(Visible);
            started = true;
            Apply();
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        /// <summary>Moves the zoom ease on by <paramref name="seconds"/> and updates the camera. Update calls it each frame.</summary>
        public void Advance(float seconds)
        {
            if (!started) return;
            var target = TargetDistance();
            var previous = distance;
            if (easeTime < CameraMath.ZoomEaseSeconds)
            {
                easeTime = Mathf.Min(CameraMath.ZoomEaseSeconds, easeTime + seconds);
                var t = easeTime / CameraMath.ZoomEaseSeconds;
                var eased = t * t * (3f - 2f * t);
                distance = easeTime >= CameraMath.ZoomEaseSeconds ? target : Mathf.Lerp(easeFromDistance, target, eased);
                center = CameraMath.ZoomAround(center, easeAnchor, previous, distance);
            }
            else
            {
                // The screen or the field of view may have changed; the middle of the view stays where it is.
                distance = target;
            }
            Apply();
        }

        /// <summary>
        /// Eases to a zoom (1 to 4, in CameraMath.ZoomStops' quarters for the player). The world point under the anchor (screen pixels, origin bottom left)
        /// stays put; without an anchor the middle of the view does. A screenshot may pass a higher
        /// <paramref name="maxStop"/> (up to CameraMath.CloseUpZoom) for a close-up the player cannot reach.
        /// </summary>
        public void SetZoom(float stop, Vector2? screenAnchor, int maxStop = 0)
        {
            var top = maxStop > 0 ? Mathf.Min(maxStop, CameraMath.CloseUpZoom) : CameraMath.ZoomStops[CameraMath.ZoomStops.Length - 1];
            var clamped = Mathf.Clamp(stop, CameraMath.ZoomStops[0], top);
            if (clamped == targetStop && easeTime >= CameraMath.ZoomEaseSeconds) return;
            targetStop = clamped;
            easeFromDistance = distance;
            easeTime = 0f;
            easeAnchor = screenAnchor.HasValue ? ScreenToFront(screenAnchor.Value) : center;
        }

        /// <summary>Moves one stop in or out (+1 in, -1 out) from the stop it is heading to; a close-up past the last stop steps from the last.</summary>
        public void StepZoom(int direction, Vector2? screenAnchor) => SetZoom(CameraMath.StepFrom(targetStop, direction), screenAnchor);

        /// <summary>Puts the world point (x, y) at the middle of the view, as far as the limits allow.</summary>
        public void CenterOn(float x, float y)
        {
            center = new Vec2(x, y);
            Apply();
        }

        /// <summary>Moves the view by world units.</summary>
        public void MoveBy(float dx, float dy) => CenterOn(center.X + dx, center.Y + dy);

        /// <summary>The point on z = 0 under a screen position (pixels, origin bottom left).</summary>
        public Vec2 ScreenToFront(Vector2 screen)
        {
            var scale = UnitsPerPixel;
            return new Vec2(center.X + (screen.x - ScreenWidth / 2f) * scale, center.Y + (screen.y - ScreenHeight / 2f) * scale);
        }

        /// <summary>The grid cell under a screen position, false outside the tower.</summary>
        public bool TryPick(Vector2 screen, out int column, out int level)
        {
            var ray = Cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            return WorldMap.TryCellAt(
                new Vec3(ray.origin.x, ray.origin.y, ray.origin.z),
                new Vec3(ray.direction.x, ray.direction.y, ray.direction.z),
                out column,
                out level);
        }

        float TargetDistance() => CameraMath.DistanceForZoom(ScreenHeight, targetStop, fovDegrees);

        void Apply()
        {
            var visible = Visible;
            var inset = BottomInsetPixels * visible.Y / ScreenHeight;
            center = CameraMath.ClampCenter(center, visible, inset);
            var (near, far) = CameraMath.ClipPlanes(distance);
            var camera = Cam;
            if (renderSize.HasValue) camera.aspect = ScreenWidth / ScreenHeight;
            else camera.ResetAspect();
            camera.fieldOfView = fovDegrees;
            // Turned, parts of the tower come nearer than distance - 60, so the near plane comes in.
            camera.nearClipPlane = Orbiting ? 0.3f : near;
            camera.farClipPlane = far;
            var rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            var target = new Vector3(center.X, center.Y, 0f);
            transform.SetPositionAndRotation(target + rotation * new Vector3(0f, 0f, -distance), rotation);
        }
    }
}
