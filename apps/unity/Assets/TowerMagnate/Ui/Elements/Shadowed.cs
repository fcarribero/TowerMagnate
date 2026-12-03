using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// A hard shadow, which USS lacks: an ink rectangle the size of the face, offset right and down
    /// by the shadow size, behind the face. Children added to a Shadowed go into the face. The size
    /// is the custom property named by ShadowToken (<c>--shadow-control</c>, <c>--shadow-window</c>,
    /// <c>--shadow-dialog</c>), read through customStyle; no token means no offset, so the shadow
    /// shows only when the face moves. With the class <c>tm-lift</c> the face moves up and left on
    /// hover (<c>tm-lifted</c> holds it there), and the shadow grows by the same amount.
    /// </summary>
    public sealed class Shadowed : VisualElement
    {
        public const string UssClassName = "tm-shadowed";
        public const string ShadowUssClassName = "tm-shadowed__shadow";
        public const string FaceUssClassName = "tm-shadowed__face";
        public const string LiftClassName = "tm-lift";
        public const string LiftedClassName = "tm-lifted";

        const string TokenPrefix = "--shadow-";

        /// <summary>
        /// customStyle holds only the custom properties of rules that match the element itself, not
        /// the variables it inherits from :root, so controls.uss copies each shadow token onto
        /// <c>.tm-shadowed</c> under this prefix (<c>--shadowed-window: var(--shadow-window)</c>).
        /// </summary>
        const string CopyPrefix = "--shadowed-";

        /// <summary>The tokens controls.uss copies onto .tm-shadowed.</summary>
        static readonly string[] Tokens = { "--shadow-control", "--shadow-window", "--shadow-dialog" };

        string? shadowToken;
        CustomStyleProperty<string> property;

        public Shadowed()
        {
            AddToClassList(UssClassName);
            Shadow = new VisualElement { name = "tm-shadow", pickingMode = PickingMode.Ignore };
            Shadow.AddToClassList(ShadowUssClassName);
            Face = new VisualElement { name = "tm-face" };
            Face.AddToClassList(FaceUssClassName);
            hierarchy.Add(Shadow);
            hierarchy.Add(Face);
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyle);
            Face.RegisterCallback<GeometryChangedEvent>(OnFaceGeometry);
        }

        /// <summary>The front element; it sizes the Shadowed and holds its children.</summary>
        public VisualElement Face { get; }

        /// <summary>The ink rectangle behind the face.</summary>
        public VisualElement Shadow { get; }

        public override VisualElement contentContainer => Face;

        /// <summary>The custom property that holds the shadow size, or null for none.</summary>
        public string? ShadowToken
        {
            get => shadowToken;
            set
            {
                if (value == shadowToken) return;
                if (value != null && System.Array.IndexOf(Tokens, value) < 0)
                {
                    throw new System.ArgumentException("No shadow token " + value + "; controls.uss copies only " + string.Join(", ", Tokens), nameof(value));
                }
                shadowToken = value;
                property = value == null ? default : new CustomStyleProperty<string>(CopyPrefix + value.Substring(TokenPrefix.Length));
                Apply(customStyle);
            }
        }

        /// <summary>The shadow offset in UI pixels, as last read from the style.</summary>
        public float ShadowSize { get; private set; }

        /// <summary>The shadow follows the face's size, which may differ from the Shadowed's when it is stretched.</summary>
        void OnFaceGeometry(GeometryChangedEvent evt)
        {
            var face = Face.layout;
            Shadow.style.width = face.width;
            Shadow.style.height = face.height;
            Place();
        }

        void Place()
        {
            var face = Face.layout;
            var x = float.IsNaN(face.x) ? 0f : face.x;
            var y = float.IsNaN(face.y) ? 0f : face.y;
            Shadow.style.left = x + ShadowSize;
            Shadow.style.top = y + ShadowSize;
        }

        void OnCustomStyle(CustomStyleResolvedEvent evt) => Apply(evt.customStyle);

        void Apply(ICustomStyle style)
        {
            var size = 0f;
            // A length such as 5px reads only as a string; CustomStyleProperty<float> takes bare numbers.
            if (shadowToken != null && style.TryGetValue(property, out var text)) size = ParseLength(text);
            ShadowSize = size;
            Place();
        }

        /// <summary>A number with an optional px unit; anything else is 0.</summary>
        static float ParseLength(string text)
        {
            var trimmed = text.Trim();
            if (trimmed.EndsWith("px", System.StringComparison.Ordinal)) trimmed = trimmed.Substring(0, trimmed.Length - 2);
            return float.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0f;
        }
    }
}
