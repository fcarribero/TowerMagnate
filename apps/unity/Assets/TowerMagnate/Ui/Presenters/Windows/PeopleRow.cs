using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The people of a unit window (the web's PeopleRow.tsx): one block per group, with its name and
    /// count when the unit has more than one group, and the group's portraits standing in a row like
    /// a queue at the row factor (UiScale.RowFactor). A crowd that does not fit the width stands
    /// closer, overlapping, and takes another row only when the people would be too covered to tell
    /// apart (queueLayout.ts); a group with columns stands in rows of that many. Each person is
    /// drawn as their own kind (a child at child size), or as the group's kind when the slot does not
    /// know theirs. Someone of the unit
    /// who is not inside it now shows as a silhouette. A click opens that person's window. Show
    /// keeps every element of a person still listed, so the refresh of the slot once a second
    /// bakes nothing and moves nothing under the pointer when nobody came or left.
    /// </summary>
    public sealed class PeopleRow
    {
        public const string UssClassName = "tm-unit__people";
        public const string QueueUssClassName = "tm-unit__queue";
        public const string RowUssClassName = "tm-unit__queue-row";
        public const string GridUssClassName = "tm-unit__queue-row--grid";
        public const string UnmeasuredUssClassName = "tm-unit__queue-row--unmeasured";
        public const string PersonUssClassName = "tm-unit__person";

        /// <summary>How little of a person may show when the queue packs them: this share of the mean width.</summary>
        public const float MinVisibleShare = 0.4f;

        /// <summary>The gap between two people side by side, --space-1 in UI pixels.</summary>
        const float Gap = 2f;

        readonly VisualElement slot;
        readonly PortraitServices portraits;
        readonly Action<string, Vector2?> openPerson;
        readonly string openTip;
        readonly List<Group> groups = new List<Group>();
        readonly HashSet<string> insideScratch = new HashSet<string>();
        int shownFactor;
        float shownScale;
        int shownGeneration = int.MinValue;
        IReadOnlyDictionary<string, string>? kinds;

        sealed class Group
        {
            public string Id = "";
            public VisualElement Root = null!;
            public VisualElement Title = null!;
            public Label Count = null!;
            public VisualElement Queue = null!;
            public int Columns;
            public readonly List<Person> People = new List<Person>();
            public float LaidOutWidth = float.NaN;
            public int LaidOutFactor;
        }

        sealed class Person
        {
            public string Id = "";
            public string Kind = "";
            public VisualElement Button = null!;
            public PortraitImage Image = null!;
        }

        public PeopleRow(VisualElement slot, PortraitServices portraits, StringTable strings, Action<string, Vector2?> openPerson)
        {
            this.slot = slot ?? throw new ArgumentNullException(nameof(slot));
            this.portraits = portraits ?? throw new ArgumentNullException(nameof(portraits));
            this.openPerson = openPerson ?? throw new ArgumentNullException(nameof(openPerson));
            openTip = (strings ?? throw new ArgumentNullException(nameof(strings))).Get(StringKeys.UnitOpenPerson);
        }

        /// <summary>People shown, in all groups (tests).</summary>
        public int PersonCount
        {
            get
            {
                var count = 0;
                foreach (var group in groups) count += group.People.Count;
                return count;
            }
        }

        /// <summary>The portrait of a person in the row, or null (tests).</summary>
        public PortraitImage? PortraitOf(string personId)
        {
            foreach (var group in groups)
            {
                foreach (var person in group.People)
                {
                    if (person.Id == personId) return person.Image;
                }
            }
            return null;
        }

        /// <summary>
        /// The groups of a new build of the unit's slot, the people inside it now and each person's
        /// kind. Allocates only when someone came or left.
        /// </summary>
        public void Show(IReadOnlyList<PeopleGroup> shown, IReadOnlyList<string> inside, IReadOnlyDictionary<string, string>? kinds = null)
        {
            this.kinds = kinds;
            insideScratch.Clear();
            foreach (var id in inside) insideScratch.Add(id);
            var factor = UiScale.RowFactor(portraits.Scale());
            var bare = shown.Count == 1;
            if (!SameGroups(shown))
            {
                // Groups keep their elements by id; a group no longer listed goes.
                var old = new List<Group>(groups);
                groups.Clear();
                slot.Clear();
                foreach (var model in shown)
                {
                    var group = old.Find(item => item.Id == model.Id) ?? NewGroup(model.Id);
                    groups.Add(group);
                    slot.Add(group.Root);
                }
            }
            for (var index = 0; index < shown.Count; index++)
            {
                var model = shown[index];
                var group = groups[index];
                group.Columns = model.Columns;
                group.Title.style.display = bare ? DisplayStyle.None : DisplayStyle.Flex;
                SetText(group.Title[0], model.Label);
                SetText(group.Count, model.People.Count.ToString(CultureInfo.InvariantCulture));
                FillGroup(group, model, factor);
            }
            shownFactor = factor;
            shownScale = portraits.Scale();
            shownGeneration = portraits.Baker.Generation;
        }

        /// <summary>
        /// Once a frame: bakes again only a portrait whose texture the cache no longer has, and every
        /// portrait after a change of the UI scale or a cleared cache; a few compares per person
        /// otherwise, with no allocation.
        /// </summary>
        public void Refresh()
        {
            var scale = portraits.Scale();
            var factor = UiScale.RowFactor(scale);
            var moved = scale != shownScale || portraits.Baker.Generation != shownGeneration;
            for (var groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                var group = groups[groupIndex];
                var people = group.People;
                for (var index = 0; index < people.Count; index++) people[index].Image.Refresh(portraits, factor);
                if (moved) Layout(group, factor);
            }
            if (!moved) return;
            shownFactor = factor;
            shownScale = scale;
            shownGeneration = portraits.Baker.Generation;
        }

        /// <summary>Nobody: the unit has no people blocks (or has gone).</summary>
        public void Clear()
        {
            groups.Clear();
            slot.Clear();
        }

        bool SameGroups(IReadOnlyList<PeopleGroup> shown)
        {
            if (shown.Count != groups.Count) return false;
            for (var index = 0; index < shown.Count; index++)
            {
                if (shown[index].Id != groups[index].Id) return false;
            }
            return true;
        }

        Group NewGroup(string id)
        {
            var group = new Group { Id = id };
            group.Root = new VisualElement { name = "tm-unit-people-" + id };
            group.Root.AddToClassList(UssClassName);
            group.Title = new VisualElement();
            group.Title.AddToClassList("tm-unit__people-title");
            // The title holds the group's name and, on the right, its count.
            group.Title.Add(new Label { enableRichText = false, pickingMode = PickingMode.Ignore });
            group.Count = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            group.Count.AddToClassList("tm-unit__people-count");
            group.Title.Add(group.Count);
            group.Root.Add(group.Title);
            group.Queue = new VisualElement();
            group.Queue.AddToClassList(QueueUssClassName);
            group.Queue.RegisterCallback<GeometryChangedEvent>(_ => Layout(group, shownFactor));
            group.Root.Add(group.Queue);
            return group;
        }

        void FillGroup(Group group, PeopleGroup model, int factor)
        {
            var same = group.People.Count == model.People.Count;
            for (var index = 0; same && index < model.People.Count; index++) same = group.People[index].Id == model.People[index];
            if (!same)
            {
                var old = new Dictionary<string, Person>();
                foreach (var person in group.People) old[person.Id] = person;
                group.People.Clear();
                foreach (var id in model.People)
                {
                    if (!old.TryGetValue(id, out var person)) person = NewPerson(id);
                    else old.Remove(id);
                    group.People.Add(person);
                }
                group.LaidOutWidth = float.NaN;
            }
            for (var index = 0; index < group.People.Count; index++)
            {
                var person = group.People[index];
                person.Kind = kinds != null && kinds.TryGetValue(person.Id, out var kind) ? kind : model.Kind;
                person.Image.ShowPerson(portraits, person.Id, person.Kind, factor);
                person.Image.Away = !insideScratch.Contains(person.Id);
            }
            if (!same) Layout(group, factor);
        }

        Person NewPerson(string id)
        {
            var person = new Person { Id = id, Image = new PortraitImage() };
            person.Button = new VisualElement { name = "tm-unit-person-" + id, tooltip = openTip, userData = id };
            person.Button.AddToClassList(PersonUssClassName);
            person.Button.Add(person.Image);
            person.Button.AddManipulator(new Clickable(() => openPerson(id, person.Button.worldBound.center)));
            return person;
        }

        /// <summary>Puts the people in rows: a fixed number per row for a group with columns, else as queueLayout packs them.</summary>
        void Layout(Group group, int factor)
        {
            var available = group.Queue.contentRect.width;
            var hasWidth = !float.IsNaN(available) && available > 0f;
            if (hasWidth && available == group.LaidOutWidth && factor == group.LaidOutFactor && group.Queue.childCount > 0) return;
            group.LaidOutWidth = hasWidth ? available : float.NaN;
            group.LaidOutFactor = factor;
            var count = group.People.Count;
            var breaks = new bool[count];
            var margins = new float[count];
            if (group.Columns > 0)
            {
                for (var index = 0; index < count; index++)
                {
                    breaks[index] = index > 0 && index % group.Columns == 0;
                    margins[index] = index % group.Columns == 0 ? 0f : Gap;
                }
            }
            else if (hasWidth)
            {
                var widths = new float[count];
                var scale = portraits.Scale();
                for (var index = 0; index < count; index++)
                {
                    var texture = group.People[index].Image.Texture;
                    widths[index] = texture != null ? texture.width / scale : PersonLookWidth(factor, scale);
                }
                QueueLayout(widths, available, Gap, breaks, margins);
            }
            else
            {
                // Not measured yet: one row that wraps with the normal gap, until the box has a width.
                for (var index = 0; index < count; index++) margins[index] = index == 0 ? 0f : Gap;
            }
            group.Queue.Clear();
            VisualElement? row = null;
            for (var index = 0; index < count; index++)
            {
                if (row == null || breaks[index])
                {
                    row = new VisualElement();
                    row.AddToClassList(RowUssClassName);
                    row.EnableInClassList(GridUssClassName, group.Columns > 0);
                    row.EnableInClassList(UnmeasuredUssClassName, group.Columns == 0 && !hasWidth);
                    group.Queue.Add(row);
                }
                var button = group.People[index].Button;
                button.style.marginLeft = margins[index];
                row.Add(button);
            }
        }

        static float PersonLookWidth(int factor, float scale) => Core.PersonLook.FrameWidth * factor / scale;

        /// <summary>
        /// queueLayout.ts: lays a queue out in as few rows as possible. When a row has more people than
        /// its width holds side by side, they move closer and overlap; a new row starts only once the
        /// overlap would leave less than MinVisibleShare of the mean width showing, so every row but the
        /// last is full. All rows take the spacing of the tightest full row. margins[i] is the left
        /// margin of person i (the gap, or negative when overlapping); breaks[i] starts a new row.
        /// </summary>
        public static void QueueLayout(IReadOnlyList<float> widths, float available, float gap, bool[] breaks, float[] margins)
        {
            var count = widths.Count;
            for (var index = 0; index < count; index++)
            {
                breaks[index] = false;
                margins[index] = 0f;
            }
            if (count == 0) return;
            var widest = 0f;
            var sum = 0f;
            foreach (var width in widths)
            {
                widest = Math.Max(widest, width);
                sum += width;
            }
            var minVisible = MinVisibleShare * sum / count;
            var perRowMax = available <= widest || minVisible <= 0f ? 1 : (int)Math.Floor((available - widest) / minVisible) + 1;
            var perRow = Math.Max(1, Math.Min(count, perRowMax));
            var step = gap;
            for (var start = 0; start < count; start += perRow)
            {
                var end = Math.Min(count, start + perRow);
                var inRow = end - start;
                if (inRow == 1) continue;
                var total = 0f;
                for (var index = start; index < end; index++) total += widths[index];
                if (total + gap * (inRow - 1) > available) step = Math.Min(step, (float)Math.Floor((available - total) / (inRow - 1)));
            }
            for (var start = 0; start < count; start += perRow)
            {
                if (start > 0) breaks[start] = true;
                var end = Math.Min(count, start + perRow);
                for (var index = start + 1; index < end; index++) margins[index] = step;
            }
        }

        static void SetText(VisualElement element, string text)
        {
            var label = (Label)element;
            if (label.text != text) label.text = text;
        }
    }
}
