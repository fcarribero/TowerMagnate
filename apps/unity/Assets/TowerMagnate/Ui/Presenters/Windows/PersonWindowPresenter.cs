using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>What the person window and Personas seguidas need from the UI around them.</summary>
    public sealed class PersonServices
    {
        public PersonServices(StringTable strings, UiCommands commands, TooltipPresenter tooltip, Func<RenderFrame?> frame,
            Action<InspectTarget, string, string?> rename, PortraitServices portraits, WindowHost windows, Action<float, float> center)
        {
            Strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Tooltip = tooltip ?? throw new ArgumentNullException(nameof(tooltip));
            Frame = frame ?? throw new ArgumentNullException(nameof(frame));
            Rename = rename ?? throw new ArgumentNullException(nameof(rename));
            Portraits = portraits ?? throw new ArgumentNullException(nameof(portraits));
            Windows = windows ?? throw new ArgumentNullException(nameof(windows));
            Center = center ?? throw new ArgumentNullException(nameof(center));
        }

        public StringTable Strings { get; }

        /// <summary>Every command goes through here (UiRoot.Commands).</summary>
        public UiCommands Commands { get; }

        public TooltipPresenter Tooltip { get; }

        /// <summary>The newest frame, for the layout's units and the people's positions.</summary>
        public Func<RenderFrame?> Frame { get; }

        /// <summary>Opens the rename window for a target with a placeholder and the current name.</summary>
        public Action<InspectTarget, string, string?> Rename { get; }

        public PortraitServices Portraits { get; }

        /// <summary>The window host, for the unit window of the home row and the person windows of Personas seguidas.</summary>
        public WindowHost Windows { get; }

        /// <summary>Centers the tower camera on a world point.</summary>
        public Action<float, float> Center { get; }

        /// <summary>
        /// Centers the camera on a person drawn in the newest frame, at the middle of their floor.
        /// False when the frame does not draw them. Allocates nothing.
        /// </summary>
        public bool CenterOnPerson(string personId)
        {
            var frame = Frame();
            if (frame == null || !TryNumber(personId, out var number)) return false;
            for (var index = 0; index < frame.PeopleCount; index++)
            {
                ref readonly var person = ref frame.People[index];
                if (person.id != number) continue;
                Center(person.toX, person.toY + WorldMap.FloorHeight / 2f);
                return true;
            }
            return false;
        }

        /// <summary>"p12" as 12.</summary>
        static bool TryNumber(string personId, out uint number)
        {
            number = 0;
            if (personId.Length < 2 || personId[0] != 'p') return false;
            for (var index = 1; index < personId.Length; index++)
            {
                var digit = personId[index] - '0';
                if (digit < 0 || digit > 9) return false;
                number = number * 10 + (uint)digit;
            }
            return true;
        }
    }

    /// <summary>
    /// The person window (ui.md 6.3, the web's PersonWindow.tsx): 200 wide, the person's name or
    /// their kind as the title with the pencil that opens the rename window, then the portrait and
    /// the parked vehicle, the stress bar with "4,2 / 10", "Disconforme por" and "Contento con" with
    /// up to three lines each, the home unit row (a click opens that unit's window), the
    /// biography, and the Seguir or Dejar de seguir and Centrar buttons. It reads the person's slot
    /// and builds again only when the slot's Version moved, and the follow button again only when
    /// the followed list's Version moved, so a steady frame writes nothing. A Gone slot keeps the
    /// last rows under "Ya no está en la torre." with the buttons off.
    /// </summary>
    public sealed class PersonWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 200f;
        public const string PencilName = "tm-person-rename";
        const string HiddenClass = "tm-person--hidden";
        /// <summary>The longest biography: origin, likes, job, stay and trips.</summary>
        const int BioLines = 5;

        static readonly StyleColor Transparent = new StyleColor(Color.clear);

        readonly PersonServices services;
        readonly InspectTarget target;
        readonly Label[] unhappyLines = new Label[PersonWindowModel.MostReasons];
        readonly Label[] happyLines = new Label[PersonWindowModel.MostReasons];
        readonly Label[] bioLines = new Label[BioLines];

        VisualElement content = null!;
        Label gone = null!;
        PortraitImage portrait = null!;
        PortraitImage vehicle = null!;
        Label stressLabel = null!;
        Label stressValue = null!;
        VisualElement stressFill = null!;
        VisualElement unhappy = null!;
        VisualElement happy = null!;
        VisualElement home = null!;
        Label homeLabel = null!;
        Label homeValue = null!;
        Label bioTitle = null!;
        VisualElement followHolder = null!;
        Button follow = null!;
        Button center = null!;
        Button pencil = null!;

        int shownVersion = -1;
        SlotStatus shownStatus = SlotStatus.Empty;
        int shownFollowedVersion = -1;
        bool named;
        bool isGone;
        bool followActive;
        string? followReason;
        string? homeUnitId;
        string? parkedIn;
        string kind = "";
        string? customName;

        public PersonWindowPresenter(WindowEntry entry, PersonServices services) : base(entry)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            if (entry.Target == null) throw new ArgumentException("A person window needs the person's id", nameof(entry));
            PersonId = entry.Target;
            target = InspectTarget.Person(PersonId);
        }

        public override float Width => WindowWidth;

        /// <summary>"p12".</summary>
        public string PersonId { get; }

        /// <summary>The status of the slot last shown: Empty until the first build.</summary>
        public SlotStatus Status => shownStatus;

        public PortraitImage Portrait => portrait;

        public PortraitImage Vehicle => vehicle;

        public Button FollowButton => follow;

        public Button CenterButton => center;

        public Button Pencil => pencil;

        /// <summary>Why Seguir is off ("Poné un nombre..."), or null.</summary>
        public string? FollowReason => followReason;

        protected override void Build(VisualElement root)
        {
            var tree = Resources.Load<VisualTreeAsset>("Uxml/PersonWindow");
            if (tree == null) throw new InvalidOperationException("Resources/Uxml/PersonWindow.uxml is missing");
            tree.CloneTree(root);
            var strings = services.Strings;
            content = Find<VisualElement>("tm-person");
            gone = Find<Label>("tm-person-gone");
            gone.text = strings.Get(StringKeys.GoneFromTower);
            gone.style.display = DisplayStyle.None;

            var header = Find<VisualElement>("tm-person-header");
            portrait = new PortraitImage { name = "tm-person-portrait" };
            header.Add(portrait);
            // PersonPortrait.tsx names the vehicle for screen readers only, with no hover text.
            vehicle = new PortraitImage { name = "tm-person-vehicle" };
            vehicle.AddToClassList("tm-person__vehicle");
            vehicle.style.display = DisplayStyle.None;
            header.Add(vehicle);

            stressLabel = Find<Label>("tm-person-stress-label");
            stressLabel.text = strings.Get(StringKeys.PersonStress);
            stressValue = Find<Label>("tm-person-stress-value");
            stressFill = Find<VisualElement>("tm-person-stress-fill");

            unhappy = Find<VisualElement>("tm-person-unhappy");
            Find<Label>("tm-person-unhappy-title").text = strings.Get(StringKeys.PersonUnhappyTitle);
            happy = Find<VisualElement>("tm-person-happy");
            Find<Label>("tm-person-happy-title").text = strings.Get(StringKeys.PersonHappyTitle);
            for (var index = 0; index < PersonWindowModel.MostReasons; index++)
            {
                unhappyLines[index] = Line(unhappy, "tm-person__reason");
                happyLines[index] = Line(happy, "tm-person__reason");
            }

            home = Find<VisualElement>("tm-person-home");
            homeLabel = Find<Label>("tm-person-home-label");
            homeValue = Find<Label>("tm-person-home-value");
            home.AddManipulator(new Clickable(OpenHome));

            var bio = Find<VisualElement>("tm-person-bio");
            bioTitle = Find<Label>("tm-person-bio-title");
            bioTitle.text = strings.Get(StringKeys.PersonBio);
            for (var index = 0; index < BioLines; index++) bioLines[index] = Line(bio, "tm-person__bio-line");

            followHolder = Find<VisualElement>("tm-person-follow-holder");
            follow = Find<Button>("tm-person-follow");
            follow.text = strings.Get(StringKeys.PersonFollow);
            follow.clicked += ToggleFollow;
            // A disabled button gets no pointer events: the holder shows why it is off.
            followHolder.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (followReason != null) services.Tooltip.ShowAfterDelay(followHolder, followReason, true);
            });
            followHolder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(followHolder));
            center = Find<Button>("tm-person-center");
            center.text = strings.Get(StringKeys.Center);
            center.clicked += () => services.CenterOnPerson(PersonId);

            // PersonWindow.tsx titles the pencil "Cambiar nombre".
            pencil = new Button { name = PencilName, tooltip = strings.Get(StringKeys.UnitRename) };
            pencil.AddToClassList("tm-window__title-action");
            pencil.Add(new ObraIcon { Icon = "pencil" });
            pencil.clicked += OpenRename;
            pencil.style.display = DisplayStyle.None;
            TitleBar.Insert(TitleBar.IndexOf(CloseButton), pencil);

            // Nothing shows before the slot is built.
            content.AddToClassList(HiddenClass);
            follow.SetEnabled(false);
            center.SetEnabled(false);
            SetTitle("");
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var factor = UiScale.PortraitFactor(services.Portraits.Scale());
            portrait.Refresh(services.Portraits, factor);
            vehicle.Refresh(services.Portraits, factor);
            if (frame.Ui.Inspections.TryFind(target, out InspectionSlot<PersonInspection> slot)
                && (slot.Version != shownVersion || slot.Status != shownStatus))
            {
                shownVersion = slot.Version;
                if (slot.Status == SlotStatus.Live) ShowLive(slot.View, frame, factor);
                else if (slot.Status == SlotStatus.Gone) ShowGone();
                shownStatus = slot.Status;
                shownFollowedVersion = -1;
            }
            if (shownStatus == SlotStatus.Empty) return;
            var followed = frame.Ui.Followed;
            if (followed.Version == shownFollowedVersion) return;
            shownFollowedVersion = followed.Version;
            ShowFollow(followed);
        }

        public override void Closed()
        {
            services.Tooltip.HideFor(followHolder);
        }

        void ShowLive(PersonInspection view, RenderFrame frame, int factor)
        {
            var strings = services.Strings;
            isGone = false;
            gone.style.display = DisplayStyle.None;
            content.RemoveFromClassList(HiddenClass);
            kind = view.PersonKind;
            customName = view.Name;
            named = view.Name != null;
            SetTitle(PersonWindowModel.PersonTitle(strings, view.PersonKind, view.Name));
            pencil.style.display = DisplayStyle.Flex;
            center.SetEnabled(true);

            portrait.ShowPerson(services.Portraits, PersonId, view.PersonKind, factor);
            ShowVehicle(view.ParkedIn, frame, factor);

            var bar = PersonWindowModel.StressBar(strings, view.StressScore);
            SetText(stressValue, bar.Text);
            stressFill.style.width = Length.Percent((float)(bar.Fill * 100.0));
            stressFill.style.backgroundColor = bar.Fill > 0 ? new StyleColor(ColorOf(bar.Color)) : Transparent;

            var reasons = PersonWindowModel.StressReasons(strings, view.StressCauses, view.ParkedIn != null);
            FillLines(unhappy, unhappyLines, reasons.Unhappy);
            FillLines(happy, happyLines, reasons.Happy);

            var row = PersonWindowModel.HomeRow(strings, view.PersonKind, view.HomeUnitId, UnitOf);
            homeUnitId = row?.UnitId;
            home.style.display = row.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (row.HasValue)
            {
                SetText(homeLabel, row.Value.Label);
                SetText(homeValue, row.Value.Value);
            }

            var bio = PersonWindowModel.Bio(strings, new BioFacts
            {
                Id = PersonId,
                Kind = view.PersonKind,
                SinceStep = view.SinceStep,
                TripsToday = view.TripsToday,
                Step = frame.Step,
            });
            for (var index = 0; index < BioLines; index++)
            {
                var shown = index < bio.Count;
                bioLines[index].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (shown) SetText(bioLines[index], bio[index]);
            }
        }

        void ShowGone()
        {
            isGone = true;
            gone.style.display = DisplayStyle.Flex;
            pencil.style.display = DisplayStyle.None;
            center.SetEnabled(false);
            // Gone before the first build: the note alone.
            if (shownStatus == SlotStatus.Empty)
            {
                content.RemoveFromClassList(HiddenClass);
                foreach (var child in content.Children())
                {
                    if (child != gone) child.style.display = DisplayStyle.None;
                }
            }
        }

        void ShowFollow(FollowedBlock followed)
        {
            var isFollowed = false;
            var people = followed.People;
            for (var index = 0; index < people.Count; index++)
            {
                if (people[index].Id != PersonId) continue;
                isFollowed = true;
                break;
            }
            var view = PersonWindowModel.Follow(services.Strings, named, isFollowed, people.Count, isGone);
            followActive = view.Active;
            followReason = view.Reason;
            if (follow.text != view.Label) follow.text = view.Label;
            follow.SetEnabled(!view.Disabled);
        }

        /// <summary>The vehicle parked in the space: the parking space's occupied look for that unit's seed. Looked up when the space changes.</summary>
        void ShowVehicle(string? space, RenderFrame frame, int factor)
        {
            if (space == parkedIn && (space == null || vehicle.Texture != null)) return;
            parkedIn = space;
            var layout = frame.Layout;
            if (space != null && layout != null)
            {
                foreach (var unit in layout.Units)
                {
                    if (unit.Id != space) continue;
                    var spec = InteriorSpecs.ParkingSpace;
                    var placed = Interior.PlaceInState(spec, Interior.LayoutFor(spec, unit.InteriorSeed), "occupied", services.Portraits.Catalog);
                    if (placed.Count == 0) break;
                    vehicle.ShowSprite(services.Portraits, placed[0].Sprite, placed[0].FlipX, factor);
                    vehicle.style.display = DisplayStyle.Flex;
                    return;
                }
            }
            vehicle.Clear();
            vehicle.style.display = DisplayStyle.None;
        }

        NamedUnit? UnitOf(string unitId)
        {
            var layout = services.Frame()?.Layout;
            if (layout == null) return null;
            foreach (var unit in layout.Units)
            {
                if (unit.Id == unitId) return new NamedUnit(null, unit.Type, unit.Level);
            }
            return null;
        }

        void ToggleFollow()
        {
            if (isGone) return;
            if (followActive) services.Commands.Submit(new UnfollowPersonCommand { PersonId = PersonId });
            else if (named) services.Commands.Submit(new FollowPersonCommand { PersonId = PersonId });
        }

        void OpenHome()
        {
            if (homeUnitId == null) return;
            services.Windows.Open(WindowKind.Unit, homeUnitId, home.worldBound.center);
        }

        void OpenRename()
        {
            if (isGone || shownStatus != SlotStatus.Live) return;
            services.Rename(target, PersonWindowModel.KindName(services.Strings, kind), customName);
        }

        T Find<T>(string name) where T : VisualElement =>
            Body.Q<T>(name) ?? throw new InvalidOperationException("Uxml/PersonWindow has no " + name);

        static Label Line(VisualElement parent, string className)
        {
            var label = new Label { enableRichText = false };
            label.AddToClassList(className);
            label.style.display = DisplayStyle.None;
            parent.Add(label);
            return label;
        }

        static void FillLines(VisualElement group, Label[] lines, List<string> texts)
        {
            group.style.display = texts.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (var index = 0; index < lines.Length; index++)
            {
                var shown = index < texts.Count;
                lines[index].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (shown) SetText(lines[index], texts[index]);
            }
        }

        static Color ColorOf(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
