using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The amounts that rise from what a command built or removed (the web's BuildFeedback floats)
    /// and from the units that earned or paid money (the web's IncomeFloaters, only for units on
    /// screen): <c>-$X</c> in cloth-red with a 1 px ink outline for a cost, <c>+$X</c> in leaf for
    /// a refund or an income.
    /// Each rises 16 UI pixels and fades out over 1 real second in 8 steps (the web's
    /// <c>steps(8)</c>), centered over its world point, which it follows when the camera moves. A
    /// pool of 16 labels made once; with all 16 in the air the oldest one is taken. A frame with
    /// nothing in the air reads 16 flags and writes nothing; a moving amount writes its place only
    /// when it changed.
    /// </summary>
    public sealed class FloatingAmounts
    {
        public const string UssClassName = "tm-float";
        public const string LabelUssClassName = "tm-float__label";
        public const string RefundUssClassName = "tm-float--refund";
        public const string HiddenUssClassName = "tm-float--hidden";

        public const int PoolSize = 16;
        /// <summary>FLOAT_MS of useBuildFeedback.ts, in seconds.</summary>
        public const float DurationSeconds = 1f;
        /// <summary>How far an amount rises, in UI pixels (the web's 16 * --tm-px).</summary>
        public const float RisePixels = 16f;
        /// <summary>The web's animation runs in steps(8).</summary>
        public const int Steps = 8;

        sealed class Entry
        {
            public VisualElement Holder = null!;
            public Label Label = null!;
            public bool Active;
            public float StartedAt;
            public Vec3 World;
            public int Step = -1;
            public float X = float.NaN;
            public float Y = float.NaN;
        }

        readonly Entry[] pool = new Entry[PoolSize];
        readonly TowerCamera camera;
        readonly Func<float> scale;
        readonly Func<float> clock;
        readonly Func<Vector2>? sizeUi;

        /// <param name="layer">The world layer, under the HUD.</param>
        /// <param name="camera">The tower camera, for the screen place of the world points.</param>
        /// <param name="scale">Screen pixels per UI pixel.</param>
        /// <param name="clock">Real seconds; Time.realtimeSinceStartup when null.</param>
        /// <param name="sizeUi">The panel size in UI pixels, for which units are on screen; without it no income floats.</param>
        public FloatingAmounts(VisualElement layer, TowerCamera camera, Func<float> scale, Func<float>? clock = null, Func<Vector2>? sizeUi = null)
        {
            this.sizeUi = sizeUi;
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            this.camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            this.scale = scale ?? throw new ArgumentNullException(nameof(scale));
            this.clock = clock ?? (() => Time.realtimeSinceStartup);
            for (var index = 0; index < PoolSize; index++)
            {
                // A zero-size holder at the world point; the label inside centers itself over it and stands on it.
                var holder = new VisualElement { name = "tm-float-" + index, pickingMode = PickingMode.Ignore };
                holder.AddToClassList(UssClassName);
                holder.AddToClassList(HiddenUssClassName);
                var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                label.AddToClassList(LabelUssClassName);
                holder.Add(label);
                layer.Add(holder);
                pool[index] = new Entry { Holder = holder, Label = label };
            }
        }

        /// <summary>How many amounts are in the air.</summary>
        public int ActiveCount
        {
            get
            {
                var count = 0;
                foreach (var entry in pool)
                {
                    if (entry.Active) count++;
                }
                return count;
            }
        }

        /// <summary>The label of each pool slot (tests).</summary>
        internal Label LabelAt(int index) => pool[index].Label;

        internal bool ActiveAt(int index) => pool[index].Active;

        /// <summary><c>-$X</c> in cloth-red rising from the world point.</summary>
        public void Cost(double amount, Vec3 world) => Start(UiFormat.SignedMoney(-Math.Abs(amount)), false, world);

        /// <summary><c>+$X</c> in leaf rising from the world point.</summary>
        public void Refund(double amount, Vec3 world) => Start(UiFormat.SignedMoney(Math.Abs(amount)), true, world);

        /// <summary>
        /// Money a unit earned (<c>+$X</c> in leaf) or paid (<c>-$X</c> in cloth-red), rising from the
        /// top center of its cells, when any part of them is in the tower view. False when the unit
        /// is off screen and nothing floats.
        /// </summary>
        public bool Income(double amount, CellRect footprint)
        {
            if (amount == 0 || !OnScreen(footprint)) return false;
            var top = CommandAnchor.TopCenter(footprint);
            if (amount > 0) Refund(amount, top);
            else Cost(amount, top);
            return true;
        }

        /// <summary>True when part of the cells is in the tower view: the panel above the bottom chrome.</summary>
        public bool OnScreen(CellRect footprint)
        {
            if (sizeUi == null) return false;
            var size = sizeUi();
            var left = (float)footprint.X;
            var right = left + footprint.Width;
            var bottom = WorldMap.FloorY(footprint.Level);
            var top = WorldMap.FloorYOfIndex(WorldMap.LevelIndex(footprint.Level) + footprint.Floors);
            if (!GhostLabelPresenter.WorldToPanel(camera, scale(), left, top, out var x0, out var y0)) return false;
            if (!GhostLabelPresenter.WorldToPanel(camera, scale(), right, bottom, out var x1, out var y1)) return false;
            return x1 > 0f && x0 < size.x && y1 > 0f && y0 < size.y - UiScale.BottomChromeUi;
        }

        /// <summary>Takes every amount away (a new tower).</summary>
        public void Clear()
        {
            foreach (var entry in pool)
            {
                if (entry.Active) Stop(entry);
            }
        }

        /// <summary>Moves and fades the amounts in the air. UiRoot calls it once a frame.</summary>
        public void Refresh()
        {
            var now = float.NaN;
            foreach (var entry in pool)
            {
                if (!entry.Active) continue;
                if (float.IsNaN(now)) now = clock();
                var t = (now - entry.StartedAt) / DurationSeconds;
                if (t >= 1f)
                {
                    Stop(entry);
                    continue;
                }
                var step = Mathf.Clamp(Mathf.FloorToInt(t * Steps), 0, Steps - 1);
                if (step != entry.Step)
                {
                    entry.Step = step;
                    entry.Holder.style.opacity = 1f - step / (float)Steps;
                }
                if (!GhostLabelPresenter.WorldToPanel(camera, scale(), entry.World.X, entry.World.Y, out var x, out var y)) continue;
                y -= RisePixels * step / Steps;
                if (Mathf.Abs(x - entry.X) < 0.01f && Mathf.Abs(y - entry.Y) < 0.01f) continue;
                entry.X = x;
                entry.Y = y;
                entry.Holder.style.translate = new Translate(x, y);
            }
        }

        void Start(string text, bool refund, Vec3 world)
        {
            var entry = Free();
            entry.Label.text = text;
            entry.Holder.EnableInClassList(RefundUssClassName, refund);
            entry.Active = true;
            entry.StartedAt = clock();
            entry.World = world;
            entry.Step = -1;
            entry.X = float.NaN;
            entry.Y = float.NaN;
            entry.Holder.EnableInClassList(HiddenUssClassName, false);
            entry.Holder.BringToFront();
            Refresh();
        }

        /// <summary>A free slot, else the one that has been in the air longest.</summary>
        Entry Free()
        {
            Entry? oldest = null;
            foreach (var entry in pool)
            {
                if (!entry.Active) return entry;
                if (oldest == null || entry.StartedAt < oldest.StartedAt) oldest = entry;
            }
            return oldest!;
        }

        static void Stop(Entry entry)
        {
            entry.Active = false;
            entry.Holder.EnableInClassList(HiddenUssClassName, true);
        }
    }
}
