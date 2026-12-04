using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Personas seguidas (ui.md 6.4, the web's FollowedWindow.tsx): 240 wide, "Personas seguidas
    /// (n de 20)" as the title, then one row per followed person with the square of their stress
    /// level, their name, their kind and an x that stops following them; the empty-list text when
    /// nobody is followed. A click on a row centers the camera on the person and opens their
    /// window. The rows are kept by id and updated in place, only when the followed list's Version
    /// moved.
    /// </summary>
    public sealed class FollowedWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 240f;

        readonly PersonServices services;
        readonly List<Row> rows = new List<Row>(FollowedBlock.MaxPeople);
        readonly Dictionary<string, Row> byId = new Dictionary<string, Row>();
        Label empty = null!;
        VisualElement scroll = null!;
        VisualElement list = null!;
        int shownVersion = -1;
        int shownCount = -1;

        sealed class Row
        {
            public string Id = "";
            public VisualElement Root = null!;
            public VisualElement Stress = null!;
            public Label Name = null!;
            public Label Kind = null!;
            public Button Stop = null!;
            public string Level = "";
            public string KindKey = "";
        }

        public FollowedWindowPresenter(WindowEntry entry, PersonServices services) : base(entry)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public override float Width => WindowWidth;

        public int RowCount => rows.Count;

        /// <summary>True while the empty-list text shows.</summary>
        public bool ShowsEmpty => empty.style.display != DisplayStyle.None;

        /// <summary>The name a row shows, or null (tests).</summary>
        public string? NameOf(string id) => byId.TryGetValue(id, out var row) ? row.Name.text : null;

        /// <summary>The x of a row, or null (tests).</summary>
        public Button? StopOf(string id) => byId.TryGetValue(id, out var row) ? row.Stop : null;

        protected override void Build(VisualElement root)
        {
            var tree = Resources.Load<VisualTreeAsset>("Uxml/FollowedWindow");
            if (tree == null) throw new InvalidOperationException("Resources/Uxml/FollowedWindow.uxml is missing");
            tree.CloneTree(root);
            empty = root.Q<Label>("tm-followed-empty") ?? throw new InvalidOperationException("Uxml/FollowedWindow has no tm-followed-empty");
            empty.text = services.Strings.Get(StringKeys.FollowedEmpty);
            scroll = root.Q<VisualElement>("tm-followed-scroll") ?? throw new InvalidOperationException("Uxml/FollowedWindow has no tm-followed-scroll");
            list = root.Q<VisualElement>("tm-followed-list") ?? throw new InvalidOperationException("Uxml/FollowedWindow has no tm-followed-list");
            SetTitle(PersonWindowModel.FollowedTitle(services.Strings, 0));
            Show(Array.Empty<FollowedEntry>());
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var followed = frame.Ui.Followed;
            if (followed.Version == shownVersion) return;
            shownVersion = followed.Version;
            Show(followed.People);
        }

        void Show(IReadOnlyList<FollowedEntry> people)
        {
            var strings = services.Strings;
            // The list refreshes each game minute; a minute that changed nothing allocates nothing.
            if (people.Count != shownCount)
            {
                shownCount = people.Count;
                SetTitle(PersonWindowModel.FollowedTitle(strings, people.Count));
            }
            empty.style.display = people.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            scroll.style.display = people.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;

            var same = rows.Count == people.Count;
            for (var index = 0; same && index < people.Count; index++) same = rows[index].Id == people[index].Id;
            if (!same)
            {
                var old = new Dictionary<string, Row>(byId);
                rows.Clear();
                byId.Clear();
                list.Clear();
                foreach (var person in people)
                {
                    if (!old.TryGetValue(person.Id, out var row)) row = NewRow(person.Id);
                    rows.Add(row);
                    byId[person.Id] = row;
                    list.Add(row.Root);
                }
            }
            for (var index = 0; index < people.Count; index++)
            {
                var person = people[index];
                var row = rows[index];
                SetText(row.Name, person.Name);
                if (person.Kind != row.KindKey)
                {
                    row.KindKey = person.Kind;
                    SetText(row.Kind, PersonWindowModel.KindName(strings, person.Kind));
                }
                var level = PersonWindowModel.StressLevelOf(person.Stress);
                if (level != row.Level)
                {
                    row.Level = level;
                    var rgb = PersonWindowModel.StressColor(level);
                    row.Stress.style.backgroundColor = new StyleColor(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                }
            }
        }

        Row NewRow(string id)
        {
            var row = new Row { Id = id };
            row.Root = new VisualElement { name = "tm-followed-" + id };
            row.Root.AddToClassList("tm-followed__row");
            var open = new VisualElement();
            open.AddToClassList("tm-followed__open");
            open.AddManipulator(new Clickable(() => OpenPerson(id, row.Root.worldBound.center)));
            row.Stress = new VisualElement { pickingMode = PickingMode.Ignore };
            row.Stress.AddToClassList("tm-followed__stress");
            open.Add(row.Stress);
            row.Name = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            row.Name.AddToClassList("tm-followed__name");
            open.Add(row.Name);
            row.Kind = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            row.Kind.AddToClassList("tm-followed__kind");
            open.Add(row.Kind);
            row.Root.Add(open);
            row.Stop = new Button { name = "tm-followed-stop-" + id, tooltip = services.Strings.Get(StringKeys.PersonUnfollow) };
            row.Stop.AddToClassList("tm-followed__stop");
            // The two bars of the window close button's cross.
            foreach (var bar in new[] { "tm-cross--a", "tm-cross--b" })
            {
                var cross = new VisualElement { pickingMode = PickingMode.Ignore };
                cross.AddToClassList("tm-cross");
                cross.AddToClassList(bar);
                row.Stop.Add(cross);
            }
            row.Stop.clicked += () => services.Commands.Submit(new UnfollowPersonCommand { PersonId = id });
            row.Root.Add(row.Stop);
            return row;
        }

        void OpenPerson(string id, Vector2 point)
        {
            services.CenterOnPerson(id);
            services.Windows.Open(WindowKind.Person, id, point);
        }

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
