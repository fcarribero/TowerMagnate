using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Ui;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The UI gallery, the counterpart of the web's kit page: every control of controls.uss in
    /// each of its states, every icon at 14 and 24, a Shadowed block at each shadow size, both
    /// stripes, the three fonts, and a DigitText next to a plain label of the same amount. It
    /// covers the screen on the start layer. -tmUiGallery opens it, and so does the shot screen
    /// <c>gallery</c>.
    /// </summary>
    public static class UiGallery
    {
        public const string Screen = "gallery";
        public const string ElementName = "tm-gallery";

        const double SampleMoney = 1234567;

        /// <summary>Lets shots ask for the gallery screen.</summary>
        public static void Register(UiRoot root) => root.Driver.OnScreen(Screen, () => Open(root));

        /// <summary>Shows the gallery; a second call keeps the one already shown.</summary>
        public static VisualElement Open(UiRoot root)
        {
            var layer = root.Layer(UiLayer.Start);
            var existing = layer.Q(ElementName);
            if (existing != null) return existing;
            var gallery = Build(root.Strings);
            layer.Add(gallery);
            return gallery;
        }

        static VisualElement Build(StringTable strings)
        {
            var gallery = Box("tm-gallery");
            gallery.name = ElementName;
            gallery.pickingMode = PickingMode.Position;

            var controls = Box("tm-gallery__column");
            controls.Add(Row(
                Button(strings.Upper(StringKeys.Accept)),
                Button(strings.Upper(StringKeys.Apply), "tm-button--primary"),
                Button(strings.Upper(StringKeys.ShaftDemolish), "tm-button--danger"),
                Disabled(Button(strings.Upper(StringKeys.Cancel)))));
            var lifted = new Shadowed();
            lifted.AddToClassList(Shadowed.LiftClassName);
            lifted.AddToClassList(Shadowed.LiftedClassName);
            lifted.Add(Button(strings.Upper(StringKeys.See)));
            controls.Add(Row(
                Button(strings.Upper(StringKeys.Discard), "tm-focus"),
                lifted,
                Disabled(Button(strings.Upper(StringKeys.Apply), "tm-button--primary")),
                Disabled(Button(strings.Upper(StringKeys.ShaftRemoveCar), "tm-button--danger"))));

            controls.Add(Row(
                Field(new TextField { value = strings.Get(StringKeys.MainLobby) }, "tm-text-field"),
                Field(new TextField { value = strings.Get(StringKeys.SkyLobby) }, "tm-text-field", "tm-focus"),
                Disabled(Field(new TextField { value = strings.Get(StringKeys.SkyLobby) }, "tm-text-field"))));
            controls.Add(Row(
                Field(new IntegerField { value = 12 }, "tm-number-field"),
                Field(new IntegerField { value = 30 }, "tm-number-field", "tm-focus"),
                Disabled(Field(new IntegerField { value = 3 }, "tm-number-field"))));

            var prices = new List<string>
            {
                strings.Get(StringKeys.PriceHigh),
                strings.Get(StringKeys.PriceNormal),
                strings.Get(StringKeys.PriceLow),
                strings.Get(StringKeys.PriceMinimum),
            };
            controls.Add(Row(
                Field(new DropdownField(prices, 1), "tm-dropdown"),
                Field(new DropdownField(prices, 0), "tm-dropdown", "tm-focus"),
                Disabled(Field(new DropdownField(prices, 2), "tm-dropdown"))));

            controls.Add(Row(
                Checkbox(strings.Get(StringKeys.ListedRent), false),
                Checkbox(strings.Get(StringKeys.ListedSale), true),
                Checkbox(strings.Get(StringKeys.ShaftAllStops), false, "tm-focus"),
                Disabled(Checkbox(strings.Get(StringKeys.ShaftAllStops), true))));

            var tabs = Box("tm-tabs");
            tabs.Add(Tab(strings.Upper(StringKeys.ShaftTabRoute), true));
            tabs.Add(Tab(strings.Upper(StringKeys.ShaftTabCars), false));
            tabs.Add(Tab(strings.Upper(StringKeys.ShaftTabSchedule), false));
            var panel = Box("tm-tab-panel");
            panel.Add(Row(
                Switch(strings.Upper(StringKeys.ElevatorWeekdays), strings.Upper(StringKeys.ElevatorWeekend), 0),
                Switch(strings.Upper(StringKeys.ElevatorWeekdays), strings.Upper(StringKeys.ElevatorWeekend), 1)));
            var tiles = Box("tm-price-tiles");
            tiles.Add(PriceTile(strings.Upper(StringKeys.PriceHigh), UiFormat.Money(1500), false, false));
            tiles.Add(PriceTile(strings.Upper(StringKeys.PriceNormal), UiFormat.Money(1000), true, false));
            tiles.Add(PriceTile(strings.Upper(StringKeys.PriceLow), UiFormat.Money(700), false, false));
            tiles.Add(PriceTile(strings.Upper(StringKeys.PriceMinimum), UiFormat.Money(400), false, true));
            panel.Add(tiles);
            var tabbed = Box("tm-gallery__item");
            tabbed.Add(tabs);
            tabbed.Add(panel);
            controls.Add(tabbed);

            var slider = new Slider(0, 100) { value = 40 };
            slider.AddToClassList("tm-slider");
            var stopped = new Slider(0, 100) { value = 70 };
            stopped.AddToClassList("tm-slider");
            var progress = new ProgressBar { value = 62 };
            progress.AddToClassList("tm-progress");
            progress.AddToClassList("tm-gallery__progress");
            controls.Add(Row(slider, Disabled(stopped), progress));

            var scroll = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible };
            scroll.AddToClassList("tm-scroll");
            scroll.AddToClassList("tm-gallery__scroll");
            foreach (var key in new[]
                     {
                         StringKeys.CategoryStructure, StringKeys.CategoryTransport, StringKeys.CategoryOfficesAndHousing,
                         StringKeys.CategoryHotel, StringKeys.CategoryCommerce, StringKeys.CategoryServices,
                     })
            {
                scroll.Add(Text(strings.Get(key), "tm-scroll__row"));
            }
            controls.Add(scroll);
            gallery.Add(controls);

            var drawn = Box("tm-gallery__column");
            drawn.AddToClassList("tm-gallery__column--drawn");
            drawn.Add(Row(
                Block("--shadow-control", "tm-gallery__block--control", strings.Get(StringKeys.WindowMap)),
                Block("--shadow-window", "tm-gallery__block--window", strings.Get(StringKeys.WindowFinance)),
                Block("--shadow-dialog", "tm-gallery__block--dialog", strings.Get(StringKeys.WindowGoals))));

            var hazard = new StripeFill { StripeWidth = StripeFill.HazardWidth };
            hazard.AddToClassList("tm-stripe--hazard");
            hazard.AddToClassList("tm-gallery__hazard");
            var hazardLarge = new StripeFill { StripeWidth = StripeFill.HazardWidth };
            hazardLarge.AddToClassList("tm-stripe--hazard");
            hazardLarge.AddToClassList("tm-gallery__stripe-box");
            var locked = new StripeFill { StripeWidth = StripeFill.LockWidth };
            locked.AddToClassList("tm-stripe--lock");
            locked.AddToClassList("tm-gallery__stripe-box");
            var lockIcon = new ObraIcon { Icon = "lock" };
            lockIcon.AddToClassList("tm-gallery__lock-icon");
            locked.Add(lockIcon);
            var stripes = Box("tm-gallery__item");
            stripes.Add(hazard);
            stripes.Add(Row(hazardLarge, locked));
            drawn.Add(stripes);

            drawn.Add(Row(Text(strings.Get(StringKeys.GameNameTop), "tm-gallery__display"), Text(strings.Get(StringKeys.GameNameBottom), "tm-gallery__display")));
            drawn.Add(Text(strings.Upper(StringKeys.NewsTag), "tm-gallery__body-strong"));
            drawn.Add(Text(strings.Get(StringKeys.WindowTooSmall), "tm-gallery__body"));
            drawn.Add(Text(strings.Get(StringKeys.GoneFromTower), "tm-gallery__mono"));

            var digits = new DigitText();
            digits.AddToClassList("tm-gallery__display");
            digits.SetMoney(SampleMoney, false);
            var money = Box("tm-gallery__item");
            money.Add(digits);
            money.Add(Text(UiFormat.Money(SampleMoney), "tm-gallery__display", "tm-gallery__plain-number"));
            drawn.Add(money);
            drawn.Add(OpenDropdown(prices));
            gallery.Add(drawn);

            var icons = Box("tm-gallery__column");
            icons.AddToClassList("tm-gallery__column--icons");
            var large = Box("tm-gallery__icons");
            var small = Box("tm-gallery__icons");
            foreach (var name in IconPaths.Names)
            {
                var big = new ObraIcon { Icon = name };
                big.AddToClassList("tm-gallery__icon-24");
                large.Add(big);
                var little = new ObraIcon { Icon = name };
                little.AddToClassList("tm-gallery__icon-14");
                small.Add(little);
            }
            var selected = new ObraIcon { Icon = "lupa" };
            selected.AddToClassList("tm-gallery__icon-24");
            selected.AddToClassList("tm-gallery__icon--selected");
            var selectedBox = Box("tm-gallery__icon-tile");
            selectedBox.Add(selected);
            icons.Add(large);
            icons.Add(small);
            icons.Add(Row(selectedBox));
            gallery.Add(icons);
            return gallery;
        }

        /// <summary>
        /// A dropdown with its list open below it, as Unity's DropdownField opens it, and the third
        /// row highlighted as the pointer would leave it, so a shot shows the list's look. The list
        /// closes itself when the panel resizes or loses focus, so each panel update opens it again
        /// while it is closed and the gallery is shown.
        /// </summary>
        static VisualElement OpenDropdown(List<string> choices)
        {
            var field = Field(new DropdownField(choices, 1), "tm-dropdown", "tm-gallery__open-dropdown");
            field.schedule.Execute(() =>
            {
                if (field.panel == null || field.worldBound.width <= 0f) return;
                var root = field.panel.visualTree;
                var open = root.Q(className: "unity-base-dropdown");
                if (open != null)
                {
                    // A list opened before the layout settled sits away from the field: open it again.
                    var list = open.Q(className: "unity-base-dropdown__container-outer");
                    if (list == null || (System.Math.Abs(list.worldBound.x - field.worldBound.x) <= 1f && System.Math.Abs(list.worldBound.width - field.worldBound.width) <= 1f)) return;
                    open.RemoveFromHierarchy();
                }
                var menu = new GenericDropdownMenu();
                for (var index = 0; index < choices.Count; index++) menu.AddItem(choices[index], index == field.index, () => { });
                menu.DropDown(field.worldBound, field, DropdownMenuSizeMode.Fixed);
                var items = root.Query(className: "unity-base-dropdown__item").ToList();
                if (items.Count > 2) items[2].AddToClassList(ControlsUss.DropdownActiveItem);
            }).Every(0);
            return field;
        }

        static VisualElement Box(string className)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(className);
            return box;
        }

        static VisualElement Row(params VisualElement[] children)
        {
            var row = Box("tm-gallery__row");
            foreach (var child in children) row.Add(child);
            return row;
        }

        static Label Text(string text, params string[] classNames)
        {
            var label = new Label(text);
            foreach (var className in classNames) label.AddToClassList(className);
            return label;
        }

        static Button Button(string text, params string[] classNames)
        {
            var button = new Button { text = text };
            button.AddToClassList("tm-button");
            foreach (var className in classNames) button.AddToClassList(className);
            return button;
        }

        static T Field<T>(T field, params string[] classNames) where T : VisualElement
        {
            foreach (var className in classNames) field.AddToClassList(className);
            return field;
        }

        static T Disabled<T>(T element) where T : VisualElement
        {
            element.SetEnabled(false);
            return element;
        }

        static Toggle Checkbox(string text, bool value, params string[] classNames)
        {
            var toggle = new Toggle { text = text, value = value };
            toggle.AddToClassList("tm-checkbox");
            foreach (var className in classNames) toggle.AddToClassList(className);
            return toggle;
        }

        static Button Tab(string text, bool selected)
        {
            var tab = new Button { text = text };
            tab.AddToClassList("tm-tab");
            if (selected) tab.AddToClassList("tm-tab--selected");
            return tab;
        }

        static VisualElement Switch(string first, string second, int chosen)
        {
            var frame = Box("tm-switch");
            var a = Text(first, "tm-switch__option");
            var b = Text(second, "tm-switch__option");
            (chosen == 0 ? a : b).AddToClassList("tm-switch__option--selected");
            frame.Add(a);
            frame.Add(b);
            return frame;
        }

        static VisualElement PriceTile(string name, string amount, bool selected, bool disabled)
        {
            var tile = Box("tm-price-tile");
            if (selected) tile.AddToClassList("tm-price-tile--selected");
            if (disabled) tile.AddToClassList("tm-price-tile--disabled");
            // The bar comes first so the text draws over it, as over the web's inset shadow.
            tile.Add(Box("tm-price-tile__mark"));
            tile.Add(Text(name, "tm-price-tile__name"));
            tile.Add(Text(amount, "tm-price-tile__amount"));
            return tile;
        }

        static Shadowed Block(string token, string className, string title)
        {
            var block = new Shadowed { ShadowToken = token };
            block.AddToClassList("tm-gallery__shadowed");
            block.Face.AddToClassList("tm-gallery__block");
            block.Face.AddToClassList(className);
            block.Add(Text(title, "tm-gallery__block-title"));
            return block;
        }
    }
}
