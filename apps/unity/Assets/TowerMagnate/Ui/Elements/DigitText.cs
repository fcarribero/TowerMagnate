using TowerMagnate.Client.Core.Ui;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// A number the HUD changes often, shown without making strings: DigitBuffer writes the
    /// characters into a buffer, and each character has its own Label, made once and kept. A label
    /// is written only when its character changed, from a cached one-character string, and labels
    /// past the end are hidden. Up to 16 characters; a longer text shows its first 16.
    /// Each label is as wide as its glyph's advance in the resolved font: a label sized by its own
    /// text rounds its width up to the pixel grid, and ten of those drift up to 7 screen pixels
    /// from a plain label of the same text at scale 3.
    /// </summary>
    public sealed class DigitText : VisualElement
    {
        public const string UssClassName = "tm-digit-text";
        public const string CharUssClassName = "tm-digit-text__char";
        public const int MaxCharacters = 16;

        static readonly string[] Ascii = MakeAscii();
        static readonly string InfinityText = DigitBuffer.Infinity.ToString();
        static readonly string DegreeText = DigitBuffer.Degree.ToString();

        /// <summary>Every character DigitBuffer writes, added to a dynamic font before any is shown.</summary>
        static readonly string Warm = "0123456789$.-:" + DigitBuffer.Infinity + DigitBuffer.Degree;

        readonly Label[] labels = new Label[MaxCharacters];
        readonly char[] shown = new char[MaxCharacters];
        readonly char[] buffer = new char[DigitBuffer.MaxLength];
        int made;
        int length;
        FontAsset? font;
        float fontSize;

        public DigitText()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            RegisterCallback<GeometryChangedEvent>(OnGeometry);
        }

        /// <summary>How many labels were written; tests reset and read it.</summary>
        internal int Writes { get; set; }

        /// <summary>The characters shown, as a new string (tests only).</summary>
        internal string Text => new string(shown, 0, length);

        /// <summary>Money as DigitBuffer.WriteMoney (<c>$1.234.567</c>, <c>-$12.500</c>, <c>∞</c>).</summary>
        public void SetMoney(double amount, bool infinite) => Show(DigitBuffer.WriteMoney(amount, infinite, buffer));

        /// <summary>A count with dots between thousands.</summary>
        public void SetCount(long value) => Show(DigitBuffer.WriteCount(value, buffer));

        /// <summary>The game time of a step, <c>HH:MM</c>.</summary>
        public void SetTime(double step) => Show(DigitBuffer.WriteTime(step, buffer));

        /// <summary>Whole degrees with the degree sign.</summary>
        public void SetTemperature(int value) => Show(DigitBuffer.WriteTemperature(value, buffer));

        /// <summary>Plain digits.</summary>
        public void SetInt(int value) => Show(DigitBuffer.WriteInt(value, buffer));

        void Show(int count)
        {
            if (count > MaxCharacters) count = MaxCharacters;
            for (var index = 0; index < count; index++)
            {
                var c = buffer[index];
                var label = index < made ? labels[index] : Make(index);
                if (shown[index] != c)
                {
                    label.text = CharText(c);
                    shown[index] = c;
                    Fit(label, c);
                    Writes += 1;
                }
                if (index >= length) label.style.display = DisplayStyle.Flex;
            }
            for (var index = count; index < length; index++) labels[index].style.display = DisplayStyle.None;
            length = count;
        }

        /// <summary>A font or size change shows as a geometry change; then every label is fitted again.</summary>
        void OnGeometry(GeometryChangedEvent evt)
        {
            var resolved = resolvedStyle.unityFontDefinition.fontAsset;
            var size = resolvedStyle.fontSize;
            if (resolved == font && size == fontSize) return;
            font = resolved;
            fontSize = size;
            if (font != null)
            {
                foreach (var c in Warm) font.HasCharacter(c, false, true);
            }
            for (var index = 0; index < made; index++) Fit(labels[index], shown[index]);
        }

        void Fit(Label label, char c)
        {
            var advance = Advance(c);
            if (advance > 0f) label.style.width = advance;
            else label.style.width = StyleKeyword.Auto;
        }

        /// <summary>The glyph's advance in UI pixels, or 0 before the font is known.</summary>
        float Advance(char c)
        {
            if (font == null || fontSize <= 0f) return 0f;
            if (!font.characterLookupTable.TryGetValue(c, out var character) || character.glyph == null) return 0f;
            var face = font.faceInfo;
            return character.glyph.metrics.horizontalAdvance * face.scale * fontSize / face.pointSize;
        }

        Label Make(int index)
        {
            // Rich text off: with it on, every text change allocates in UI Toolkit's text generation (32 B a change, measured).
            var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(CharUssClassName);
            labels[index] = label;
            made = index + 1;
            Add(label);
            return label;
        }

        static string CharText(char c)
        {
            if (c < Ascii.Length) return Ascii[c];
            if (c == DigitBuffer.Infinity) return InfinityText;
            if (c == DigitBuffer.Degree) return DegreeText;
            return c.ToString();
        }

        static string[] MakeAscii()
        {
            var texts = new string[128];
            for (var c = 0; c < texts.Length; c++) texts[c] = ((char)c).ToString();
            return texts;
        }
    }
}
