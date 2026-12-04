using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The picture of Mapa de la torre: a point-filtered 375 x 228 texture painted by
    /// TowerMapPixels, one UI pixel per map pixel, in a control border, with a 1 px white frame
    /// over the part the tower view shows. A press or a drag on it raises Pressed with the map
    /// point under the pointer. The texture is made once and rewritten in place; Release frees it,
    /// and leaving the panel releases it too.
    /// </summary>
    public sealed class TowerMapImage : VisualElement
    {
        public const string UssClassName = "tm-map-image";
        public const string PictureUssClassName = "tm-map-image__picture";
        public const string FrameUssClassName = "tm-map-image__frame";

        readonly VisualElement picture;
        readonly VisualElement frame;
        readonly Color32Like[] pixels = new Color32Like[TowerMapPixels.Width * TowerMapPixels.Height];
        readonly Color32Like[] rows = new Color32Like[TowerMapPixels.Width * TowerMapPixels.Height];
        Texture2D? texture;
        MapRect shownFrame = new MapRect { X = -1, Y = -1 };
        int pointerId = -1;

        public TowerMapImage()
        {
            AddToClassList(UssClassName);
            picture = new VisualElement { name = "tm-map-picture" };
            picture.AddToClassList(PictureUssClassName);
            picture.style.width = TowerMapPixels.Width;
            picture.style.height = TowerMapPixels.Height;
            Add(picture);
            frame = new VisualElement { name = "tm-map-frame", pickingMode = PickingMode.Ignore };
            frame.AddToClassList(FrameUssClassName);
            frame.style.display = DisplayStyle.None;
            picture.Add(frame);

            picture.RegisterCallback<PointerDownEvent>(OnPointerDown);
            picture.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            picture.RegisterCallback<PointerUpEvent>(OnPointerUp);
            picture.RegisterCallback<PointerCaptureOutEvent>(_ => pointerId = -1);
            // The texture is HideAndDontSave: it goes when the map leaves its panel, also when the
            // whole UI is destroyed with the window open, where no window close runs.
            RegisterCallback<DetachFromPanelEvent>(_ => Release());
        }

        /// <summary>A press or a drag at a map point (map pixels, from the top left).</summary>
        public event Action<float, float>? Pressed;

        /// <summary>The painted pixels, row 0 at the top (tests).</summary>
        public Color32Like[] Pixels => pixels;

        /// <summary>The texture shown, or null before the first paint.</summary>
        public Texture2D? Texture => texture;

        /// <summary>The visible-area frame as last set.</summary>
        public MapRect Frame => shownFrame;

        /// <summary>The element that takes the presses (tests).</summary>
        public VisualElement Picture => picture;

        /// <summary>Paints the layout and uploads it. Allocates nothing after the first call.</summary>
        public void Paint(LayoutSnapshot layout)
        {
            TowerMapPixels.Paint(layout, pixels);
            // A texture's row 0 is its bottom row; the map's is its top.
            const int width = TowerMapPixels.Width;
            const int height = TowerMapPixels.Height;
            for (var y = 0; y < height; y++) Array.Copy(pixels, y * width, rows, (height - 1 - y) * width, width);
            if (texture == null)
            {
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
                {
                    name = "TowerMap",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                picture.style.backgroundImage = Background.FromTexture2D(texture);
            }
            texture.SetPixelData(rows, 0);
            texture.Apply(false, false);
        }

        /// <summary>Moves the white frame; writes the style only when the rectangle changed.</summary>
        public void SetFrame(MapRect rect)
        {
            if (rect.X == shownFrame.X && rect.Y == shownFrame.Y && rect.Width == shownFrame.Width && rect.Height == shownFrame.Height) return;
            shownFrame = rect;
            var shown = rect.Width > 0 && rect.Height > 0;
            frame.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            frame.style.left = rect.X;
            frame.style.top = rect.Y;
            frame.style.width = rect.Width;
            frame.style.height = rect.Height;
        }

        /// <summary>Frees the texture; the window calls it when it closes, and the element when it leaves its panel.</summary>
        public void Release()
        {
            if (texture == null) return;
            picture.style.backgroundImage = StyleKeyword.None;
            Object.Destroy(texture);
            texture = null;
        }

        /// <summary>Raises Pressed for a point in the picture's local space (UI pixels, one per map pixel).</summary>
        public void PressAt(Vector2 local)
        {
            var size = picture.layout.size;
            var scaleX = size.x > 0f ? TowerMapPixels.Width / size.x : 1f;
            var scaleY = size.y > 0f ? TowerMapPixels.Height / size.y : 1f;
            Pressed?.Invoke(local.x * scaleX, local.y * scaleY);
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0) return;
            pointerId = evt.pointerId;
            picture.CapturePointer(evt.pointerId);
            PressAt(evt.localPosition);
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointerId || !picture.HasPointerCapture(evt.pointerId)) return;
            if ((evt.pressedButtons & 1) == 0) return;
            PressAt(evt.localPosition);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != pointerId) return;
            if (picture.HasPointerCapture(evt.pointerId)) picture.ReleasePointer(evt.pointerId);
            pointerId = -1;
        }
    }
}
