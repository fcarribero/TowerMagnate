using System;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using Notice = TowerMagnate.Client.Core.Ui.Notice;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The news line (the web's NewsLine.tsx) from Uxml/NewsLine, in the bottom chrome's slot: ink,
    /// 27 tall, the red <c>NOTICIAS</c> tag, then the notice the NoticeQueue shows: a red square,
    /// the stamp in IBM Plex Mono and the text at 9.5, yellow with a yellow glow; an alert in red
    /// with the alarm icon; muted after 20 real seconds. A new notice slides in from the right over
    /// 0.25 s unless ClientSettings.AnimateNews is off. A click raises Clicked with the notice. A
    /// frame with nothing new compares a notice reference and a flag and writes nothing.
    /// </summary>
    public sealed class NewsLinePresenter
    {
        public const string UssClassName = "tm-news";
        public const string EmptyUssClassName = "tm-news--empty";
        public const string AlertUssClassName = "tm-news--alert";
        public const string MutedUssClassName = "tm-news--muted";
        public const string IconUssClassName = "tm-news__icon";

        /// <summary>The web's tm-news-in animation.</summary>
        public const double SlideMs = 250;

        const string UxmlPath = "Uxml/NewsLine";

        static VisualTreeAsset? template;

        readonly NoticeQueue queue;
        readonly Func<bool> animate;
        readonly Func<double> realMs;
        readonly TooltipPresenter? tooltip;
        Notice? shown;
        bool muted;
        bool sliding;
        double slideStart;
        float slideShown = float.NaN;

        /// <param name="slot">The bottom chrome's news line slot.</param>
        /// <param name="queue">What the line shows.</param>
        /// <param name="animate">ClientSettings.AnimateNews: a new notice slides in.</param>
        /// <param name="tooltip">Shows the whole text on hover, or null.</param>
        /// <param name="realMs">Real milliseconds; Time.realtimeSinceStartupAsDouble when null.</param>
        public NewsLinePresenter(VisualElement slot, StringTable strings, NoticeQueue queue, Func<bool> animate, TooltipPresenter? tooltip = null, Func<double>? realMs = null)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            this.queue = queue ?? throw new ArgumentNullException(nameof(queue));
            this.animate = animate ?? throw new ArgumentNullException(nameof(animate));
            this.tooltip = tooltip;
            this.realMs = realMs ?? (() => Time.realtimeSinceStartupAsDouble * 1000.0);

            var holder = new VisualElement();
            Template().CloneTree(holder);
            Root = Find<VisualElement>(holder, "tm-news");
            slot.Add(Root);
            Tag = Find<Label>(Root, "tm-news-tag");
            Tag.text = strings.Upper(StringKeys.NewsTag);
            Button = Find<Button>(Root, "tm-news-button");
            Button.clicked += OnClick;
            NoticeElement = Find<VisualElement>(Root, "tm-news-notice");
            NoticeElement.pickingMode = PickingMode.Ignore;
            Find<VisualElement>(Root, "tm-news-square").pickingMode = PickingMode.Ignore;
            Stamp = Find<Label>(Root, "tm-news-stamp");
            Text = Find<Label>(Root, "tm-news-text");
            // Rich text off, so a new text does not allocate in the text generation.
            foreach (var label in new[] { Stamp, Text })
            {
                label.enableRichText = false;
                label.pickingMode = PickingMode.Ignore;
            }
            Icon = new AlarmIcon { name = "tm-news-icon", pickingMode = PickingMode.Ignore };
            Icon.AddToClassList(IconUssClassName);
            Icon.style.display = DisplayStyle.None;
            NoticeElement.Insert(NoticeElement.IndexOf(Stamp), Icon);
            Root.AddToClassList(EmptyUssClassName);
            if (tooltip != null)
            {
                Button.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (shown != null) tooltip.ShowAfterDelay(Button, shown.Text, true);
                });
                Button.RegisterCallback<PointerLeaveEvent>(_ => tooltip.HideFor(Button));
            }
        }

        /// <summary>The line, filling the slot.</summary>
        public VisualElement Root { get; }

        public Label Tag { get; }

        /// <summary>The clickable part right of the tag; hidden while no notice shows.</summary>
        public Button Button { get; }

        /// <summary>What slides in: the square, the icon, the stamp and the text.</summary>
        public VisualElement NoticeElement { get; }

        public VisualElement Icon { get; }

        public Label Stamp { get; }

        public Label Text { get; }

        /// <summary>True while a new notice slides in.</summary>
        public bool Sliding => sliding;

        /// <summary>The notice on the line, or null.</summary>
        public Notice? Shown => shown;

        /// <summary>A click on the notice: UiRoot opens Avisos and centers on the notice's unit.</summary>
        public event Action<Notice>? Clicked;

        /// <summary>Shows the queue's notice, mutes it after 20 seconds and moves the slide. UiRoot calls it once a frame.</summary>
        public void Refresh()
        {
            var now = realMs();
            var current = queue.Current(now);
            if (!ReferenceEquals(current, shown)) Show(current, now);
            if (shown == null) return;
            var isMuted = queue.Muted(now);
            if (isMuted != muted)
            {
                muted = isMuted;
                Root.EnableInClassList(MutedUssClassName, isMuted);
            }
            if (sliding) Slide(now);
        }

        void Show(Notice? notice, double now)
        {
            shown = notice;
            Root.EnableInClassList(EmptyUssClassName, notice == null);
            if (notice == null)
            {
                sliding = false;
                return;
            }
            if (Stamp.text != notice.Stamp) Stamp.text = notice.Stamp;
            if (Text.text != notice.Text) Text.text = notice.Text;
            Root.EnableInClassList(AlertUssClassName, notice.Alert);
            Icon.style.display = notice.Alert ? DisplayStyle.Flex : DisplayStyle.None;
            muted = false;
            Root.EnableInClassList(MutedUssClassName, false);
            sliding = animate();
            slideStart = now;
            if (sliding) Slide(now);
            else SetSlide(0f);
        }

        /// <summary>From one width right of its place to its place, linear over SlideMs.</summary>
        void Slide(double now)
        {
            var t = (now - slideStart) / SlideMs;
            if (t >= 1.0)
            {
                sliding = false;
                SetSlide(0f);
                return;
            }
            SetSlide((float)((1.0 - Math.Max(0.0, t)) * 100.0));
        }

        void SetSlide(float percent)
        {
            if (percent.Equals(slideShown)) return;
            slideShown = percent;
            NoticeElement.style.translate = new Translate(Length.Percent(percent), 0);
        }

        void OnClick()
        {
            if (shown != null) Clicked?.Invoke(shown);
        }

        static T Find<T>(VisualElement root, string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }

        /// <summary>The web's ALARM_ICON (pixelIcons.ts): a 16 x 16 bell of square pixels in the resolved color.</summary>
        internal sealed class AlarmIcon : VisualElement
        {
            static readonly string[] Pattern =
            {
                "................",
                ".......##.......",
                ".....######.....",
                "....########....",
                "...##########...",
                "...##########...",
                "...##########...",
                "...##########...",
                "...##########...",
                "..############..",
                "..############..",
                ".##############.",
                ".##############.",
                ".##############.",
                "................",
                "................",
            };

            public AlarmIcon()
            {
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                var box = contentRect;
                var size = Mathf.Min(box.width, box.height);
                if (size <= 0f) return;
                var cell = size / Pattern.Length;
                var origin = new Vector2(box.x + (box.width - size) * 0.5f, box.y + (box.height - size) * 0.5f);
                var painter = context.painter2D;
                painter.fillColor = resolvedStyle.color;
                for (var row = 0; row < Pattern.Length; row++)
                {
                    var line = Pattern[row];
                    var column = 0;
                    while (column < line.Length)
                    {
                        if (line[column] != '#')
                        {
                            column++;
                            continue;
                        }
                        var start = column;
                        while (column < line.Length && line[column] == '#') column++;
                        var x0 = origin.x + start * cell;
                        var x1 = origin.x + column * cell;
                        var y0 = origin.y + row * cell;
                        var y1 = y0 + cell;
                        painter.BeginPath();
                        painter.MoveTo(new Vector2(x0, y0));
                        painter.LineTo(new Vector2(x1, y0));
                        painter.LineTo(new Vector2(x1, y1));
                        painter.LineTo(new Vector2(x0, y1));
                        painter.ClosePath();
                        painter.Fill();
                    }
                }
            }
        }
    }
}
