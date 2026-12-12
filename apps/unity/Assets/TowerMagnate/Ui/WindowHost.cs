using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The floating windows on the windows layer: one WindowStack, a factory per kind, and the
    /// frames of the open presenters. It places a window the first time it opens (the rules below
    /// live only here), keeps the frames in the stack's order, moves a window when its title bar
    /// is dragged, brings a window to the front when it is clicked, and clamps every window into
    /// the window area when the UI scale or the screen changes.
    /// Default places: inspection windows (unit, person, elevator, lobby) 16 away from the point
    /// they were opened from, on the side with more room, or without a point in the web's cascade
    /// from (40, 40) of the area, 12 per earlier opening modulo 4; Mapa, Finanzas and Música at the top right,
    /// 8 in, below any window already there; Seguidos, Avisos, Estrellas, Objetivos and Pronóstico
    /// at the top left, 8 in, the same way; the rest centered.
    /// <para>
    /// The host's watch follows the stack: an inspection entry (unit, person, elevator, lobby) is
    /// watched when it is added and unwatched when it closes, so a presenter only reads its slot.
    /// An opening past the limit closes the oldest entry, and sends its unwatch, before the new
    /// entry's watch goes out, so the host never runs out of slots while the limits hold. Hold adds
    /// an entry with no presenter (the fixed unit panel's), which counts toward the limits like a
    /// window; Open on a held entry gives it a presenter, and closing that window keeps the entry.
    /// </para>
    /// </summary>
    public sealed class WindowHost
    {
        /// <summary>The window area starts under the top bar...</summary>
        public const float AreaTop = 54f;

        /// <summary>...and ends this far above the bottom of the panel, over the build bar.</summary>
        public const float AreaBottomInset = 143f;

        public const float CornerInset = 8f;

        /// <summary>For this many frames after its first placement, Mapa or Finanzas filling past the area's bottom is placed again.</summary>
        public const int RefillFrames = 10;

        public const float InspectGap = 16f;

        /// <summary>The web's cascade for inspection windows without a point: (40, 40) + (openCount % 4) * 12.</summary>
        public const float CascadeStart = 40f;
        public const float CascadeStep = 12f;
        public const int CascadeSteps = 4;

        public const string PlacingUssClassName = "tm-window--placing";
        public const string FrontUssClassName = "tm-window--front";
        public const string DockedUssClassName = "tm-window--docked";

        readonly VisualElement layer;
        readonly Func<Vector2> sizeUi;
        readonly Dictionary<WindowKind, Func<WindowEntry, WindowPresenter>> factories = new Dictionary<WindowKind, Func<WindowEntry, WindowPresenter>>();
        readonly Dictionary<WindowEntry, WindowPresenter> presenters = new Dictionary<WindowEntry, WindowPresenter>();
        readonly Dictionary<WindowEntry, Vector2?> pending = new Dictionary<WindowEntry, Vector2?>();
        // Windows just placed at their default place: the point they opened beside and the frame they were placed on.
        readonly Dictionary<WindowEntry, (Vector2? Near, int Frame)> atDefault = new Dictionary<WindowEntry, (Vector2?, int)>();
        readonly HashSet<WindowEntry> held = new HashSet<WindowEntry>();
        readonly Action<InspectTarget>? watch;
        readonly Action<InspectTarget>? unwatch;
        readonly List<UiRect> placedScratch = new List<UiRect>();
        WindowPresenter[] refreshScratch = new WindowPresenter[8];
        Drag? drag;

        sealed class Drag
        {
            public WindowPresenter Presenter = null!;
            public int PointerId;
            public Vector2 Start;
            public UiRect StartRect;
        }

        /// <param name="layer">The windows layer; frames are added to it.</param>
        /// <param name="sizeUi">The panel size in UI pixels (W and H).</param>
        /// <param name="watch">SimHost.Watch, called when an inspection entry is added; null without a host.</param>
        /// <param name="unwatch">SimHost.Unwatch, called when it closes.</param>
        public WindowHost(VisualElement layer, Func<Vector2> sizeUi, Action<InspectTarget>? watch = null, Action<InspectTarget>? unwatch = null)
        {
            this.layer = layer ?? throw new ArgumentNullException(nameof(layer));
            this.sizeUi = sizeUi ?? throw new ArgumentNullException(nameof(sizeUi));
            this.watch = watch;
            this.unwatch = unwatch;
            Stack.Closed += OnClosed;
        }

        public WindowStack Stack { get; } = new WindowStack();

        /// <summary>The close button's hover text ("Cerrar", the title of the web kit's close button); empty for none.</summary>
        public string CloseTitle { get; set; } = string.Empty;

        /// <summary>
        /// Where floating windows live: from y 54 to H - 143 over the full width, or inside the
        /// chrome insets when UiRoot set them (the header, the bottom dock and the side docks).
        /// </summary>
        public UiRect Area
        {
            get
            {
                var size = sizeUi();
                var top = ChromeTop ?? AreaTop;
                var bottom = ChromeBottom ?? AreaBottomInset;
                var left = ChromeLeft();
                var right = ChromeRight();
                return new UiRect(left, top, Math.Max(0f, size.x - left - right), Math.Max(0f, size.y - bottom - top));
            }
        }

        /// <summary>UI pixels the header covers at the top; null for the top bar's AreaTop.</summary>
        public float? ChromeTop { get; set; }

        /// <summary>UI pixels the bottom dock covers; null for AreaBottomInset.</summary>
        public float? ChromeBottom { get; set; }

        /// <summary>UI pixels the left dock covers now (0 while it is hidden).</summary>
        public Func<float> ChromeLeft { get; set; } = () => 0f;

        /// <summary>UI pixels the side panel covers now.</summary>
        public Func<float> ChromeRight { get; set; } = () => 0f;

        /// <summary>
        /// The side panel's slot. While set, the inspection windows (unit, person, elevator, lobby)
        /// open docked in it, one at a time, instead of floating: opening one closes the one shown.
        /// </summary>
        public VisualElement? DockSlot { get; set; }

        /// <summary>The window docked in the side panel, or null.</summary>
        public WindowPresenter? Docked
        {
            get
            {
                foreach (var presenter in presenters.Values)
                {
                    if (IsDocked(presenter)) return presenter;
                }
                return null;
            }
        }

        /// <summary>Raised after a window was docked in the side panel or left it.</summary>
        public event Action? DockChanged;

        /// <summary>True for the kinds that dock in the side panel while it exists.</summary>
        public bool Docks(WindowKind kind) => DockSlot != null && IsInspectKind(kind);

        static bool IsInspectKind(WindowKind kind) =>
            kind == WindowKind.Unit || kind == WindowKind.Person || kind == WindowKind.Elevator || kind == WindowKind.Lobby;

        bool IsDocked(WindowPresenter presenter) => presenter.Root.ClassListContains(DockedUssClassName);

        /// <summary>Closes the window docked in the side panel, if any (a click on nothing with the Lupa).</summary>
        public void CloseDocked()
        {
            var docked = Docked;
            if (docked != null) ClosePresenter(docked);
        }

        /// <summary>True while a title bar is dragged; Esc then cancels the drag (CancelDrag).</summary>
        public bool Dragging => drag != null;

        /// <summary>The presenter of the front window, or null when none is open. A held entry without a window is skipped.</summary>
        public WindowPresenter? Front
        {
            get
            {
                var order = Stack.Order;
                for (var index = order.Count - 1; index >= 0; index--)
                {
                    if (presenters.TryGetValue(order[index], out var front)) return front;
                }
                return null;
            }
        }

        /// <summary>True while a window shows; a held entry alone does not count (Esc's CloseWindow step).</summary>
        public bool HasWindows => presenters.Count > 0;

        /// <summary>The presenter of an open window, or null.</summary>
        public WindowPresenter? PresenterOf(WindowKind kind, string? target = null)
        {
            var entry = Stack.Find(kind, target);
            return entry != null && presenters.TryGetValue(entry, out var presenter) ? presenter : null;
        }

        /// <summary>The open windows' presenters, back to front (tests and the shot driver). Allocates.</summary>
        public List<WindowPresenter> Presenters()
        {
            var list = new List<WindowPresenter>(presenters.Count);
            foreach (var entry in Stack.Order)
            {
                if (presenters.TryGetValue(entry, out var presenter)) list.Add(presenter);
            }
            return list;
        }

        /// <summary>
        /// The target the host watches for an entry: units, people, shafts (elevator windows) and
        /// lobbies; null for the other kinds and for an entry without a target.
        /// </summary>
        public static InspectTarget? WatchOf(WindowEntry entry)
        {
            if (entry.Target == null) return null;
            switch (entry.Kind)
            {
                case WindowKind.Unit: return InspectTarget.Unit(entry.Target);
                case WindowKind.Person: return InspectTarget.Person(entry.Target);
                case WindowKind.Elevator: return InspectTarget.Shaft(entry.Target);
                case WindowKind.Lobby: return InspectTarget.Lobby(entry.Target);
                default: return null;
            }
        }

        /// <summary>
        /// Adds an entry with no window for the kind and target (the fixed unit panel's), watched like
        /// a window's, or returns the entry of the window already open on it, which then stays when
        /// that window closes. Past the kind's limit the oldest entry of the kind closes, as when a
        /// window opens.
        /// </summary>
        public WindowEntry Hold(WindowKind kind, string target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            var entry = Stack.Find(kind, target) ?? Add(kind, target);
            held.Add(entry);
            return entry;
        }

        /// <summary>Lets go of a held entry: it closes unless a window shows it, which keeps it.</summary>
        public void Release(WindowEntry entry)
        {
            if (entry == null || !held.Remove(entry)) return;
            if (!presenters.ContainsKey(entry)) Stack.Close(entry);
        }

        /// <summary>True while a holder keeps the entry.</summary>
        public bool IsHeld(WindowEntry entry) => held.Contains(entry);

        /// <summary>A new entry at the front, watched once the stack closed any entry past the limit.</summary>
        WindowEntry Add(WindowKind kind, string? target)
        {
            // The size is known after layout; until then the window waits hidden.
            var entry = Stack.Open(kind, target, new UiRect(0f, 0f, 0f, 0f));
            var watched = WatchOf(entry);
            if (watched.HasValue) watch?.Invoke(watched.Value);
            return entry;
        }

        public void Register(WindowKind kind, Func<WindowEntry, WindowPresenter> factory)
        {
            factories[kind] = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <summary>
        /// Opens a window, or brings the one open for the kind and target to the front. Does
        /// nothing and returns null for a kind without a factory. nearPanelPoint is the panel point
        /// an inspection window opens beside.
        /// </summary>
        public WindowPresenter? Open(WindowKind kind, string? target = null, Vector2? nearPanelPoint = null)
        {
            if (!factories.TryGetValue(kind, out var factory)) return null;
            var existing = Stack.Find(kind, target);
            if (existing != null && presenters.TryGetValue(existing, out var shown))
            {
                Stack.Front(existing);
                SyncOrder();
                return shown;
            }

            // The side panel shows one inspection window: the one there goes first.
            var docks = Docks(kind);
            if (docks) CloseDocked();

            // A held entry gets its window; anything else is a new entry.
            var entry = existing ?? Add(kind, target);
            if (existing != null) Stack.Front(existing);
            WindowPresenter presenter;
            try
            {
                presenter = factory(entry);
                if (presenter.Entry != entry) throw new InvalidOperationException("the factory for " + kind + " made a presenter for another entry");
            }
            catch
            {
                // Leave no entry without a presenter behind, unless a holder keeps it.
                if (!held.Contains(entry)) Stack.Close(entry);
                throw;
            }
            presenter.CloseRequested = ClosePresenter;
            presenter.Mount();
            var root = presenter.Root;
            if (docks)
            {
                presenters[entry] = presenter;
                root.AddToClassList(DockedUssClassName);
                root.style.position = Position.Relative;
                root.style.flexGrow = 1f;
                presenter.FitWidth();
                Wire(presenter);
                DockSlot!.Add(root);
                DockChanged?.Invoke();
                return presenter;
            }
            root.style.position = Position.Absolute;
            Stack.Move(entry, entry.Rect.Sized(presenter.Width, 0f));
            if (!entry.Remembered)
            {
                pending[entry] = nearPanelPoint;
                root.AddToClassList(PlacingUssClassName);
            }
            presenters[entry] = presenter;
            Wire(presenter);
            ApplyBodyLimit(presenter);
            Apply(presenter);
            layer.Add(root);
            SyncOrder();
            return presenter;
        }

        public void Close(WindowKind kind, string? target = null)
        {
            var entry = Stack.Find(kind, target);
            if (entry != null) Stack.Close(entry);
        }

        /// <summary>Opens the window of a kind without target, or closes it when open.</summary>
        public void Toggle(WindowKind kind)
        {
            if (IsOpen(kind)) Close(kind);
            else Open(kind);
        }

        /// <summary>True while a window shows for the kind and target; a held entry alone is not a window.</summary>
        public bool IsOpen(WindowKind kind, string? target = null) => PresenterOf(kind, target) != null;

        /// <summary>Closes the front window (Esc); false when none is open. A held entry stays.</summary>
        public bool CloseFront()
        {
            var front = Front;
            if (front == null) return false;
            ClosePresenter(front);
            return true;
        }

        /// <summary>Closes the windows about things in the tower: unit, person, elevator, lobby and rename.</summary>
        public void CloseTowerBound()
        {
            var order = Stack.Order;
            for (var index = order.Count - 1; index >= 0; index--)
            {
                if (index >= order.Count) continue;
                switch (order[index].Kind)
                {
                    case WindowKind.Unit:
                    case WindowKind.Person:
                    case WindowKind.Elevator:
                    case WindowKind.Lobby:
                    case WindowKind.Rename:
                        Stack.Close(order[index]);
                        break;
                }
            }
        }

        /// <summary>Puts a dragged window back where the drag started.</summary>
        public void CancelDrag()
        {
            if (drag == null) return;
            var current = drag;
            EndDrag();
            Stack.Move(current.Presenter.Entry, current.StartRect);
            Apply(current.Presenter);
        }

        /// <summary>Refreshes every open window; called once a frame by UiRoot.</summary>
        public void Refresh(RenderFrame frame)
        {
            var order = Stack.Order;
            var count = order.Count;
            if (count == 0) return;
            if (refreshScratch.Length < count) refreshScratch = new WindowPresenter[count * 2];
            // A refresh may close windows, so the list is copied first; a held entry has nothing to refresh.
            var shownCount = 0;
            for (var index = 0; index < count; index++)
            {
                if (presenters.TryGetValue(order[index], out var shown)) refreshScratch[shownCount++] = shown;
            }
            count = shownCount;
            for (var index = 0; index < count; index++)
            {
                var presenter = refreshScratch[index];
                refreshScratch[index] = null!;
                if (presenters.ContainsKey(presenter.Entry)) presenter.Refresh(frame);
            }
        }

        /// <summary>Clamps every window into the area and limits each body to it; UiRoot calls it when the scale changes.</summary>
        public void ClampAll()
        {
            var area = Area;
            Stack.ClampAll(area);
            foreach (var presenter in presenters.Values)
            {
                ApplyBodyLimit(presenter);
                Apply(presenter);
            }
        }

        /// <summary>An entry outside any host's stack, for a presenter shown by Preview.</summary>
        public static WindowEntry PreviewEntry(WindowKind kind, string? target = null) => new WindowStack().Open(kind, target, default);

        /// <summary>
        /// Builds a presenter's window to show in place, outside the stack (the UI gallery): it is
        /// not draggable and its close button does nothing.
        /// </summary>
        public static VisualElement Preview(WindowPresenter presenter)
        {
            if (presenter == null) throw new ArgumentNullException(nameof(presenter));
            presenter.Mount();
            presenter.Root.style.position = Position.Relative;
            return presenter.Root;
        }

        /// <summary>
        /// The place of a window opened for the first time, of the given size, in an area that
        /// already holds the others (placed windows only). openIndex is the entry's OpenIndex.
        /// </summary>
        public static UiRect DefaultRect(WindowKind kind, UiRect area, float width, float height, Vector2? near, IReadOnlyList<UiRect> others, int openIndex)
        {
            var size = new UiRect(0f, 0f, width, height);
            switch (kind)
            {
                case WindowKind.Map:
                case WindowKind.Finance:
                case WindowKind.Music:
                    return WindowStack.BelowCoveringInArea(size.At(Math.Max(area.Right - width - CornerInset, area.X), area.Y + CornerInset), others, CornerInset, area);
                case WindowKind.Followed:
                case WindowKind.Avisos:
                case WindowKind.Stars:
                case WindowKind.Goals:
                case WindowKind.Forecast:
                    return WindowStack.BelowCovering(size.At(area.X + CornerInset, area.Y + CornerInset), others, CornerInset);
                case WindowKind.Unit:
                case WindowKind.Person:
                case WindowKind.Elevator:
                case WindowKind.Lobby:
                    return near.HasValue ? Beside(near.Value, size, area) : Cascade(openIndex, size, area);
            }
            return Centered(size, area);
        }

        /// <summary>
        /// The web's place for an inspection window opened without a point (Avisos "Ver", a
        /// Seguidos row): (40, 40) from the area's corner plus 12 per earlier opening, modulo 4,
        /// then moved to fit in the area.
        /// </summary>
        static UiRect Cascade(int openIndex, UiRect size, UiRect area)
        {
            var step = (openIndex % CascadeSteps) * CascadeStep;
            return Fit(size.At(area.X + CascadeStart + step, area.Y + CascadeStart + step), area);
        }

        static UiRect Fit(UiRect rect, UiRect area)
        {
            var x = Math.Max(Math.Min(rect.X, area.Right - rect.Width), area.X);
            var y = Math.Max(Math.Min(rect.Y, area.Bottom - rect.Height), area.Y);
            return rect.At((float)Math.Floor(x + 0.5), (float)Math.Floor(y + 0.5));
        }

        static UiRect Centered(UiRect size, UiRect area)
        {
            var x = area.X + Math.Max((float)Math.Floor((area.Width - size.Width) / 2f), 0f);
            var y = area.Y + Math.Max((float)Math.Floor((area.Height - size.Height) / 2f), 0f);
            return size.At(x, y);
        }

        /// <summary>16 away from the point on the side with more room, top level with it, then moved to fit in the area.</summary>
        static UiRect Beside(Vector2 point, UiRect size, UiRect area)
        {
            var roomRight = area.Right - point.x;
            var roomLeft = point.x - area.X;
            var x = roomRight >= roomLeft ? point.x + InspectGap : point.x - InspectGap - size.Width;
            return Fit(size.At(x, point.y), area);
        }

        void Wire(WindowPresenter presenter)
        {
            var root = presenter.Root;
            root.RegisterCallback<PointerDownEvent>(_ => BringToFront(presenter), TrickleDown.TrickleDown);
            root.RegisterCallback<GeometryChangedEvent>(_ => OnGeometry(presenter));
            presenter.CloseButton.clicked += presenter.Close;
            presenter.CloseButton.tooltip = CloseTitle;
            var bar = presenter.TitleBar;
            bar.RegisterCallback<PointerDownEvent>(evt => OnTitleDown(presenter, evt));
            bar.RegisterCallback<PointerMoveEvent>(evt => OnTitleMove(presenter, evt));
            bar.RegisterCallback<PointerUpEvent>(evt => OnTitleUp(evt.pointerId));
            bar.RegisterCallback<PointerCaptureOutEvent>(_ => { if (drag?.Presenter == presenter) EndDrag(); });
        }

        void BringToFront(WindowPresenter presenter)
        {
            if (!presenters.ContainsKey(presenter.Entry)) return;
            Stack.Front(presenter.Entry);
            SyncOrder();
        }

        void OnTitleDown(WindowPresenter presenter, PointerDownEvent evt)
        {
            if (evt.button != 0 || drag != null || IsDocked(presenter)) return;
            if (evt.target is VisualElement target && presenter.CloseButton.Contains(target)) return;
            drag = new Drag { Presenter = presenter, PointerId = evt.pointerId, Start = evt.position, StartRect = presenter.Entry.Rect };
            atDefault.Remove(presenter.Entry);
            presenter.TitleBar.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        void OnTitleMove(WindowPresenter presenter, PointerMoveEvent evt)
        {
            if (drag == null || drag.Presenter != presenter || drag.PointerId != evt.pointerId) return;
            var delta = (Vector2)evt.position - drag.Start;
            DragTo(presenter, drag.StartRect.At(drag.StartRect.X + delta.x, drag.StartRect.Y + delta.y));
        }

        void OnTitleUp(int pointerId)
        {
            if (drag != null && drag.PointerId == pointerId) EndDrag();
        }

        /// <summary>Moves a window to where a drag puts it, through WindowStack.Clamp.</summary>
        internal void DragTo(WindowPresenter presenter, UiRect wanted)
        {
            atDefault.Remove(presenter.Entry);
            Stack.Move(presenter.Entry, Stack.Clamp(wanted, Area));
            Apply(presenter);
        }

        void EndDrag()
        {
            if (drag == null) return;
            var bar = drag.Presenter.TitleBar;
            var pointerId = drag.PointerId;
            drag = null;
            if (bar.HasPointerCapture(pointerId)) bar.ReleasePointer(pointerId);
        }

        void OnGeometry(WindowPresenter presenter)
        {
            var entry = presenter.Entry;
            if (!presenters.ContainsKey(entry) || IsDocked(presenter)) return;
            var face = presenter.Root.layout;
            if (float.IsNaN(face.width) || face.width <= 0f || face.height <= 0f) return;
            var sized = entry.Rect.Sized(face.width, face.height);
            if (pending.TryGetValue(entry, out var near))
            {
                pending.Remove(entry);
                if (entry.Kind == WindowKind.Map || entry.Kind == WindowKind.Finance) atDefault[entry] = (near, Time.frameCount);
                sized = DefaultRect(entry.Kind, Area, face.width, face.height, near, PlacedRects(entry), entry.OpenIndex);
                presenter.Root.RemoveFromClassList(PlacingUssClassName);
            }
            else if (face.height > entry.Rect.Height && sized.Bottom > Area.Bottom && atDefault.TryGetValue(entry, out var placed)
                && Time.frameCount - placed.Frame <= RefillFrames)
            {
                // Mapa or Finanzas filled just after the first layout (Finanzas' table) and now passes the
                // area's bottom: the window takes its default place again at its full height, beside the
                // other one if need be. Later growth leaves it where it is, so it never jumps under the pointer.
                sized = DefaultRect(entry.Kind, Area, face.width, face.height, placed.Near, PlacedRects(entry), entry.OpenIndex);
            }
            var clamped = Stack.Clamp(sized, Area);
            if (clamped == entry.Rect) return;
            Stack.Move(entry, clamped);
            Apply(presenter);
        }

        List<UiRect> PlacedRects(WindowEntry except)
        {
            placedScratch.Clear();
            foreach (var entry in Stack.Order)
            {
                if (entry != except && presenters.ContainsKey(entry) && !pending.ContainsKey(entry)) placedScratch.Add(entry.Rect);
            }
            return placedScratch;
        }

        void Apply(WindowPresenter presenter)
        {
            if (IsDocked(presenter)) return;
            var rect = presenter.Entry.Rect;
            presenter.Root.style.left = rect.X;
            presenter.Root.style.top = rect.Y;
        }

        void ApplyBodyLimit(WindowPresenter presenter)
        {
            if (IsDocked(presenter)) return;
            presenter.Scroll.style.maxHeight = WindowStack.MaxBodyHeight(Area);
        }

        void SyncOrder()
        {
            var order = Stack.Order;
            for (var index = 0; index < order.Count; index++)
            {
                // An entry the stack just opened has no presenter until Open adds it.
                if (!presenters.TryGetValue(order[index], out var presenter)) continue;
                presenter.Root.BringToFront();
                presenter.Root.EnableInClassList(FrontUssClassName, index == order.Count - 1);
            }
        }

        /// <summary>Closes a window: its entry closes too, unless a holder keeps it.</summary>
        void ClosePresenter(WindowPresenter presenter)
        {
            var entry = presenter.Entry;
            if (!presenters.ContainsKey(entry)) return;
            if (!held.Contains(entry))
            {
                Stack.Close(entry);
                return;
            }
            // The fixed panel holds the entry: only the window goes, and the slot stays watched.
            Detach(entry, presenter);
        }

        void OnClosed(WindowEntry entry)
        {
            held.Remove(entry);
            var watched = WatchOf(entry);
            if (watched.HasValue) unwatch?.Invoke(watched.Value);
            if (presenters.TryGetValue(entry, out var presenter)) Detach(entry, presenter);
        }

        void Detach(WindowEntry entry, WindowPresenter presenter)
        {
            if (drag?.Presenter == presenter) EndDrag();
            var wasDocked = IsDocked(presenter);
            presenters.Remove(entry);
            pending.Remove(entry);
            atDefault.Remove(entry);
            presenter.Root.RemoveFromHierarchy();
            presenter.Closed();
            SyncOrder();
            if (wasDocked) DockChanged?.Invoke();
        }
    }
}
