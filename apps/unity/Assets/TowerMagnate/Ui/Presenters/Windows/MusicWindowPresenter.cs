using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Música (the web's MusicWindow.tsx): 300 wide, opened in the top right corner, a small tape
    /// deck on slate. A green display holds the spectrum, the track title in upper case ("Sin
    /// música" with no tracks), which scrolls right to left every 12 seconds while the music plays,
    /// and the status "Sonando" or "Detenido". Under it four buttons, Pista anterior, Reproducir,
    /// Detener and Pista siguiente (play pressed while playing, stop pressed while stopped, all off
    /// with no tracks), and the volume bar 0 to 100, which is the Menú's Música slider and stays on
    /// when the sound is off. The texts change when the player raises Changed; the spectrum and the
    /// scroll move once a frame only while the music plays. Not bound to a tower: it stays open
    /// across a new tower and on the start screens.
    /// </summary>
    public sealed class MusicWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 300f;
        public const string PressedUssClassName = "tm-music__button--pressed";
        /// <summary>Seconds the title takes to cross the display, as the web's marquee.</summary>
        const float ScrollSeconds = 12f;

        readonly StringTable strings;
        readonly MusicPlayer music;
        readonly Func<int> volume;
        readonly Action<int> setVolume;
        readonly Func<float> realTime;

        SpectrumBars spectrum = null!;
        VisualElement titleBox = null!;
        Label title = null!;
        Label status = null!;
        Slider volumeBar = null!;
        VolumeSegments segments = null!;
        int shownTrack = int.MinValue;
        bool shownPlaying;
        bool stateShown;
        float scrollStart;
        float titleOffset;

        /// <param name="volume">The Música volume of the settings, 0 to 100.</param>
        /// <param name="setVolume">Sets, applies and saves the Música volume (UiRoot, which also moves the Menú slider).</param>
        public MusicWindowPresenter(WindowEntry entry, StringTable strings, MusicPlayer music, Func<int> volume, Action<int> setVolume, Func<float>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.music = music != null ? music : throw new ArgumentNullException(nameof(music));
            this.volume = volume ?? throw new ArgumentNullException(nameof(volume));
            this.setVolume = setVolume ?? throw new ArgumentNullException(nameof(setVolume));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartup);
        }

        public override float Width => WindowWidth;

        public Button PreviousButton { get; private set; } = null!;
        public Button PlayButton { get; private set; } = null!;
        public Button StopButton { get; private set; } = null!;
        public Button NextButton { get; private set; } = null!;

        /// <summary>The volume bar.</summary>
        public Slider Volume => volumeBar;

        public string TrackText => title.text;

        public string StatusText => status.text;

        /// <summary>How far the title is moved right of its place now, in UI pixels (0 while stopped).</summary>
        public float TitleOffset => titleOffset;

        internal SpectrumBars Spectrum => spectrum;

        protected override void Build(VisualElement body)
        {
            Root.AddToClassList("tm-window--music");
            SetTitle(strings.Get(StringKeys.MusicTitle));
            var deck = new VisualElement { name = "tm-music" };
            deck.AddToClassList("tm-music");

            var display = new VisualElement { name = "tm-music-display", pickingMode = PickingMode.Ignore };
            display.AddToClassList("tm-music__display");
            spectrum = new SpectrumBars { name = "tm-music-spectrum" };
            spectrum.AddToClassList("tm-music__spectrum");
            display.Add(spectrum);
            titleBox = new VisualElement { name = "tm-music-title", pickingMode = PickingMode.Ignore };
            titleBox.AddToClassList("tm-music__title");
            title = new Label { name = "tm-music-track", pickingMode = PickingMode.Ignore, enableRichText = false };
            title.AddToClassList("tm-music__track");
            titleBox.Add(title);
            display.Add(titleBox);
            status = new Label { name = "tm-music-status", pickingMode = PickingMode.Ignore, enableRichText = false };
            status.AddToClassList("tm-music__status");
            display.Add(status);
            deck.Add(display);

            var controls = new VisualElement { name = "tm-music-controls" };
            controls.AddToClassList("tm-music__controls");
            var buttons = new VisualElement { name = "tm-music-buttons" };
            buttons.AddToClassList("tm-music__buttons");
            PreviousButton = DeckButton(buttons, "tm-music-previous", StringKeys.MusicPrevious, DeckGlyph.Shape.Previous, music.Previous);
            PlayButton = DeckButton(buttons, "tm-music-play", StringKeys.MusicPlay, DeckGlyph.Shape.Play, music.Play);
            StopButton = DeckButton(buttons, "tm-music-stop", StringKeys.MusicStop, DeckGlyph.Shape.Stop, music.Stop);
            NextButton = DeckButton(buttons, "tm-music-next", StringKeys.MusicNext, DeckGlyph.Shape.Next, music.Next);
            controls.Add(buttons);

            // MusicWindow.tsx names the volume bar for screen readers only, with no hover text.
            volumeBar = new Slider(0f, 100f) { name = "tm-music-volume" };
            volumeBar.AddToClassList("tm-music__volume");
            volumeBar.SetValueWithoutNotify(volume());
            segments = new VolumeSegments();
            var tracker = volumeBar.Q(className: "unity-base-slider__tracker");
            (tracker ?? volumeBar).Add(segments);
            segments.Level = volume() / 100f;
            volumeBar.RegisterValueChangedCallback(evt =>
            {
                var whole = Mathf.Clamp(Mathf.RoundToInt(evt.newValue), 0, 100);
                if (evt.newValue != whole) volumeBar.SetValueWithoutNotify(whole);
                segments.Level = whole / 100f;
                if (Mathf.RoundToInt(evt.previousValue) != whole) setVolume(whole);
            });
            controls.Add(volumeBar);
            deck.Add(controls);
            body.Add(deck);

            music.Changed += ShowState;
            ShowState();
        }

        Button DeckButton(VisualElement row, string name, string labelKey, DeckGlyph.Shape shape, Action press)
        {
            // A hard 1 pixel shadow under each button, as the web's box-shadow; a pressed button covers it.
            var slot = new VisualElement { name = name + "-slot" };
            slot.AddToClassList("tm-music__slot");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("tm-music__shadow");
            slot.Add(shadow);
            var button = new Button(press) { name = name, tooltip = strings.Get(labelKey) };
            button.AddToClassList("tm-music__button");
            button.Add(new DeckGlyph(shape));
            slot.Add(button);
            row.Add(slot);
            return button;
        }

        /// <summary>Moves the volume bar to the settings' value without setting it again (the Menú moved it).</summary>
        public void ShowVolume(int value)
        {
            if (Mathf.RoundToInt(volumeBar.value) != value) volumeBar.SetValueWithoutNotify(value);
            segments.Level = value / 100f;
        }

        void ShowState()
        {
            var hasTracks = music.Tracks.Count > 0;
            var track = hasTracks ? music.Current : -1;
            var playing = music.Playing;
            if (stateShown && track == shownTrack && playing == shownPlaying) return;
            if (!stateShown || track != shownTrack)
            {
                title.text = track >= 0 ? strings.UpperOf(music.Tracks[track].Title) : strings.Upper(StringKeys.MusicNoTracks);
                scrollStart = realTime();
            }
            if (!stateShown || playing != shownPlaying)
            {
                status.text = strings.Upper(playing ? StringKeys.MusicPlaying : StringKeys.MusicStopped);
                if (playing) scrollStart = realTime();
                else MoveTitle(0f);
            }
            stateShown = true;
            shownTrack = track;
            shownPlaying = playing;
            PreviousButton.SetEnabled(hasTracks);
            PlayButton.SetEnabled(hasTracks);
            StopButton.SetEnabled(hasTracks);
            NextButton.SetEnabled(hasTracks);
            PlayButton.EnableInClassList(PressedUssClassName, playing);
            StopButton.EnableInClassList(PressedUssClassName, !playing);
        }

        public override void Refresh(RenderFrame frame)
        {
            spectrum.Advance(music, Time.unscaledDeltaTime);
            if (!music.Playing) return;
            // The web's marquee: the title starts just past the right edge and leaves by the left one.
            var width = titleBox.contentRect.width;
            var textWidth = title.layout.width;
            if (float.IsNaN(width) || float.IsNaN(textWidth) || width <= 0f) return;
            var phase = (realTime() - scrollStart) / ScrollSeconds;
            phase -= Mathf.Floor(phase);
            MoveTitle(width - (width + textWidth) * phase);
        }

        void MoveTitle(float offset)
        {
            if (offset == titleOffset) return;
            titleOffset = offset;
            title.style.translate = new Translate(offset, 0f);
        }

        public override void Closed()
        {
            music.Changed -= ShowState;
        }

        /// <summary>The web's deck icons on a 24 grid: filled with a 2 wide stroke and round joins, in the element's color.</summary>
        sealed class DeckGlyph : VisualElement
        {
            public enum Shape
            {
                Previous,
                Play,
                Stop,
                Next,
            }

            readonly Shape shape;

            public DeckGlyph(Shape shape)
            {
                this.shape = shape;
                AddToClassList("tm-music__glyph");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                var box = contentRect;
                if (box.width <= 0f || box.height <= 0f) return;
                var scale = Mathf.Min(box.width, box.height) / 24f;
                Vector2 At(float x, float y) => new Vector2(box.xMin + x * scale, box.yMin + y * scale);
                var painter = context.painter2D;
                painter.fillColor = resolvedStyle.color;
                painter.strokeColor = resolvedStyle.color;
                painter.lineWidth = 2f * scale;
                painter.lineJoin = LineJoin.Round;
                painter.lineCap = LineCap.Butt;
                switch (shape)
                {
                    case Shape.Previous:
                        Bar(painter, At(6f, 5f), At(6f, 19f));
                        Polygon(painter, At(18f, 5f), At(8f, 12f), At(18f, 19f));
                        break;
                    case Shape.Play:
                        Polygon(painter, At(7f, 5f), At(19f, 12f), At(7f, 19f));
                        break;
                    case Shape.Stop:
                        Polygon(painter, At(6f, 6f), At(18f, 6f), At(18f, 18f), At(6f, 18f));
                        break;
                    case Shape.Next:
                        Bar(painter, At(18f, 5f), At(18f, 19f));
                        Polygon(painter, At(6f, 5f), At(16f, 12f), At(6f, 19f));
                        break;
                }
            }

            static void Bar(Painter2D painter, Vector2 from, Vector2 to)
            {
                painter.BeginPath();
                painter.MoveTo(from);
                painter.LineTo(to);
                painter.Stroke();
            }

            static void Polygon(Painter2D painter, Vector2 a, Vector2 b, Vector2 c, Vector2? d = null)
            {
                painter.BeginPath();
                painter.MoveTo(a);
                painter.LineTo(b);
                painter.LineTo(c);
                if (d.HasValue) painter.LineTo(d.Value);
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }
        }

        /// <summary>
        /// The volume as a segmented LCD bar (the web's music-deck__volume): segments 5 wide with
        /// gaps of 2, lit up to the level and dim after it. Colors from <c>--volume-on</c> and
        /// <c>--volume-dim</c>, copied from the music tokens onto its class.
        /// </summary>
        sealed class VolumeSegments : VisualElement
        {
            const float Segment = 5f;
            const float Gap = 2f;

            static readonly CustomStyleProperty<Color> OnProperty = new CustomStyleProperty<Color>("--volume-on");
            static readonly CustomStyleProperty<Color> DimProperty = new CustomStyleProperty<Color>("--volume-dim");

            Color on = new Color32(0x5c, 0xff, 0x7a, 0xff);
            Color dim = new Color32(0x2f, 0x7a, 0x3d, 0xff);
            float level;

            public VolumeSegments()
            {
                AddToClassList("tm-music__segments");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
                RegisterCallback<CustomStyleResolvedEvent>(evt =>
                {
                    if (evt.customStyle.TryGetValue(OnProperty, out var a)) on = a;
                    if (evt.customStyle.TryGetValue(DimProperty, out var b)) dim = b;
                    MarkDirtyRepaint();
                });
            }

            public float Level
            {
                get => level;
                set
                {
                    var clamped = Mathf.Clamp01(value);
                    if (clamped == level) return;
                    level = clamped;
                    MarkDirtyRepaint();
                }
            }

            void Draw(MeshGenerationContext context)
            {
                var box = contentRect;
                if (box.width <= 0f || box.height <= 0f) return;
                var painter = context.painter2D;
                var lit = box.xMin + box.width * level;
                for (var x = box.xMin; x < box.xMax; x += Segment + Gap)
                {
                    var right = Mathf.Min(x + Segment, box.xMax);
                    // A segment that the level crosses is split, as the web's two gradients are.
                    if (lit > x) Fill(painter, x, Mathf.Min(right, lit), box, on);
                    if (lit < right) Fill(painter, Mathf.Max(x, lit), right, box, dim);
                }
            }

            static void Fill(Painter2D painter, float left, float right, Rect box, Color color)
            {
                if (right <= left) return;
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(new Vector2(left, box.yMin));
                painter.LineTo(new Vector2(right, box.yMin));
                painter.LineTo(new Vector2(right, box.yMax));
                painter.LineTo(new Vector2(left, box.yMax));
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
