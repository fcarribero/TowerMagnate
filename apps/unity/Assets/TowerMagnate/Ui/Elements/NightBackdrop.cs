using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The night skyline behind the login and the connection box, the web's auth.css background,
    /// painted with Painter2D and opaque, so the scene behind it never shows: the sky from
    /// <c>--auth-sky-top</c> to <c>--auth-sky-mid</c> at 70 % of the height and to
    /// <c>--auth-sky-bottom</c> at the bottom, four towers over the lowest 40 % (near, far, near,
    /// far, from 6 to 14, 20 to 27, 63 to 70 and 78 to 88 % of the width) and the ground over the
    /// lowest 18 %. The sky is drawn as one band per UI pixel row, each blended in gamma space
    /// as a CSS gradient is. The colors come from the <c>--night-*</c> copies auth.uss sets on
    /// <c>.tm-night-backdrop</c>. It takes the pointer, so nothing under it (the HUD, the tower
    /// view, the camera's wheel) gets a click or a hover while it shows.
    /// </summary>
    public sealed class NightBackdrop : VisualElement
    {
        public const string UssClassName = "tm-night-backdrop";

        const float SkyMidAt = 0.7f;
        const float TowersHeight = 0.4f;
        const float GroundHeight = 0.18f;

        /// <summary>The towers' left and right edges as fractions of the width, and whether each is near.</summary>
        static readonly (float Left, float Right, bool Near)[] Towers =
        {
            (0.06f, 0.14f, true),
            (0.20f, 0.27f, false),
            (0.63f, 0.70f, true),
            (0.78f, 0.88f, false),
        };

        static readonly CustomStyleProperty<Color> SkyTopProperty = new CustomStyleProperty<Color>("--night-sky-top");
        static readonly CustomStyleProperty<Color> SkyMidProperty = new CustomStyleProperty<Color>("--night-sky-mid");
        static readonly CustomStyleProperty<Color> SkyBottomProperty = new CustomStyleProperty<Color>("--night-sky-bottom");
        static readonly CustomStyleProperty<Color> GroundProperty = new CustomStyleProperty<Color>("--night-ground");
        static readonly CustomStyleProperty<Color> TowerNearProperty = new CustomStyleProperty<Color>("--night-tower-near");
        static readonly CustomStyleProperty<Color> TowerFarProperty = new CustomStyleProperty<Color>("--night-tower-far");

        public NightBackdrop()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Position;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
        }

        public Color SkyTop { get; private set; }

        public Color SkyMid { get; private set; }

        public Color SkyBottom { get; private set; }

        public Color Ground { get; private set; }

        public Color TowerNear { get; private set; }

        public Color TowerFar { get; private set; }

        void OnCustomStyle(CustomStyleResolvedEvent evt)
        {
            var style = evt.customStyle;
            SkyTop = Read(style, SkyTopProperty);
            SkyMid = Read(style, SkyMidProperty);
            SkyBottom = Read(style, SkyBottomProperty);
            Ground = Read(style, GroundProperty);
            TowerNear = Read(style, TowerNearProperty);
            TowerFar = Read(style, TowerFarProperty);
            MarkDirtyRepaint();
        }

        static Color Read(ICustomStyle style, CustomStyleProperty<Color> property) =>
            style.TryGetValue(property, out var color) ? color : Color.black;

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (box.width <= 0f || box.height <= 0f) return;
            var painter = context.painter2D;

            // One band per UI pixel row, overlapping the next by a little so no seam shows.
            var rows = Mathf.CeilToInt(box.height);
            for (var row = 0; row < rows; row++)
            {
                var top = box.yMin + row;
                var bottom = Mathf.Min(top + 1.5f, box.yMax);
                var at = (row + 0.5f) / box.height;
                painter.fillColor = SkyAt(at);
                Fill(painter, box.xMin, top, box.xMax, bottom);
            }

            var towersTop = box.yMax - box.height * TowersHeight;
            foreach (var tower in Towers)
            {
                painter.fillColor = tower.Near ? TowerNear : TowerFar;
                Fill(painter, box.xMin + box.width * tower.Left, towersTop, box.xMin + box.width * tower.Right, box.yMax);
            }

            painter.fillColor = Ground;
            Fill(painter, box.xMin, box.yMax - box.height * GroundHeight, box.xMax, box.yMax);
        }

        /// <summary>The sky's color at a fraction of the height from the top.</summary>
        Color SkyAt(float at)
        {
            if (at <= SkyMidAt) return Color.Lerp(SkyTop, SkyMid, at / SkyMidAt);
            return Color.Lerp(SkyMid, SkyBottom, (at - SkyMidAt) / (1f - SkyMidAt));
        }

        static void Fill(Painter2D painter, float left, float top, float right, float bottom)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(left, top));
            painter.LineTo(new Vector2(right, top));
            painter.LineTo(new Vector2(right, bottom));
            painter.LineTo(new Vector2(left, bottom));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
