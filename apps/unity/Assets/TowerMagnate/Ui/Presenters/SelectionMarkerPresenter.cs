using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The selection marker: the green bobbing arrow over the selected person (the person of the
    /// front-most person window) and the yellow line of their trip, from the path of the person's
    /// inspection slot. Each frame it finds the person's record in the taken frame, places the head
    /// where People.shader draws it (PersonPlace) and makes the quads again (MarkerBuilder.Selection,
    /// at most SelectionCapacity); MarkerRenderer sends them to the GPU only when they changed, which
    /// is when the person moved an art pixel, the bob moved a pixel or the path changed. The bob runs
    /// on real time, as the web's performance.now(). Nothing allocates. A person who is not drawn
    /// (not in the frame, or inside with no unit) shows neither the arrow nor the path, as the web's
    /// show(null). The drawn person and the selected unit (SelectedUnit) are handed to Focus,
    /// which blurs the rest of the scene; the unit has no frame of its own.
    /// </summary>
    public sealed class SelectionMarkerPresenter
    {
        /// <summary>The view used while the person's slot is not built yet: no path.</summary>
        internal static readonly PersonInspection NoPath = new PersonInspection();

        readonly MarkerRenderer markers;
        readonly Func<RenderFrame?> frame;
        readonly Func<string?> selected;
        readonly Func<float> lerpT;
        readonly Func<double> animMs;
        readonly Func<double> realMs;
        readonly MarkerQuad[] quads = new MarkerQuad[MarkerRenderer.SelectionCapacity];

        /// <summary>The unit to frame, or null for none. UiRoot sets it.</summary>
        public Func<string?>? SelectedUnit { get; set; }

        /// <summary>The blur around the selection, told each frame which person and unit to keep sharp. UiRoot sets it.</summary>
        public SelectionFocusRenderer? Focus { get; set; }

        int focusPerson;
        UnityEngine.Rect? focusUnit;

        public SelectionMarkerPresenter(MarkerRenderer markers, Func<RenderFrame?> frame, Func<string?> selected, Func<float> lerpT, Func<double> animMs, Func<double> realMs)
        {
            this.markers = markers != null ? markers : throw new ArgumentNullException(nameof(markers));
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.selected = selected ?? throw new ArgumentNullException(nameof(selected));
            this.lerpT = lerpT ?? throw new ArgumentNullException(nameof(lerpT));
            this.animMs = animMs ?? throw new ArgumentNullException(nameof(animMs));
            this.realMs = realMs ?? throw new ArgumentNullException(nameof(realMs));
        }

        /// <summary>The quads handed to the renderer this frame (0 while nothing is selected or drawn).</summary>
        public int QuadCount { get; private set; }

        /// <summary>Test hook: the quad at index (below QuadCount) made this frame.</summary>
        internal MarkerQuad Quad(int index) => quads[index];

        /// <summary>UiRoot calls it once a frame.</summary>
        public void Refresh()
        {
            focusPerson = -1;
            focusUnit = null;
            QuadCount = Build();
            markers.SetSelection(quads, QuadCount);
            if (Focus != null) Focus.SetFocus(focusPerson, focusUnit);
        }

        int Build()
        {
            var current = frame();
            if (current == null || current.Phase != HostPhase.Running) return 0;
            var unitId = SelectedUnit?.Invoke();
            if (unitId != null && current.Layout != null && TryUnitCells(current.Layout, unitId, out var cells))
            {
                var row = WorldMap.LevelIndex(cells.Level);
                var bottom = WorldMap.FloorYOfIndex(row);
                focusUnit = new UnityEngine.Rect(cells.X, bottom, cells.Width, WorldMap.FloorYOfIndex(row + cells.Floors) - bottom);
            }
            var id = selected();
            if (!PersonPlace.TryNumber(id, out var number)) return 0;
            var index = PersonPlace.IndexOf(current.People, current.PeopleCount, number);
            var looks = current.Looks;
            if (index < 0 || looks == null) return 0;
            var record = current.People[index];
            if (record.look >= (uint)Math.Min(current.LookCount, looks.Length)) return 0;
            if (!PersonPlace.TryHead(record, looks[record.look], lerpT(), animMs(), out var head)) return 0;
            focusPerson = index;
            return MarkerBuilder.Selection(ViewOf(current, id!), head, realMs(), quads, 0, out _);
        }

        /// <summary>The cells of a unit or a site by id; false when it is not in the layout.</summary>
        internal static bool TryUnitCells(LayoutSnapshot layout, string id, out CellRect cells)
        {
            foreach (var unit in layout.Units)
            {
                if (unit.Id != id) continue;
                cells = new CellRect(unit.X, unit.Level, unit.Width, unit.Height);
                return true;
            }
            foreach (var site in layout.Sites)
            {
                if (site.Id != id) continue;
                cells = new CellRect(site.X, site.Level, site.Width, site.Height);
                return true;
            }
            cells = default;
            return false;
        }

        /// <summary>The person's live inspection, or NoPath while their slot is empty or gone.</summary>
        internal static PersonInspection ViewOf(RenderFrame current, string id)
        {
            foreach (var slot in current.Ui.Inspections.People)
            {
                if (slot.Status == SlotStatus.Live && string.Equals(slot.Target.Id, id, StringComparison.Ordinal)) return slot.View;
            }
            return NoPath;
        }
    }
}
