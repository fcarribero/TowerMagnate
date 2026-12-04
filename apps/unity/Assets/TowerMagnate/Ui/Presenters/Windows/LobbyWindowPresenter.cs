using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The lobby window (the web's LobbyWindows.tsx): 200 wide, "Lobby · Piso n" as the title and the
    /// "Mejoras" rows with the level as n/max and "Comprar {price}" or "Máximo", drawn like the unit
    /// window's upgrades. It reads the lobby slot WindowHost watches for its entry; the rows are
    /// written again when the slot's Version moves, and only the buttons' on and off when the money
    /// moves. A Gone slot keeps the last rows under "Ya no está en la torre." with the buttons off.
    /// </summary>
    public sealed class LobbyWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 200f;
        const string UxmlPath = "Uxml/LobbyWindow";
        const string HiddenClass = "tm-elevator--hidden";

        static VisualTreeAsset? template;

        readonly UnitServices services;
        readonly StringTable strings;
        readonly InspectTarget target;
        readonly List<UpgradeView> upgrades = new List<UpgradeView>();
        readonly Dictionary<string, string?> tips = new Dictionary<string, string?>();

        Label goneNote = null!;
        VisualElement upgradesBox = null!;
        VisualElement rows = null!;
        int shownVersion = -1;
        SlotStatus shownStatus = SlotStatus.Empty;
        double shownMoney = double.NaN;
        bool gone;
        bool titled;

        public LobbyWindowPresenter(WindowEntry entry, UnitServices services) : base(entry)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            strings = services.Strings;
            if (entry.Target == null) throw new ArgumentException("A lobby window needs its lobby id", nameof(entry));
            LobbyId = entry.Target;
            target = InspectTarget.Lobby(LobbyId);
        }

        public override float Width => WindowWidth;

        /// <summary>"l1x40": the base level and the first column.</summary>
        public string LobbyId { get; }

        public SlotStatus Status => shownStatus;

        /// <summary>The Comprar button of an upgrade, or null when the lobby has no such upgrade.</summary>
        public Button? BuyButton(string upgradeId) => rows.Q<Button>("tm-lobby-upgrade-buy-" + upgradeId);

        /// <summary>The n/max text of an upgrade's row, or null.</summary>
        public string? LevelText(string upgradeId)
        {
            foreach (var row in rows.Children())
            {
                if (row.userData is string id && id == upgradeId) return ((Label)row[1]).text;
            }
            return null;
        }

        protected override void Build(VisualElement body)
        {
            Template().CloneTree(body);
            goneNote = Find<Label>("tm-lobby-gone");
            goneNote.text = strings.Get(StringKeys.GoneFromTower);
            upgradesBox = Find<VisualElement>("tm-lobby-upgrades");
            Find<Label>("tm-lobby-upgrades-title").text = strings.Get(StringKeys.UnitUpgrades);
            rows = Find<VisualElement>("tm-lobby-upgrade-rows");
            Show(goneNote, false);
            Show(upgradesBox, false);
            // The level is in the id; the title needs no slot.
            SetTitle(LevelOf(LobbyId) is int level ? UnitWindowModel.UnitTitle(strings, null, "lobby", level) : "");
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            if (frame.Ui.Inspections.TryFind(target, out InspectionSlot<LobbyInspection> slot) && (slot.Version != shownVersion || slot.Status != shownStatus))
            {
                shownVersion = slot.Version;
                if (slot.Status == SlotStatus.Live) ShowLive(slot.View, frame.Money);
                else if (slot.Status == SlotStatus.Gone) ShowGone();
                shownStatus = slot.Status;
                return;
            }
            if (shownStatus == SlotStatus.Live && frame.Money != shownMoney) UpdateButtons(frame.Money);
        }

        public override void Closed() => services.Tooltip.Hide();

        void ShowLive(LobbyInspection view, double money)
        {
            gone = false;
            Show(goneNote, false);
            upgrades.Clear();
            upgrades.AddRange(view.Upgrades);
            if (!titled)
            {
                titled = true;
                SetTitle(UnitWindowModel.UnitTitle(strings, null, "lobby", view.Level));
            }
            var list = UnitWindowModel.UpgradeRows(upgrades, money, false, strings);
            Show(upgradesBox, list.Count > 0);
            if (!SameShape(list))
            {
                rows.Clear();
                foreach (var row in list)
                {
                    var upgradeId = row.Id;
                    var line = new VisualElement { name = "tm-lobby-upgrade-" + upgradeId, userData = upgradeId };
                    line.AddToClassList("tm-unit__upgrade");
                    line.Add(Text("tm-unit__upgrade-name"));
                    line.Add(Text("tm-unit__upgrade-level"));
                    var holder = new VisualElement();
                    holder.AddToClassList("tm-unit__action");
                    var button = new Button { name = "tm-lobby-upgrade-buy-" + upgradeId };
                    button.AddToClassList("tm-button");
                    button.clicked += () => Buy(upgradeId);
                    holder.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        if (tips.TryGetValue(upgradeId, out var tip) && tip != null) services.Tooltip.ShowAfterDelay(holder, tip, true);
                    });
                    holder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(holder));
                    holder.Add(button);
                    line.Add(holder);
                    rows.Add(line);
                }
            }
            for (var index = 0; index < list.Count; index++)
            {
                var line = rows[index];
                SetText(line[0], list[index].Label);
                SetText(line[1], list[index].LevelText);
                var button = (Button)line[2][0];
                var text = list[index].PriceText == null
                    ? strings.Upper(StringKeys.UnitUpgradeMax)
                    : strings.UpperOf(strings.Get(StringKeys.UnitUpgradeBuy) + " " + list[index].PriceText);
                if (button.text != text) button.text = text;
            }
            UpdateButtons(money);
        }

        void ShowGone()
        {
            gone = true;
            Show(goneNote, true);
            foreach (var button in rows.Query<Button>().ToList()) button.SetEnabled(false);
        }

        /// <summary>Each Comprar on or off for the money, as UpgradeRows decides it, without a new list.</summary>
        void UpdateButtons(double money)
        {
            shownMoney = money;
            for (var index = 0; index < upgrades.Count && index < rows.childCount; index++)
            {
                var upgrade = upgrades[index];
                var top = !upgrade.NextPrice.HasValue;
                var shortOfMoney = upgrade.NextPrice.HasValue && money < upgrade.NextPrice.Value;
                var button = (Button)rows[index][2][0];
                var on = !gone && !top && !shortOfMoney;
                if (button.enabledSelf != on) button.SetEnabled(on);
                tips[upgrade.Id] = shortOfMoney && !gone ? strings.Error("INSUFFICIENT_FUNDS") : null;
            }
        }

        void Buy(string upgradeId)
        {
            if (gone || shownStatus != SlotStatus.Live) return;
            services.Commands.Submit(new BuyUpgradeCommand { UnitId = LobbyId, UpgradeId = upgradeId });
        }

        bool SameShape(List<UpgradeRow> list)
        {
            if (rows.childCount != list.Count) return false;
            for (var index = 0; index < list.Count; index++)
            {
                if (!(rows[index].userData is string id) || id != list[index].Id) return false;
            }
            return true;
        }

        /// <summary>The base level of "l&lt;level&gt;x&lt;column&gt;", or null.</summary>
        internal static int? LevelOf(string lobbyId)
        {
            var x = lobbyId.IndexOf('x');
            if (lobbyId.Length < 2 || lobbyId[0] != 'l' || x < 2) return null;
            return int.TryParse(lobbyId.Substring(1, x - 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var level) ? level : (int?)null;
        }

        static void Show(VisualElement element, bool shown) => element.EnableInClassList(HiddenClass, !shown);

        static Label Text(string className)
        {
            var label = new Label { enableRichText = false };
            label.AddToClassList(className);
            return label;
        }

        static void SetText(VisualElement label, string text)
        {
            var shown = (Label)label;
            if (shown.text != text) shown.text = text;
        }

        T Find<T>(string name) where T : VisualElement =>
            Body.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
