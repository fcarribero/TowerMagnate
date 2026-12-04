using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>An open window: its kind, its target (a unit, person or shaft id, or null) and its frame in UI pixels.</summary>
    public sealed class WindowEntry
    {
        internal WindowEntry(WindowKind kind, string? target, UiRect rect, int openedAt, bool remembered)
        {
            Kind = kind;
            Target = target;
            Rect = rect;
            OpenedAt = openedAt;
            Remembered = remembered;
        }

        public WindowKind Kind { get; }

        public string? Target { get; }

        /// <summary>The frame in UI pixels. WindowStack.Move changes it.</summary>
        public UiRect Rect { get; internal set; }

        /// <summary>True when the window came back to the place the player left it earlier in the session.</summary>
        public bool Remembered { get; }

        /// <summary>Opening order; the oldest of a kind closes first past the kind's limit.</summary>
        internal int OpenedAt { get; }

        /// <summary>How many windows the stack opened before this one (the web's openCount at its opening).</summary>
        public int OpenIndex => OpenedAt;

        public override string ToString() => Kind + (Target == null ? "" : ":" + Target) + " " + Rect;
    }

    /// <summary>
    /// The open windows, back to front, with the limits per kind and the places windows were left,
    /// a port of the web's <c>ui/kit/windowStack.ts</c>. Opening a window that is already open
    /// brings it to the front. Past the limit of a kind (4 unit, 4 person, 2 elevator, 1 of the
    /// rest), the oldest window of that kind closes. A window opened again during the session comes
    /// back where it was left. Clamping keeps 24 x 12 UI pixels of the title bar inside the area.
    /// </summary>
    public sealed class WindowStack
    {
        /// <summary>Width of the title bar that stays inside the area (the web's UI-04).</summary>
        public const float KeepWidth = 24f;

        /// <summary>Height of the title bar that stays above the bottom of the area.</summary>
        public const float KeepHeight = 12f;

        /// <summary>A window body stops this far short of the area height and scrolls.</summary>
        public const float TallMargin = 24f;

        readonly List<WindowEntry> order = new List<WindowEntry>();
        readonly Dictionary<(WindowKind, string?), (float X, float Y)> lastPlaces = new Dictionary<(WindowKind, string?), (float, float)>();
        int openCount;

        /// <summary>Raised for every window that closes, by Close or past its kind's limit.</summary>
        public event Action<WindowEntry>? Closed;

        /// <summary>Back to front: the last one is the front window.</summary>
        public IReadOnlyList<WindowEntry> Order => order;

        public static int Limit(WindowKind kind)
        {
            switch (kind)
            {
                case WindowKind.Unit:
                case WindowKind.Person:
                    return 4;
                case WindowKind.Elevator:
                    return 2;
                default:
                    return 1;
            }
        }

        /// <summary>The tallest a window body gets: the area height less 24; taller content scrolls.</summary>
        public static float MaxBodyHeight(UiRect area) => Math.Max(0f, area.Height - TallMargin);

        /// <summary>Moves a candidate down until it covers none of the others, each time to gap below the one in the way.</summary>
        public static UiRect BelowCovering(UiRect candidate, IReadOnlyList<UiRect> others, float gap)
        {
            var sorted = new List<UiRect>(others);
            sorted.Sort((a, b) => a.Y.CompareTo(b.Y));
            var placed = candidate;
            foreach (var other in sorted)
            {
                if (placed.Overlaps(other)) placed = placed.At(placed.X, other.Bottom + gap);
            }
            return placed;
        }

        /// <summary>
        /// BelowCovering kept inside the area: a window that would pass the area's bottom moves up
        /// to end there (no higher than gap below the area's top). If that covers a window, it goes
        /// to the left of the window it would cover instead, again below any in the way there. If
        /// the left has no room either, the moved-up place stands.
        /// </summary>
        public static UiRect BelowCoveringInArea(UiRect candidate, IReadOnlyList<UiRect> others, float gap, UiRect area)
        {
            var below = BelowCovering(candidate, others, gap);
            if (below.Bottom <= area.Bottom) return below;
            var up = below.At(below.X, Math.Max(area.Bottom - below.Height, area.Y + gap));
            var covering = -1;
            for (var index = 0; index < others.Count; index++)
            {
                if (up.Overlaps(others[index]) && (covering < 0 || others[index].X < others[covering].X)) covering = index;
            }
            if (covering < 0) return up;
            var left = BelowCovering(candidate.At(others[covering].X - gap - candidate.Width, candidate.Y), others, gap);
            // A window taller than the area cannot end inside it; at the top of its column it is as far in as it goes.
            var fits = left.Bottom <= area.Bottom || left.Y == candidate.Y;
            return left.X >= area.X && fits ? left : up;
        }

        /// <summary>
        /// Opens a window at the front, or brings the one open for the same kind and target to the
        /// front and returns it. A new window takes the place it was last left at, else defaultRect;
        /// its size is always defaultRect's.
        /// </summary>
        public WindowEntry Open(WindowKind kind, string? target, UiRect defaultRect)
        {
            var open = Find(kind, target);
            if (open != null)
            {
                Front(open);
                return open;
            }
            var remembered = lastPlaces.TryGetValue((kind, target), out var place);
            var rect = remembered ? defaultRect.At(place.X, place.Y) : defaultRect;
            var entry = new WindowEntry(kind, target, rect, openCount++, remembered);
            order.Add(entry);
            var limit = Limit(kind);
            while (CountOf(kind) > limit) Close(OldestOf(kind));
            return entry;
        }

        public void Close(WindowEntry entry)
        {
            if (!order.Remove(entry)) return;
            // A window with no height yet was never laid out and placed; it has no place to remember.
            if (entry.Rect.Height > 0f) lastPlaces[(entry.Kind, entry.Target)] = (entry.Rect.X, entry.Rect.Y);
            Closed?.Invoke(entry);
        }

        /// <summary>Drops the place a closed window of this kind and target was left at, so its next opening takes the default place.</summary>
        public void ForgetPlace(WindowKind kind, string? target = null) => lastPlaces.Remove((kind, target));

        /// <summary>Drops every remembered place (a new tower): each window opens next at its default place.</summary>
        public void ForgetPlaces() => lastPlaces.Clear();

        public void Front(WindowEntry entry)
        {
            var index = order.IndexOf(entry);
            if (index < 0 || index == order.Count - 1) return;
            order.RemoveAt(index);
            order.Add(entry);
        }

        /// <summary>Sets the frame of an open window (a drag, a placement, a size measured after layout).</summary>
        public void Move(WindowEntry entry, UiRect rect)
        {
            if (order.Contains(entry)) entry.Rect = rect;
        }

        public WindowEntry? Find(WindowKind kind, string? target)
        {
            foreach (var entry in order)
            {
                if (entry.Kind == kind && entry.Target == target) return entry;
            }
            return null;
        }

        /// <summary>
        /// The window moved so that at least 24 UI pixels of its title bar's width and 12 of its height
        /// stay inside the area, and its top stays below the area's top; whole UI pixels.
        /// </summary>
        public UiRect Clamp(UiRect window, UiRect area)
        {
            var minX = area.X + KeepWidth - window.Width;
            var maxX = area.Right - KeepWidth;
            var maxY = area.Bottom - KeepHeight;
            var x = RoundHalfUp(Math.Min(Math.Max(window.X, minX), maxX));
            var y = RoundHalfUp(Math.Min(Math.Max(window.Y, area.Y), Math.Max(maxY, area.Y)));
            return window.At(x, y);
        }

        /// <summary>Clamps every open window into the area (after a resize or a scale change).</summary>
        public void ClampAll(UiRect area)
        {
            foreach (var entry in order) entry.Rect = Clamp(entry.Rect, area);
        }

        /// <summary>Halves round up, as JavaScript's Math.round.</summary>
        static float RoundHalfUp(float value) => (float)Math.Floor(value + 0.5);

        int CountOf(WindowKind kind)
        {
            var count = 0;
            foreach (var entry in order)
            {
                if (entry.Kind == kind) count++;
            }
            return count;
        }

        WindowEntry OldestOf(WindowKind kind)
        {
            WindowEntry? oldest = null;
            foreach (var entry in order)
            {
                if (entry.Kind == kind && (oldest == null || entry.OpenedAt < oldest.OpenedAt)) oldest = entry;
            }
            return oldest!;
        }
    }
}
