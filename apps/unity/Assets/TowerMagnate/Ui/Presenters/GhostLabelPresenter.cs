using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Draws what the current tool shows at the pointer: the build ghost or the Topadora's frames as
    /// world markers (MarkerBuilder into MarkerRenderer), and the cost label next to the pointer (the
    /// web's tm-drag-label): the price of what the ghost would build, with "{n} pisos" first for a
    /// shaft, red when the check fails. The quads are made again only when the preview changed, and
    /// the label's text, color and place are written only when they changed, so a steady frame
    /// touches nothing. The label follows the camera from TowerCamera's own view math, as the level
    /// ruler, which also holds when the panel and the camera draw into textures (shots and tests).
    /// </summary>
    public sealed class GhostLabelPresenter
    {
        public const string UssClassName = "tm-ghost-label";
        public const string FailedUssClassName = "tm-ghost-label--failed";
        public const string HiddenUssClassName = "tm-ghost-label--hidden";

        /// <summary>The label's top left corner is this many UI pixels right of and under the pointer.</summary>
        public const float Offset = 12f;

        readonly StringTable strings;
        readonly TowerCamera camera;
        readonly Func<float> scale;
        readonly MarkerRenderer markers;
        readonly MarkerQuad[] quads = new MarkerQuad[MarkerRenderer.Capacity];

        BuildPreview? build;
        DemolishPreview? demolish;
        bool dirty = true;

        // What the quads on the renderer were made from.
        bool shownVisible;
        CellRect shownFootprint;
        bool shownOk;
        bool shownTwoLevels;
        RunKind shownRun;
        readonly List<CellRect> shownCells = new List<CellRect>();

        // What the label shows.
        bool labelShown;
        double labelCost = double.NaN;
        int labelLevels = -1;
        bool labelFailed;
        float labelX = float.NaN;
        float labelY = float.NaN;

        public GhostLabelPresenter(VisualElement layer, StringTable strings, TowerCamera camera, Func<float> scale, MarkerRenderer markers)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            this.scale = scale ?? throw new ArgumentNullException(nameof(scale));
            this.markers = markers != null ? markers : throw new ArgumentNullException(nameof(markers));
            // Rich text off, so a new text does not allocate in the text generation.
            Label = new Label { name = "tm-ghost-label", pickingMode = PickingMode.Ignore, enableRichText = false };
            Label.AddToClassList(UssClassName);
            Label.AddToClassList(HiddenUssClassName);
            layer.Add(Label);
        }

        /// <summary>The cost label, on the world layer.</summary>
        public Label Label { get; }

        /// <summary>The world point (x, y) on the tower front under the pointer; null hides the label.</summary>
        public Vector2? PointerWorld { get; set; }

        /// <summary>The quads handed to the renderer the last time the preview changed.</summary>
        public int QuadCount { get; private set; }

        /// <summary>True when the last quads did not all fit in MarkerRenderer.Capacity.</summary>
        public bool Truncated { get; private set; }

        /// <summary>Test hook: how many times the quads were made again.</summary>
        internal int Rebuilds { get; private set; }

        /// <summary>The previews to draw: a build tool's, the Topadora's, or none (both null).</summary>
        public void Track(BuildPreview? buildPreview, DemolishPreview? demolishPreview)
        {
            if (buildPreview == build && demolishPreview == demolish) return;
            build = buildPreview;
            demolish = demolishPreview;
            dirty = true;
        }

        /// <summary>Makes the quads again when the preview changed and moves the label. UiRoot calls it once a frame.</summary>
        public void Refresh()
        {
            if (dirty || Changed()) Rebuild();
            RefreshLabel();
        }

        bool Changed()
        {
            if (build != null)
            {
                return build.Visible != shownVisible || (build.Visible &&
                    (!build.Footprint.Equals(shownFootprint) || build.Ok != shownOk || build.TwoLevels != shownTwoLevels));
            }
            if (demolish != null)
            {
                var cells = demolish.Cells;
                if (demolish.Run != shownRun || cells.Count != shownCells.Count) return true;
                for (var index = 0; index < cells.Count; index++)
                {
                    if (!cells[index].Equals(shownCells[index])) return true;
                }
            }
            return false;
        }

        void Rebuild()
        {
            dirty = false;
            Rebuilds++;
            var count = 0;
            var truncated = false;
            shownCells.Clear();
            shownVisible = false;
            shownRun = RunKind.None;
            if (build != null)
            {
                shownVisible = build.Visible;
                shownFootprint = build.Footprint;
                shownOk = build.Ok;
                shownTwoLevels = build.TwoLevels;
                count = MarkerBuilder.Ghost(build, quads, 0, out truncated);
            }
            else if (demolish != null)
            {
                shownRun = demolish.Run;
                var cells = demolish.Cells;
                for (var index = 0; index < cells.Count; index++) shownCells.Add(cells[index]);
                count = MarkerBuilder.Demolish(demolish, quads, 0, out truncated);
            }
            QuadCount = count;
            Truncated = truncated;
            markers.SetQuads(quads, count);
        }

        void RefreshLabel()
        {
            var pointer = PointerWorld;
            var show = build != null && build.Visible && pointer.HasValue;
            if (show != labelShown)
            {
                labelShown = show;
                Label.EnableInClassList(HiddenUssClassName, !show);
            }
            if (!show) return;

            var preview = build!;
            if (preview.Cost != labelCost || preview.Levels != labelLevels)
            {
                labelCost = preview.Cost;
                labelLevels = preview.Levels;
                Label.text = preview.Levels > 0
                    ? strings.Format(StringKeys.ShaftSpanCost,
                        ("n", preview.Levels.ToString(CultureInfo.InvariantCulture)),
                        ("price", UiFormat.Money(preview.Cost)))
                    : UiFormat.Money(preview.Cost);
            }
            var failed = !preview.Ok;
            if (failed != labelFailed)
            {
                labelFailed = failed;
                Label.EnableInClassList(FailedUssClassName, failed);
            }

            var pixels = scale();
            var unitsPerPixel = camera.UnitsPerPixel;
            if (pixels <= 0f || unitsPerPixel <= 0f) return;
            // World units per UI pixel; the top left of the panel is the top left of the view.
            var unitsPerUi = unitsPerPixel * pixels;
            var center = camera.Center;
            var visible = camera.Visible;
            var x = (pointer!.Value.x - (center.X - visible.X / 2f)) / unitsPerUi + Offset;
            var y = (center.Y + visible.Y / 2f - pointer.Value.y) / unitsPerUi + Offset;
            if (Mathf.Abs(x - labelX) < 0.001f && Mathf.Abs(y - labelY) < 0.001f) return;
            labelX = x;
            labelY = y;
            Label.style.translate = new Translate(x, y);
        }
    }
}
