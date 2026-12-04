using System;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using static TowerMagnate.Client.Ui.TowerWindowParts;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Objetivos (the web's GoalsWindow.tsx): 260 wide. Contratos de la ciudad, each open contract
    /// with its goal, a bar and "{current} de {target} · Paga {amount} · Quedan {n} días", or the
    /// no-contracts text, and the contracts done; Pedidos de la gente with its help text, the open
    /// requests and the requests done; Visitas with the visitor's line and the visits done; Premios
    /// del mes with its help text, the five awards, the last ceremony and the awards won. Opens
    /// from the Objetivos button and never sends a command. The body is written at most once a
    /// real second while the goals block or the game day moves, and at once on a new tower; rows
    /// are kept by id and a refresh writes only the texts that changed.
    /// </summary>
    public sealed class GoalsWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 260f;
        const double RefreshSeconds = 1.0;

        readonly StringTable strings;
        readonly Func<double> realTime;

        Label noContracts = null!;
        Label contractsDone = null!;
        Label noRequests = null!;
        VisualElement requestList = null!;
        Label requestsDone = null!;
        Label visit = null!;
        Label visitsDone = null!;
        Label lastAwards = null!;
        Label awardsWon = null!;
        KeyedRows<GoalsContractLine, ContractRow> contracts = null!;
        KeyedRows<GoalsLine, BulletRow> requests = null!;
        KeyedRows<GoalsLine, BulletRow> awards = null!;
        int shownEpoch = -1;
        int shownGoals = -1;
        double shownDay = double.NaN;
        bool filled;
        double lastFill = double.NegativeInfinity;

        sealed class ContractRow
        {
            public VisualElement Root = null!;
            public Label Goal = null!;
            public TowerWindowBar Bar = null!;
            public Label Meta = null!;
        }

        sealed class BulletRow
        {
            public VisualElement Root = null!;
            public Label Text = null!;
        }

        public GoalsWindowPresenter(WindowEntry entry, StringTable strings, Func<double>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public override float Width => WindowWidth;

        public int ContractCount => contracts.Count;

        /// <summary>The meta line of a contract, or null (tests).</summary>
        public string? ContractMeta(int id) => contracts.Find(id.ToString(CultureInfo.InvariantCulture))?.Meta.text;

        public string ContractsDoneText => contractsDone.text;

        public string VisitText => visit.text;

        protected override void Build(VisualElement body)
        {
            Root.AddToClassList("tm-window--goals");
            SetTitle(strings.Get(StringKeys.GoalsTitle));
            var root = new VisualElement { name = "tm-goals" };
            root.AddToClassList("tm-towerwin");

            root.Add(Fixed(strings.Get(StringKeys.GoalsContracts), StrongClass));
            noContracts = Fixed(strings.Get(StringKeys.GoalsNoContracts), "tm-towerwin__wrap");
            root.Add(noContracts);
            var contractList = new VisualElement { name = "tm-goals-contracts" };
            root.Add(contractList);
            contracts = new KeyedRows<GoalsContractLine, ContractRow>(contractList, line => line.Id.ToString(CultureInfo.InvariantCulture),
                NewContractRow, UpdateContractRow, row => row.Root);
            contractsDone = Text("tm-goals__done");
            root.Add(contractsDone);

            root.Add(Fixed(strings.Get(StringKeys.GoalsRequests), StrongClass, HeadingClass));
            root.Add(Fixed(strings.Get(StringKeys.GoalsRequestsHow), "tm-towerwin__wrap"));
            noRequests = Fixed(strings.Get(StringKeys.GoalsNoRequests), "tm-towerwin__wrap");
            root.Add(noRequests);
            requestList = BulletList("tm-goals-requests");
            root.Add(requestList);
            requests = new KeyedRows<GoalsLine, BulletRow>(requestList, line => line.Id, line => NewBulletRow("tm-goals-request-" + line.Id), UpdateBulletRow, row => row.Root);
            requestsDone = Text();
            root.Add(requestsDone);

            root.Add(Fixed(strings.Get(StringKeys.GoalsVisits), StrongClass, HeadingClass));
            visit = Text("tm-towerwin__wrap");
            visit.name = "tm-goals-visit";
            root.Add(visit);
            visitsDone = Text();
            root.Add(visitsDone);

            root.Add(Fixed(strings.Get(StringKeys.GoalsAwards), StrongClass, HeadingClass));
            root.Add(Fixed(strings.Get(StringKeys.GoalsAwardsHow), "tm-towerwin__wrap"));
            var awardList = BulletList("tm-goals-awards");
            root.Add(awardList);
            awards = new KeyedRows<GoalsLine, BulletRow>(awardList, line => line.Id, line => NewBulletRow("tm-goals-award-" + line.Id), UpdateBulletRow, row => row.Root);
            lastAwards = Text("tm-towerwin__wrap");
            lastAwards.name = "tm-goals-last-awards";
            root.Add(lastAwards);
            awardsWon = Text();
            root.Add(awardsWon);

            SetShown(lastAwards, false);
            body.Add(root);
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var goals = frame.Ui.Goals;
            var day = GoalsModel.DayStart(frame.Step);
            var newTower = frame.TowerEpoch != shownEpoch;
            if (!newTower && goals.Version == shownGoals && day.Equals(shownDay)) return;
            var now = realTime();
            if (!newTower && filled && now - lastFill < RefreshSeconds) return;
            lastFill = now;
            filled = true;
            shownEpoch = frame.TowerEpoch;
            shownGoals = goals.Version;
            shownDay = day;
            Show(GoalsModel.Build(goals, frame.Step, strings));
        }

        /// <summary>Writes a view into the window.</summary>
        public void Show(GoalsView view)
        {
            SetShown(noContracts, view.Contracts.Count == 0);
            contracts.Show(view.Contracts);
            SetText(contractsDone, view.ContractsDone);
            SetShown(noRequests, view.Requests.Count == 0);
            SetShown(requestList, view.Requests.Count > 0);
            requests.Show(view.Requests);
            SetText(requestsDone, view.RequestsDone);
            SetText(visit, view.Visit);
            SetText(visitsDone, view.VisitsDone);
            awards.Show(view.Awards);
            SetShown(lastAwards, view.LastAwards != null);
            if (view.LastAwards != null) SetText(lastAwards, view.LastAwards);
            SetText(awardsWon, view.AwardsWon);
        }

        static VisualElement BulletList(string name)
        {
            var list = new VisualElement { name = name };
            list.AddToClassList("tm-goals__list");
            return list;
        }

        static ContractRow NewContractRow(GoalsContractLine line)
        {
            var row = new ContractRow { Root = new VisualElement { name = "tm-goals-contract-" + line.Id.ToString(CultureInfo.InvariantCulture) } };
            row.Root.AddToClassList("tm-goals__contract");
            row.Goal = Text(StrongClass, "tm-towerwin__wrap");
            row.Bar = new TowerWindowBar("tm-goals__bar");
            row.Meta = Text("tm-towerwin__wrap");
            row.Root.Add(row.Goal);
            row.Root.Add(row.Bar);
            row.Root.Add(row.Meta);
            return row;
        }

        static void UpdateContractRow(ContractRow row, GoalsContractLine line)
        {
            SetText(row.Goal, line.Goal);
            row.Bar.Value = line.Progress;
            SetText(row.Meta, line.Meta);
        }

        static BulletRow NewBulletRow(string name)
        {
            var row = new BulletRow { Root = new VisualElement { name = name, pickingMode = PickingMode.Ignore } };
            row.Root.AddToClassList("tm-goals__item");
            var bullet = new VisualElement { pickingMode = PickingMode.Ignore };
            bullet.AddToClassList("tm-goals__bullet");
            row.Root.Add(bullet);
            row.Text = Text("tm-towerwin__wrap", "tm-goals__item-text");
            row.Root.Add(row.Text);
            return row;
        }

        static void UpdateBulletRow(BulletRow row, GoalsLine line) => SetText(row.Text, line.Text);
    }
}
