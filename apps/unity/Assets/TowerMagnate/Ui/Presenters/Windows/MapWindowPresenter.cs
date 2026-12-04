using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Mapa de la torre (ui.md 6.7, the web's TowerMapWindow.tsx): 389 wide, the whole site as a
    /// TowerMapImage with a white frame over the part the tower view shows. The picture is painted
    /// again at most once a real second, and only when the frame's LayoutVersion (or the tower)
    /// changed; the frame follows the camera each frame and writes its style only when it moved.
    /// A press or a drag on the map centers the camera on that point.
    /// </summary>
    public sealed class MapWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 389f;
        public const string MapUssClassName = "tm-window--map";
        const double RepaintSeconds = 1.0;

        readonly StringTable strings;
        readonly Func<Vec2> center;
        readonly Func<Vec2> visible;
        readonly Action<float, float> centerOn;
        readonly Func<double> realTime;

        TowerMapImage image = null!;
        int shownEpoch = -1;
        int shownLayout = -1;
        bool painted;
        double lastPaint = double.NegativeInfinity;

        public MapWindowPresenter(WindowEntry entry, StringTable strings, Func<Vec2> center, Func<Vec2> visible, Action<float, float> centerOn,
            Func<double>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.center = center ?? throw new ArgumentNullException(nameof(center));
            this.visible = visible ?? throw new ArgumentNullException(nameof(visible));
            this.centerOn = centerOn ?? throw new ArgumentNullException(nameof(centerOn));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public override float Width => WindowWidth;

        public TowerMapImage Image => image;

        /// <summary>How many times the picture was painted (tests).</summary>
        public int PaintCount { get; private set; }

        protected override void Build(VisualElement body)
        {
            Root.AddToClassList(MapUssClassName);
            SetTitle(strings.Get(StringKeys.MapTitle));
            var holder = new VisualElement { name = "tm-map" };
            holder.AddToClassList("tm-map");
            image = new TowerMapImage { name = "tm-map-image" };
            image.Pressed += CenterAt;
            holder.Add(image);
            body.Add(holder);
        }

        public override void Refresh(RenderFrame frame)
        {
            image.SetFrame(TowerMapPixels.FrameOf(center(), visible()));
            if (frame.Phase != HostPhase.Running || frame.Layout == null) return;
            if (painted && frame.TowerEpoch == shownEpoch && frame.LayoutVersion == shownLayout) return;
            var now = realTime();
            if (painted && now - lastPaint < RepaintSeconds) return;
            lastPaint = now;
            painted = true;
            shownEpoch = frame.TowerEpoch;
            shownLayout = frame.LayoutVersion;
            image.Paint(frame.Layout);
            PaintCount++;
        }

        public override void Closed() => image.Release();

        /// <summary>Centers the tower view on the middle of the map pixel at (mapX, mapY).</summary>
        public void CenterAt(float mapX, float mapY)
        {
            var point = TowerMapPixels.PointToWorld(mapX, mapY);
            centerOn(point.X, point.Y);
        }
    }
}
