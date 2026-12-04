using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The fixed unit panel of the Lupa (the web's anchored UnitWindow and unitAnchor.ts): a unit
    /// window without its close button, beside its unit on screen, at the unit's top right with a
    /// gap of 8 UI pixels, or at its top left when there is no room on the right, whole inside the
    /// window area. It follows the camera and moves only when the camera, the scale, the layout or
    /// its own size changed. While open it holds a Unit entry through WindowHost.Hold, so it counts
    /// toward the four unit entries and shares the slot of a window open on the same unit. It
    /// closes on a press anywhere on the UI outside it (a dialog or the rename window excepted),
    /// on Esc, on leaving the Lupa, and when the limit closes its entry.
    /// </summary>
    public sealed class FixedUnitPanel
    {
        public const string UssClassName = "tm-fixed-panel";
        public const string HiddenUssClassName = "tm-window--placing";
        public const float Gap = 8f;

        readonly VisualElement layer;
        readonly VisualElement clickRoot;
        readonly WindowHost windows;
        readonly UnitServices services;
        readonly TowerCamera camera;
        readonly Func<float> scale;

        WindowEntry? entry;
        UnitWindowPresenter? presenter;
        bool placed;
        float lastCenterX = float.NaN;
        float lastCenterY;
        float lastUnitsPerPixel;
        float lastScale;
        int lastLayoutVersion = -1;
        float lastWidth;
        float lastHeight;
        UiRect lastArea;
        float shownX = float.NaN;
        float shownY = float.NaN;

        /// <param name="layer">The windows layer the panel goes on.</param>
        /// <param name="clickRoot">The UI root whose presses outside the panel close it.</param>
        public FixedUnitPanel(VisualElement layer, VisualElement clickRoot, WindowHost windows, UnitServices services, TowerCamera camera, Func<float> scale)
        {
            this.layer = layer ?? throw new ArgumentNullException(nameof(layer));
            this.clickRoot = clickRoot ?? throw new ArgumentNullException(nameof(clickRoot));
            this.windows = windows ?? throw new ArgumentNullException(nameof(windows));
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            this.camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            this.scale = scale ?? throw new ArgumentNullException(nameof(scale));
            windows.Stack.Closed += OnEntryClosed;
            clickRoot.RegisterCallback<PointerDownEvent>(OnPressAnywhere, TrickleDown.TrickleDown);
        }

        /// <summary>The unit the panel shows, or null when closed.</summary>
        public string? UnitId => presenter?.UnitId;

        public bool IsOpen => presenter != null;

        /// <summary>The window shown as the panel, or null when closed.</summary>
        public UnitWindowPresenter? Presenter => presenter;

        /// <summary>The held stack entry, or null when closed.</summary>
        public WindowEntry? Entry => entry;

        /// <summary>Raised after the panel closed.</summary>
        public event Action? Closed;

        /// <summary>Shows the panel on a unit; a panel open on another unit closes first.</summary>
        public void Open(string unitId)
        {
            if (unitId == null) throw new ArgumentNullException(nameof(unitId));
            if (presenter != null && presenter.UnitId == unitId) return;
            Close();
            // Holding past the limit closes the oldest unit entry before this one is watched.
            var held = windows.Hold(WindowKind.Unit, unitId);
            entry = held;
            presenter = new UnitWindowPresenter(held, services);
            presenter.Mount();
            presenter.Root.AddToClassList(UssClassName);
            presenter.Root.AddToClassList(HiddenUssClassName);
            presenter.Root.name = "tm-fixed-panel";
            presenter.CloseButton.style.display = DisplayStyle.None;
            presenter.Root.RegisterCallback<GeometryChangedEvent>(_ => Place(true));
            layer.Add(presenter.Root);
            placed = false;
            shownX = float.NaN;
            lastCenterX = float.NaN;
            lastLayoutVersion = -1;
        }

        /// <summary>Closes the panel and lets go of its entry (Esc, a press elsewhere, a new tower).</summary>
        public void Close()
        {
            var shown = presenter;
            var held = entry;
            if (shown == null) return;
            presenter = null;
            entry = null;
            shown.Root.RemoveFromHierarchy();
            shown.Closed();
            if (held != null) windows.Release(held);
            Closed?.Invoke();
        }

        /// <summary>Once a frame: the body from its slot, then the place when something it depends on moved.</summary>
        public void Refresh(RenderFrame frame)
        {
            var shown = presenter;
            if (shown == null) return;
            shown.Refresh(frame);
            if (presenter == null) return;
            var center = camera.Center;
            var unitsPerPixel = camera.UnitsPerPixel;
            var uiScale = scale();
            var area = windows.Area;
            if (center.X == lastCenterX && center.Y == lastCenterY && unitsPerPixel == lastUnitsPerPixel && uiScale == lastScale
                && frame.LayoutVersion == lastLayoutVersion && area.Equals(lastArea)) return;
            lastCenterX = center.X;
            lastCenterY = center.Y;
            lastUnitsPerPixel = unitsPerPixel;
            lastScale = uiScale;
            lastLayoutVersion = frame.LayoutVersion;
            lastArea = area;
            Place(false);
        }

        /// <summary>
        /// Where the panel goes for a unit's rectangle on screen (UI pixels) and the panel's size:
        /// the unit's top right plus the gap, else its top left minus the gap and the width, clamped
        /// whole into the area (anchoredPosition).
        /// </summary>
        public static Vector2 Anchored(UiRect unit, Vector2 panel, UiRect area, float gap = Gap)
        {
            var rightX = unit.Right + gap;
            var fitsRight = rightX + panel.x <= area.Right;
            var wantedX = fitsRight ? rightX : unit.X - gap - panel.x;
            var x = Mathf.Round(Clamp(wantedX, area.X, area.Right - panel.x));
            var y = Mathf.Round(Clamp(unit.Y, area.Y, area.Bottom - panel.y));
            return new Vector2(x, y);
        }

        static float Clamp(float value, float min, float max) => Math.Min(Math.Max(value, min), Math.Max(min, max));

        void Place(bool sizeChanged)
        {
            var shown = presenter;
            if (shown == null) return;
            var face = shown.Root.layout;
            if (float.IsNaN(face.width) || face.width <= 0f) return;
            if (sizeChanged && face.width == lastWidth && face.height == lastHeight && placed) return;
            lastWidth = face.width;
            lastHeight = face.height;
            var layout = services.Frame()?.Layout;
            if (layout == null || !TryUnitRect(layout, shown.UnitId, out var unit)) return;
            var at = Anchored(unit, new Vector2(face.width, face.height), windows.Area);
            if (!placed)
            {
                placed = true;
                shown.Root.RemoveFromClassList(HiddenUssClassName);
            }
            if (at.x == shownX && at.y == shownY) return;
            shownX = at.x;
            shownY = at.y;
            shown.Root.style.left = at.x;
            shown.Root.style.top = at.y;
        }

        /// <summary>The unit's or site's rectangle on screen in UI pixels; false when it is not in the layout.</summary>
        bool TryUnitRect(LayoutSnapshot layout, string id, out UiRect rect)
        {
            rect = default;
            foreach (var unit in layout.Units)
            {
                if (unit.Id == id) return ToPanel(unit.X, unit.Level, unit.Width, unit.Height, out rect);
            }
            foreach (var site in layout.Sites)
            {
                if (site.Id == id) return ToPanel(site.X, site.Level, site.Width, site.Height, out rect);
            }
            return false;
        }

        bool ToPanel(int column, int level, int width, int floors, out UiRect rect)
        {
            rect = default;
            var bottom = WorldMap.FloorY(level);
            var top = bottom + floors * WorldMap.FloorHeight;
            if (!GhostLabelPresenter.WorldToPanel(camera, scale(), column, top, out var left, out var y0)) return false;
            if (!GhostLabelPresenter.WorldToPanel(camera, scale(), column + width, bottom, out var right, out var y1)) return false;
            rect = new UiRect(left, y0, right - left, y1 - y0);
            return true;
        }

        void OnEntryClosed(WindowEntry closed)
        {
            // The limit, a new tower or a direct close took the panel's entry: the panel goes with it.
            if (closed != entry) return;
            entry = null;
            Close();
        }

        /// <summary>A press on the UI outside the panel closes it; dialogs and the rename window belong to it.</summary>
        void OnPressAnywhere(PointerDownEvent evt)
        {
            var shown = presenter;
            if (shown == null || !(evt.target is VisualElement target)) return;
            if (shown.Root.Contains(target)) return;
            for (var at = target; at != null; at = at.parent)
            {
                if (at.ClassListContains(DialogHost.HolderUssClassName)) return;
                if (at.name == "tm-window-" + WindowKind.Rename) return;
            }
            Close();
        }
    }
}
