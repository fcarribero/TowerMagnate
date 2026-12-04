using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using static TowerMagnate.Client.Ui.TowerWindowParts;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Estrellas (ui.md 6.8, the web's StarsWindow.tsx): 220 wide, the current rank, then the next
    /// step's title, its <c>stars.req.*</c> text, the population bar with "Población {n} de
    /// {target}" under it and the checklist of the step's other requirements (met in ink with a
    /// check, unmet in red with a cross), or "La torre llegó al rango máximo." at Torre; then the
    /// reputation of each segment with a small bar and its level word, and the milestone lines.
    /// Opens from the stars block and never sends a command. The body is written at most once a
    /// real second while the status block, the goals block or the population moves, and at once on
    /// a new tower; rows are kept by id and a refresh writes only the texts that changed.
    /// </summary>
    public sealed class StarsWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 220f;
        const double RefreshSeconds = 1.0;
        const string MetClass = "tm-stars__check--met";

        readonly StringTable strings;
        readonly Func<double> realTime;

        Label current = null!;
        Label max = null!;
        VisualElement next = null!;
        Label nextTitle = null!;
        Label requirement = null!;
        TowerWindowBar bar = null!;
        Label population = null!;
        VisualElement reputationPart = null!;
        VisualElement milestonesPart = null!;
        KeyedRows<StarsCheckLine, CheckRow> checklist = null!;
        KeyedRows<StarsReputationLine, ReputationRow> reputation = null!;
        KeyedRows<StarsMilestoneLine, Label> milestones = null!;
        int shownEpoch = -1;
        int shownStatus = -1;
        int shownGoals = -1;
        int shownPopulation = -1;
        bool filled;
        double lastFill = double.NegativeInfinity;

        sealed class CheckRow
        {
            public VisualElement Root = null!;
            public Label Text = null!;
        }

        sealed class ReputationRow
        {
            public VisualElement Root = null!;
            public TowerWindowBar Bar = null!;
            public Label Level = null!;
        }

        public StarsWindowPresenter(WindowEntry entry, StringTable strings, Func<double>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public override float Width => WindowWidth;

        public string CurrentText => current.text;

        /// <summary>The next step's title, or null at Torre (tests).</summary>
        public string? NextTitleText => next.ClassListContains(HiddenClass) ? null : nextTitle.text;

        public string PopulationText => population.text;

        public double BarValue => bar.Value;

        public int ChecklistCount => checklist.Count;

        protected override void Build(VisualElement body)
        {
            Root.AddToClassList("tm-window--stars");
            SetTitle(strings.Get(StringKeys.StarsTitle));
            var root = new VisualElement { name = "tm-stars" };
            root.AddToClassList("tm-towerwin");
            current = Text();
            current.name = "tm-stars-current";
            root.Add(current);
            max = Fixed(strings.Get(StringKeys.StarsMax));
            max.name = "tm-stars-max";
            root.Add(max);

            next = new VisualElement { name = "tm-stars-next" };
            next.AddToClassList("tm-stars__next");
            nextTitle = Text();
            requirement = Text("tm-towerwin__wrap");
            bar = new TowerWindowBar("tm-stars__bar") { name = "tm-stars-bar" };
            population = Text(StrongClass, "tm-stars__population");
            var checks = new VisualElement { name = "tm-stars-checklist" };
            checks.AddToClassList("tm-stars__checklist");
            next.Add(nextTitle);
            next.Add(requirement);
            next.Add(bar);
            next.Add(population);
            next.Add(checks);
            root.Add(next);
            checklist = new KeyedRows<StarsCheckLine, CheckRow>(checks, line => line.Id, line => NewCheckRow(line.Id), UpdateCheckRow, row => row.Root);

            reputationPart = new VisualElement();
            reputationPart.Add(Fixed(strings.Get(StringKeys.StarsReputation), StrongClass, HeadingClass));
            var reputationList = new VisualElement { name = "tm-stars-reputation" };
            reputationPart.Add(reputationList);
            root.Add(reputationPart);
            reputation = new KeyedRows<StarsReputationLine, ReputationRow>(reputationList, line => line.Segment, NewReputationRow, UpdateReputationRow, row => row.Root);

            milestonesPart = new VisualElement();
            milestonesPart.Add(Fixed(strings.Get(StringKeys.StarsMilestones), StrongClass, HeadingClass));
            var milestoneList = new VisualElement { name = "tm-stars-milestones" };
            milestonesPart.Add(milestoneList);
            root.Add(milestonesPart);
            milestones = new KeyedRows<StarsMilestoneLine, Label>(milestoneList, line => line.Group, _ => Text("tm-towerwin__item", "tm-towerwin__wrap"),
                (label, line) => SetText(label, line.Text), label => label);

            SetShown(max, false);
            SetShown(reputationPart, false);
            SetShown(milestonesPart, false);
            body.Add(root);
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var ui = frame.Ui;
            var newTower = frame.TowerEpoch != shownEpoch;
            if (!newTower && ui.Status.Version == shownStatus && ui.Goals.Version == shownGoals && frame.Population == shownPopulation) return;
            var now = realTime();
            if (!newTower && filled && now - lastFill < RefreshSeconds) return;
            lastFill = now;
            filled = true;
            shownEpoch = frame.TowerEpoch;
            shownStatus = ui.Status.Version;
            shownGoals = ui.Goals.Version;
            shownPopulation = frame.Population;
            Show(StarsModel.Build(ui.Status, ui.Goals, frame.Population, strings));
        }

        /// <summary>Writes a view into the window (tests call it with a model built by hand).</summary>
        public void Show(StarsView view)
        {
            SetText(current, view.Current);
            SetShown(max, view.IsTop);
            SetShown(next, !view.IsTop);
            if (!view.IsTop)
            {
                SetText(nextTitle, view.NextTitle);
                SetText(requirement, view.Requirement);
                bar.Value = view.Progress;
                SetText(population, view.PopulationText);
            }
            checklist.Show(view.Checklist);
            reputation.Show(view.Reputation);
            milestones.Show(view.Milestones);
            SetShown(reputationPart, view.Reputation.Count > 0);
            SetShown(milestonesPart, view.Milestones.Count > 0);
        }

        static CheckRow NewCheckRow(string id)
        {
            var row = new CheckRow { Root = new VisualElement { name = "tm-stars-check-" + id, pickingMode = PickingMode.Ignore } };
            row.Root.AddToClassList("tm-stars__check");
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("tm-stars__mark");
            var check = new ObraIcon { Icon = "check" };
            check.AddToClassList("tm-stars__mark-check");
            mark.Add(check);
            // The two bars of the window close button's cross, for a requirement not met.
            foreach (var part in new[] { "tm-cross--a", "tm-cross--b" })
            {
                var cross = new VisualElement { pickingMode = PickingMode.Ignore };
                cross.AddToClassList("tm-cross");
                cross.AddToClassList(part);
                cross.AddToClassList("tm-stars__mark-cross");
                mark.Add(cross);
            }
            row.Root.Add(mark);
            row.Text = Text("tm-towerwin__wrap", "tm-stars__check-text");
            row.Root.Add(row.Text);
            return row;
        }

        static void UpdateCheckRow(CheckRow row, StarsCheckLine line)
        {
            SetText(row.Text, line.Text);
            if (row.Root.ClassListContains(MetClass) != line.Met) row.Root.EnableInClassList(MetClass, line.Met);
        }

        static ReputationRow NewReputationRow(StarsReputationLine line)
        {
            var row = new ReputationRow { Root = new VisualElement { name = "tm-stars-reputation-" + line.Segment, pickingMode = PickingMode.Ignore } };
            row.Root.AddToClassList("tm-stars__reputation");
            row.Root.Add(Fixed(line.Name, "tm-stars__reputation-name"));
            row.Bar = new TowerWindowBar("tm-towerwin__bar--small");
            row.Root.Add(row.Bar);
            row.Level = Text("tm-stars__reputation-level");
            row.Root.Add(row.Level);
            return row;
        }

        static void UpdateReputationRow(ReputationRow row, StarsReputationLine line)
        {
            row.Bar.Value = line.Value / 100.0;
            SetText(row.Level, line.Level);
        }
    }
}
