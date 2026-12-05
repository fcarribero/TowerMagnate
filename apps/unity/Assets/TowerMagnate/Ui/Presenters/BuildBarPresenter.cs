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
    /// The build bar (the web's Toolbar.tsx), from Uxml/BuildBar in the bottom chrome's slot: the
    /// Lupa, the Topadora and the Manito in an ink block; six category tabs over the yellow tool
    /// row, which scrolls sideways with the wheel; the detail box with the current or hovered tool
    /// (and the lobby height choice); the zoom buttons; and the lobby note above the bar. Every
    /// tile and tab is made once. A tool the tower's stars have not unlocked is hidden, and so is a
    /// tab with no unlocked tool. Each frame writes only what changed, so a steady frame
    /// allocates nothing.
    /// </summary>
    public sealed class BuildBarPresenter
    {
        public const string UssClassName = "tm-buildbar";
        public const string DisabledUssClassName = "tm-buildbar--disabled";
        public const string TabUssClassName = "tm-buildbar__tab";
        public const string TabOpenUssClassName = "tm-buildbar__tab--open";
        public const string TileUssClassName = "tm-buildbar__tile";
        public const string TileCurrentUssClassName = "tm-buildbar__tile--current";
        public const string FixedToolUssClassName = "tm-buildbar__fixed-tool";
        public const string FixedToolCurrentUssClassName = "tm-buildbar__fixed-tool--current";
        public const string GroupClosedUssClassName = "tm-buildbar__group--closed";
        public const string LobbyHeightUssClassName = "tm-buildbar__lobby-height";
        public const string LobbyHeightChosenUssClassName = "tm-buildbar__lobby-height--chosen";
        public const string LobbyLockedUssClassName = "tm-buildbar__lobby--locked";
        public const string NoteHiddenUssClassName = "tm-buildbar__note--hidden";

        const string UxmlPath = "Uxml/BuildBar";
        const string BlockShadowToken = "--shadow-control";
        const string BlockUssClassName = "tm-buildbar__block";
        const string ItemUssClassName = "tm-buildbar__item";
        const string FirstItemUssClassName = "tm-buildbar__item--first";

        /// <summary>The note above the bar: none, the lobby height fixed by the main lobby, or the main lobby warning.</summary>
        enum Note
        {
            None,
            Locked,
            Warning,
        }

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly Func<RenderFrame?> frame;
        readonly Func<int?> pointerLevel;
        readonly Action<int>? zoom;
        readonly TooltipPresenter? tooltip;

        readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>(StringComparer.Ordinal);
        readonly Dictionary<string, VisualElement> fixedButtons = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        readonly List<Label> tabs = new List<Label>();
        readonly bool[] tabVisible = new bool[ToolbarModel.Categories.Count];
        readonly List<VisualElement> groups = new List<VisualElement>();
        readonly List<VisualElement> zoomButtons = new List<VisualElement>();
        readonly string[] fullTabLabels;
        readonly string[] shortTabLabels;

        readonly Label detailName;
        readonly VisualElement sizeRow;
        readonly VisualElement priceRow;
        readonly Label sizeValue;
        readonly Label priceValue;
        readonly VisualElement lobbyRow;
        readonly Label[] lobbyButtons;
        readonly Label note;

        string currentTool = ToolIds.Inspect;
        string? hoveredTool;
        string? shownDetail;
        int openCategory = -1;
        int stars = 1;
        int chosenLobbyHeight = ToolbarModel.DefaultLobbyHeight;
        int shownLobbyHeight = -1;
        bool? shownLobbyLocked;
        bool? lobbyShown;
        int mainLobbyHeight;
        Note noteState = Note.None;
        bool enabled = true;
        bool? shortTabs;

        /// <param name="slot">The bottom chrome's build bar slot.</param>
        /// <param name="strings">The string table.</param>
        /// <param name="frame">The newest frame, or null; its status block gives the stars and the main lobby.</param>
        /// <param name="pointerLevel">The level under the pointer in the tower view, or null.</param>
        /// <param name="zoom">Steps the camera's zoom (+1 in, -1 out) around the view's center.</param>
        /// <param name="tooltip">The tooltip of the tiles, or null for none.</param>
        public BuildBarPresenter(VisualElement slot, StringTable strings, Func<RenderFrame?> frame, Func<int?> pointerLevel, Action<int>? zoom, TooltipPresenter? tooltip)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.pointerLevel = pointerLevel ?? throw new ArgumentNullException(nameof(pointerLevel));
            this.zoom = zoom;
            this.tooltip = tooltip;

            var holder = new VisualElement();
            Template().CloneTree(holder);
            Root = Find<VisualElement>(holder, "tm-buildbar");
            slot.Add(Root);

            var fixedFace = Find<VisualElement>(Root, "tm-buildbar-fixed");
            FixedTools = Wrap(fixedFace, BlockShadowToken);
            FixedTools.AddToClassList(BlockUssClassName);
            FixedTools.AddToClassList(ItemUssClassName);
            FixedTools.AddToClassList(FirstItemUssClassName);
            BuildFixedTools(fixedFace);

            var catbox = Find<VisualElement>(Root, "tm-buildbar-catbox");
            catbox.AddToClassList(ItemUssClassName);
            ToolRow = Find<ScrollView>(Root, "tm-buildbar-row");
            ToolRow.mode = ScrollViewMode.Horizontal;
            ToolRow.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ToolRow.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            var rowBlock = Wrap(ToolRow, BlockShadowToken);
            rowBlock.AddToClassList(BlockUssClassName);
            rowBlock.AddToClassList("tm-buildbar__row-block");
            Tabs = Find<VisualElement>(Root, "tm-buildbar-tabs");
            for (var visible = 0; visible < tabVisible.Length; visible++) tabVisible[visible] = true;
            var categories = ToolbarModel.Categories;
            fullTabLabels = new string[categories.Count];
            shortTabLabels = new string[categories.Count];
            for (var index = 0; index < categories.Count; index++)
            {
                var category = categories[index];
                fullTabLabels[index] = strings.Upper(category.NameKey);
                shortTabLabels[index] = strings.UpperOf(ToolbarModel.CategoryShortName(strings, category.Id));
                var tab = new Label(fullTabLabels[index]) { name = "tm-buildbar-tab-" + category.Id, enableRichText = false };
                tab.AddToClassList(TabUssClassName);
                var open = index;
                tab.AddManipulator(new Clickable(() => OpenCategory(categories[open].Id)));
                Tabs.Add(tab);
                tabs.Add(tab);
                BuildGroup(category);
            }
            // The full labels or the short ones, whichever fits the row.
            catbox.RegisterCallback<GeometryChangedEvent>(_ => UpdateTabLabels());

            var detailFace = Find<VisualElement>(Root, "tm-buildbar-detail");
            DetailBox = Wrap(detailFace, BlockShadowToken);
            DetailBox.AddToClassList(BlockUssClassName);
            DetailBox.AddToClassList(ItemUssClassName);
            detailName = Find<Label>(detailFace, "tm-buildbar-detail-name");
            detailName.enableRichText = false;
            sizeRow = Find<VisualElement>(detailFace, "tm-buildbar-size-row");
            priceRow = Find<VisualElement>(detailFace, "tm-buildbar-price-row");
            Find<Label>(sizeRow, "tm-buildbar-size-key").text = strings.Get(StringKeys.DetailSize);
            Find<Label>(priceRow, "tm-buildbar-price-key").text = strings.Get(StringKeys.DetailPrice);
            sizeValue = Find<Label>(sizeRow, "tm-buildbar-size");
            sizeValue.enableRichText = false;
            priceValue = Find<Label>(priceRow, "tm-buildbar-price");
            priceValue.enableRichText = false;
            lobbyRow = Find<VisualElement>(detailFace, "tm-buildbar-lobby");
            Find<Label>(lobbyRow, "tm-buildbar-lobby-label").text = strings.Get(StringKeys.LobbyHeight);
            var heights = ToolbarModel.LobbyHeights;
            lobbyButtons = new Label[heights.Count];
            for (var index = 0; index < heights.Count; index++)
            {
                var height = heights[index];
                var button = new Label(height.ToString(CultureInfo.InvariantCulture)) { name = "tm-buildbar-lobby-" + height.ToString(CultureInfo.InvariantCulture), enableRichText = false };
                button.AddToClassList(LobbyHeightUssClassName);
                button.AddManipulator(new Clickable(() => ChooseLobbyHeight(height)));
                lobbyRow.Add(button);
                lobbyButtons[index] = button;
            }

            Zoom = Find<VisualElement>(Root, "tm-buildbar-zoom");
            Zoom.AddToClassList(ItemUssClassName);
            AddZoomButton(1, StringKeys.ZoomIn, true);
            AddZoomButton(-1, StringKeys.ZoomOut, false);

            note = Find<Label>(Root, "tm-buildbar-note");
            note.enableRichText = false;
            note.AddToClassList(NoteHiddenUssClassName);

            // Tiles and tabs are made shown; hide what the starting rating (1 star, a new game) has not unlocked.
            ShowUnlocked();
            ShowCurrent();
            OpenCategoryAt(FirstVisibleCategory());
            ShowDetail();
            ShowLobby();
        }

        /// <summary>The bar in the slot: x 8, (W - 16) x 100.</summary>
        public VisualElement Root { get; }

        /// <summary>The block of the fixed tools.</summary>
        public VisualElement FixedTools { get; }

        /// <summary>The row of category tabs.</summary>
        public VisualElement Tabs { get; }

        /// <summary>The tool row of the open category.</summary>
        public ScrollView ToolRow { get; }

        /// <summary>The detail box's block.</summary>
        public VisualElement DetailBox { get; }

        /// <summary>The column of the two zoom buttons.</summary>
        public VisualElement Zoom { get; }

        public IReadOnlyList<VisualElement> TabElements => tabs;

        /// <summary>The faces of "+" and "-".</summary>
        public IReadOnlyList<VisualElement> ZoomButtons => zoomButtons;

        /// <summary>The note above the bar.</summary>
        public Label LobbyNote => note;

        /// <summary>The tool in use: a fixed tool or a unit type. The Lupa at start.</summary>
        public string CurrentTool => currentTool;

        /// <summary>The open category's id.</summary>
        public string OpenCategoryId => ToolbarModel.Categories[openCategory].Id;

        /// <summary>Raised with the new tool each time the tool changes.</summary>
        public event Action<string>? ToolChanged;

        /// <summary>
        /// The lobby height a lobby build uses, 1 to 3: the existing main lobby's height while the
        /// pointer is on its level, else the one picked in the detail box.
        /// </summary>
        public int LobbyHeight => noteState == Note.Locked ? mainLobbyHeight : chosenLobbyHeight;

        /// <summary>False while no tool can be picked (no tower runs); the tiles fade.</summary>
        public bool Enabled
        {
            get => enabled;
            set
            {
                if (value == enabled) return;
                enabled = value;
                Root.EnableInClassList(DisabledUssClassName, !value);
            }
        }

        /// <summary>Picks a tool. Ignored while disabled, for an unknown tool, and for one locked by stars.</summary>
        public void Select(string toolId)
        {
            if (!enabled || toolId == null || !ToolbarModel.TryTool(toolId, out var tool)) return;
            if (ToolbarModel.Locked(tool, stars)) return;
            Use(toolId);
        }

        /// <summary>
        /// Goes back to the Lupa even while the bar is off: a new tower, or a tool its stars no
        /// longer allow. Nothing happens when the Lupa is already in use.
        /// </summary>
        public void ResetToInspect() => Use(ToolIds.Inspect);

        void Use(string toolId)
        {
            if (toolId == currentTool) return;
            currentTool = toolId;
            ShowCurrent();
            ShowDetail();
            ShowLobby();
            ToolChanged?.Invoke(toolId);
        }

        /// <summary>Opens a category's tab; unknown ids and tabs with nothing unlocked are ignored.</summary>
        public void OpenCategory(string id)
        {
            var categories = ToolbarModel.Categories;
            for (var index = 0; index < categories.Count; index++)
            {
                if (categories[index].Id == id)
                {
                    if (tabVisible[index]) OpenCategoryAt(index);
                    return;
                }
            }
        }

        /// <summary>
        /// The shot's tool and tab: picks the tool (a locked one stays unpicked) and opens the given
        /// category, else the tool's own, else Estructura. Unknown ids throw, so a shot never shows
        /// less than it asks for.
        /// </summary>
        public void ApplyShot(string toolId, string? categoryId)
        {
            if (!ToolbarModel.TryTool(toolId, out var tool)) throw new ArgumentException("ui.tool '" + toolId + "': no such tool");
            if (categoryId != null && ToolbarModel.Category(categoryId) == null) throw new ArgumentException("ui.category '" + categoryId + "': no such category");
            var latest = frame();
            if (latest != null) Refresh(latest);
            var wasEnabled = enabled;
            enabled = true;
            Select(ToolIds.Inspect);
            Select(toolId);
            enabled = wasEnabled;
            OpenCategory(categoryId ?? tool.Category ?? ToolbarModel.Categories[0].Id);
            chosenLobbyHeight = ToolbarModel.DefaultLobbyHeight;
            ShowLobby();
        }

        /// <summary>The tiles of the open category, in order (tests).</summary>
        public List<VisualElement> ShownTiles()
        {
            var shown = new List<VisualElement>();
            foreach (var tool in ToolbarModel.Categories[openCategory].Tools) shown.Add(tiles[tool.Id].Face);
            return shown;
        }

        /// <summary>True when the tile of this tool is drawn at all (tests).</summary>
        internal bool TileShown(string toolId) => tiles[toolId].Block.style.display != DisplayStyle.None;

        /// <summary>True when the tab of this category is drawn at all (tests).</summary>
        internal bool TabShown(string categoryId)
        {
            var categories = ToolbarModel.Categories;
            for (var index = 0; index < categories.Count; index++)
            {
                if (categories[index].Id == categoryId) return tabVisible[index];
            }
            throw new ArgumentException("No category " + categoryId);
        }

        /// <summary>Sets the rating the bar shows tools for, as a frame's status does (tests).</summary>
        internal void SetStars(int rating) => ApplyStars(Math.Max(1, rating));

        /// <summary>The Esc step: back to the Lupa; false when it is already in use.</summary>
        public bool BackToInspect()
        {
            if (currentTool == ToolIds.Inspect) return false;
            Select(ToolIds.Inspect);
            return currentTool == ToolIds.Inspect;
        }

        /// <summary>Reads the stars and the main lobby from a running frame, and the note from the pointer. UiRoot calls it once a frame.</summary>
        public void Refresh(RenderFrame latest)
        {
            if (latest.Phase == HostPhase.Running)
            {
                var status = latest.Ui.Status;
                var rating = Math.Max(1, status.Stars);
                ApplyStars(rating);
                mainLobbyHeight = status.MainLobbyHeight;
            }
            UpdateNote();
        }

        void ApplyStars(int rating)
        {
            if (rating == stars) return;
            stars = rating;
            ShowUnlocked();
            shownDetail = null;
            ShowDetail();
            // A tower with fewer stars locks the tool in hand: it drops to the Lupa.
            if (ToolbarModel.Locked(ToolbarModel.Tool(currentTool), stars)) ResetToInspect();
        }

        void BuildFixedTools(VisualElement face)
        {
            var index = 0;
            foreach (var tool in ToolbarModel.FixedTools)
            {
                var button = new VisualElement { name = "tm-buildbar-tool-" + tool.Id };
                button.AddToClassList(FixedToolUssClassName);
                if (index == 0) button.AddToClassList("tm-buildbar__fixed-tool--first");
                button.Add(new ObraIcon { Icon = tool.Icon });
                var key = new Label(ShortcutMap.KeyLabel(tool.Id)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                key.AddToClassList("tm-buildbar__key");
                button.Add(key);
                var id = tool.Id;
                button.AddManipulator(new Clickable(() => Select(id)));
                Hover(button, id);
                face.Add(button);
                fixedButtons[id] = button;
                index++;
            }
        }

        void BuildGroup(ToolCategory category)
        {
            var group = new VisualElement { name = "tm-buildbar-group-" + category.Id, pickingMode = PickingMode.Ignore };
            group.AddToClassList("tm-buildbar__group");
            group.AddToClassList(GroupClosedUssClassName);
            for (var index = 0; index < category.Tools.Count; index++)
            {
                var tool = category.Tools[index];
                var tile = new Tile(tool, strings);
                if (index == 0) tile.Block.AddToClassList("tm-buildbar__tile-block--first");
                var id = tool.Id;
                tile.Face.AddManipulator(new Clickable(() => Select(id)));
                Hover(tile.Face, id);
                group.Add(tile.Block);
                tiles[id] = tile;
            }
            ToolRow.Add(group);
            groups.Add(group);
        }

        void AddZoomButton(int direction, string labelKey, bool first)
        {
            var face = new VisualElement { name = direction > 0 ? "tm-buildbar-zoom-in" : "tm-buildbar-zoom-out" };
            face.AddToClassList("tm-buildbar__zoom-button");
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("tm-buildbar__zoom-bar");
            face.Add(bar);
            if (direction > 0)
            {
                var across = new VisualElement { pickingMode = PickingMode.Ignore };
                across.AddToClassList("tm-buildbar__zoom-bar");
                across.AddToClassList("tm-buildbar__zoom-bar--across");
                face.Add(across);
            }
            face.AddManipulator(new Clickable(() => zoom?.Invoke(direction)));
            var label = strings.Get(labelKey);
            if (tooltip != null)
            {
                face.RegisterCallback<PointerEnterEvent>(_ => tooltip.ShowAfterDelay(face, label, true));
                face.RegisterCallback<PointerLeaveEvent>(_ => tooltip.Hide());
                face.RegisterCallback<PointerDownEvent>(_ => tooltip.Hide());
            }
            var block = new Shadowed { ShadowToken = "--shadow-control", name = face.name + "-block" };
            block.AddToClassList("tm-buildbar__zoom-block");
            if (first) block.AddToClassList("tm-buildbar__zoom-block--first");
            block.Add(face);
            Zoom.Add(block);
            zoomButtons.Add(face);
        }

        /// <summary>The detail box shows the hovered tool while the pointer is on one; the tooltip shows after the delay.</summary>
        void Hover(VisualElement element, string id)
        {
            element.RegisterCallback<PointerEnterEvent>(_ =>
            {
                hoveredTool = id;
                ShowDetail();
                ShowLobby();
                if (tooltip == null) return;
                var tool = ToolbarModel.Tool(id);
                tooltip.ShowAfterDelay(element, ToolbarModel.TooltipText(strings, tool), true);
            });
            element.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (hoveredTool == id) hoveredTool = null;
                ShowDetail();
                ShowLobby();
                tooltip?.Hide();
            });
            element.RegisterCallback<PointerDownEvent>(_ => tooltip?.Hide());
        }

        void OpenCategoryAt(int index)
        {
            if (index == openCategory) return;
            if (openCategory >= 0)
            {
                tabs[openCategory].RemoveFromClassList(TabOpenUssClassName);
                groups[openCategory].AddToClassList(GroupClosedUssClassName);
            }
            openCategory = index;
            tabs[index].AddToClassList(TabOpenUssClassName);
            groups[index].RemoveFromClassList(GroupClosedUssClassName);
            ToolRow.scrollOffset = Vector2.zero;
        }

        void ShowCurrent()
        {
            foreach (var pair in fixedButtons) pair.Value.EnableInClassList(FixedToolCurrentUssClassName, pair.Key == currentTool);
            foreach (var pair in tiles) pair.Value.Face.EnableInClassList(TileCurrentUssClassName, pair.Key == currentTool);
        }

        /// <summary>Hides the tiles and tabs the stars have not unlocked; when the open tab goes, the first shown one opens.</summary>
        void ShowUnlocked()
        {
            foreach (var tile in tiles.Values) tile.Block.style.display = ToolbarModel.Locked(tile.Tool, stars) ? DisplayStyle.None : DisplayStyle.Flex;
            var categories = ToolbarModel.Categories;
            for (var index = 0; index < categories.Count; index++)
            {
                var visible = ToolbarModel.Unlocked(categories[index], stars).Count > 0;
                tabVisible[index] = visible;
                tabs[index].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
            // With no visible tab at all the open one stays as it is and shows no tools.
            if (openCategory >= 0 && !tabVisible[openCategory])
            {
                var first = FirstVisibleCategory();
                if (tabVisible[first]) OpenCategoryAt(first);
            }
            shortTabs = null;
            UpdateTabLabels();
        }

        int FirstVisibleCategory()
        {
            for (var index = 0; index < tabVisible.Length; index++)
            {
                if (tabVisible[index]) return index;
            }
            return 0;
        }

        /// <summary>The hovered tool, else the current one.</summary>
        void ShowDetail()
        {
            var id = hoveredTool ?? currentTool;
            if (id == shownDetail) return;
            shownDetail = id;
            var tool = ToolbarModel.Tool(id);
            detailName.text = ToolbarModel.Name(strings, tool);
            var isUnit = !tool.IsFixed;
            sizeRow.style.display = isUnit ? DisplayStyle.Flex : DisplayStyle.None;
            priceRow.style.display = isUnit ? DisplayStyle.Flex : DisplayStyle.None;
            if (isUnit)
            {
                sizeValue.text = ToolbarModel.SizeText(strings, tool);
                priceValue.text = ToolbarModel.PriceDetailText(strings, tool);
            }
        }

        /// <summary>The height choice shows while the Lobby is the current tool and nothing else is hovered.</summary>
        void ShowLobby()
        {
            var shown = currentTool == ToolIds.Lobby && (hoveredTool ?? currentTool) == ToolIds.Lobby;
            if (shown != lobbyShown)
            {
                lobbyShown = shown;
                lobbyRow.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
            var locked = noteState == Note.Locked;
            var height = LobbyHeight;
            if (height != shownLobbyHeight)
            {
                shownLobbyHeight = height;
                var heights = ToolbarModel.LobbyHeights;
                for (var index = 0; index < lobbyButtons.Length; index++) lobbyButtons[index].EnableInClassList(LobbyHeightChosenUssClassName, heights[index] == height);
            }
            if (locked != shownLobbyLocked)
            {
                shownLobbyLocked = locked;
                lobbyRow.EnableInClassList(LobbyLockedUssClassName, locked);
            }
        }

        void ChooseLobbyHeight(int height)
        {
            if (!enabled || noteState == Note.Locked) return;
            chosenLobbyHeight = height;
            ShowLobby();
        }

        /// <summary>App.tsx: on the main lobby's level the height is the main lobby's, or the warning shows before the first lobby.</summary>
        void UpdateNote()
        {
            var next = Note.None;
            if (currentTool == ToolIds.Lobby && pointerLevel() == (int)Balance.TowerLayout.MainLobbyFloor)
            {
                next = mainLobbyHeight > 0 ? Note.Locked : Note.Warning;
            }
            if (next == noteState) return;
            noteState = next;
            if (next == Note.None)
            {
                note.AddToClassList(NoteHiddenUssClassName);
            }
            else
            {
                note.text = strings.Get(next == Note.Locked ? StringKeys.LobbyHeightLocked : StringKeys.MainLobbyWarning);
                note.RemoveFromClassList(NoteHiddenUssClassName);
            }
            ShowLobby();
        }

        /// <summary>Short tab labels when the full ones do not fit the row; measured only when the row's size changes.</summary>
        void UpdateTabLabels()
        {
            var available = Tabs.layout.width - Tabs.resolvedStyle.paddingLeft;
            if (float.IsNaN(available) || available <= 0f) return;
            var needed = 0f;
            for (var index = 0; index < tabs.Count; index++)
            {
                if (!tabVisible[index]) continue;
                var tab = tabs[index];
                var text = tab.MeasureTextSize(fullTabLabels[index], 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                var style = tab.resolvedStyle;
                needed += text.x + style.paddingLeft + style.paddingRight + style.borderLeftWidth + style.borderRightWidth + style.marginRight;
            }
            var useShort = needed > available;
            if (useShort == shortTabs) return;
            shortTabs = useShort;
            for (var index = 0; index < tabs.Count; index++) tabs[index].text = useShort ? shortTabLabels[index] : fullTabLabels[index];
        }

        static Shadowed Wrap(VisualElement face, string token)
        {
            var parent = face.parent;
            var index = parent.IndexOf(face);
            var block = new Shadowed { ShadowToken = token, name = face.name + "-block" };
            parent.Insert(index, block);
            block.Add(face);
            return block;
        }

        static T Find<T>(VisualElement root, string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }

        /// <summary>A tool tile: a Shadowed that lifts on hover.</summary>
        sealed class Tile
        {
            public Tile(ToolInfo tool, StringTable strings)
            {
                Tool = tool;
                Block = new Shadowed { name = "tm-buildbar-tile-" + tool.Id };
                Block.AddToClassList("tm-buildbar__tile-block");
                Face = Block.Face;
                Face.AddToClassList(TileUssClassName);
                Block.AddToClassList(Shadowed.LiftClassName);
                Face.Add(new ObraIcon { Icon = tool.Icon });
                var name = new Label(ToolbarModel.TileName(strings, tool)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                name.AddToClassList("tm-buildbar__tile-name");
                Face.Add(name);
                var price = new Label(ToolbarModel.PriceText(tool)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                price.AddToClassList("tm-buildbar__tile-price");
                Face.Add(price);
            }

            public ToolInfo Tool { get; }

            public Shadowed Block { get; }

            public VisualElement Face { get; }
        }
    }
}
