using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UIElements;
using Notice = TowerMagnate.Client.Core.Ui.Notice;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("TowerMagnate.Client.Tests.EditMode")]
[assembly: InternalsVisibleTo("TowerMagnate.Client.Tests.PlayMode")]

namespace TowerMagnate.Client.Ui
{
    /// <summary>The root's layers, back to front. Each is a full-size child of the root that lets clicks through.</summary>
    public enum UiLayer
    {
        World,
        Hud,
        Windows,
        Dialogs,
        Toasts,
        Start,
    }

    /// <summary>
    /// The game UI: a UIDocument on a PanelSettings made at runtime, the root of Uxml/Root with its
    /// layers, the UI scale and the frame loop. It lives on a child of the bootstrap, so it goes away
    /// with it. The scale follows the screen (or the target texture while one is set) and the size
    /// setting; on a change it sets the panel scale and the camera's bottom inset.
    /// </summary>
    public sealed class UiRoot : MonoBehaviour
    {
        const string RootUxmlPath = "Uxml/Root";
        const string ThemePath = "TowerMagnateTheme";
        /// <summary>The control-room theme (Centro de control), the default; -tmTheme obra or TM_UI_THEME=obra loads the base theme alone.</summary>
        const string CentroThemePath = "TowerMagnateThemeCentro";
        const string StringsPath = "Strings/es";
        const string RootName = "tm-root";
        const string CloseTitleKey = "ui.close";
        const string HalfScaleClass = "tm-half-scale";
        const string TooSmallClass = "tm-root--too-small";
        const string TooSmallMessageClass = "tm-too-small-message";

        /// <summary>Above the scene and anything else on screen.</summary>
        public const int SortingOrder = 100;

        static readonly string[] LayerNames = { "tm-world", "tm-hud", "tm-windows", "tm-dialogs", "tm-toasts", "tm-start" };

        /// <summary>The attached UI, or null before the hook ran or without a UI (-tmNoUi).</summary>
        public static UiRoot? Current { get; private set; }

        /// <summary>
        /// Raised once at the end of the UI hook, after Current is set. The Dev hook runs before the
        /// UI exists, so it subscribes here to act on the UI arguments.
        /// </summary>
        public static event Action<UiRoot>? Attached;

        readonly VisualElement[] layers = new VisualElement[LayerNames.Length];
        VisualElement? rootElement;
        Label? tooSmallMessage;
        RenderTexture? targetTexture;
        float sizeSetting = 1.0f;
        bool hidden;
        bool forcedTooSmall;
        bool wasCovering;
        int lastWidth = -1;
        int lastHeight = -1;
        int lastDisplayHeight = -1;
        List<string>? shotNotices;
        SettingsStore? settingsStore;
        SimHost? eventsHost;
        Func<bool>? keysBlocked;

        /// <summary>The KeysBlocked wrapper the last UI installed and the delegate it wrapped, so a new UI does not wrap a dead one.</summary>
        static Func<bool>? installedKeysBlocked;
        static Func<bool>? installedConsoleFocused;

        public TowerBootstrap Bootstrap { get; private set; } = null!;

        public StringTable Strings { get; private set; } = null!;

        public PanelSettings Panel { get; private set; } = null!;

        public UIDocument Document { get; private set; } = null!;

        public UiDriver Driver { get; private set; } = null!;

        /// <summary>The floating windows on the windows layer.</summary>
        public WindowHost Windows { get; private set; } = null!;

        /// <summary>The dialogs on the dialogs layer.</summary>
        public DialogHost Dialogs { get; private set; } = null!;

        /// <summary>The overlay selector in the top bar's overlay slot.</summary>
        public OverlaySelectorPresenter OverlaySelector { get; private set; } = null!;

        /// <summary>The overlay legend at the bottom left of the tower view, on the HUD layer.</summary>
        public OverlayLegendPresenter OverlayLegend { get; private set; } = null!;

        /// <summary>The top bar on the HUD layer.</summary>
        public TopBarPresenter TopBar { get; private set; } = null!;

        /// <summary>The Menú list under the logo, on the toasts layer.</summary>
        public MenuPresenter Menu { get; private set; } = null!;

        /// <summary>The speed row under the date block.</summary>
        public SpeedRowPresenter SpeedRow { get; private set; } = null!;

        /// <summary>Whether the pointer is over the UI, once a frame; CameraInput.PointerBlocked reads it.</summary>
        public PointerGate Pointer { get; private set; } = null!;

        /// <summary>The level ruler on both edges of the tower view.</summary>
        public LevelRulerPresenter Ruler { get; private set; } = null!;

        /// <summary>The soil strip with the build bar's and the news line's slots.</summary>
        public BottomChromePresenter BottomChrome { get; private set; } = null!;

        /// <summary>The tooltip of the build bar's tools, on the toasts layer.</summary>
        public TooltipPresenter Tooltip { get; private set; } = null!;

        /// <summary>The build bar in the bottom chrome's slot.</summary>
        public BuildBarPresenter BuildBar { get; private set; } = null!;

        /// <summary>The ghost's world markers and its cost label on the world layer.</summary>
        public GhostLabelPresenter Ghost { get; private set; } = null!;

        /// <summary>The pointer on the tower for the current tool: the tools' state machines, their commands and questions.</summary>
        public ToolInput Tools { get; private set; } = null!;

        /// <summary>Every command the UI sends goes through here: the toast on a refusal, the floating amount on an acceptance.</summary>
        public UiCommands Commands { get; private set; } = null!;

        /// <summary>The toast slot above the build bar.</summary>
        public ToastPresenter Toasts { get; private set; } = null!;

        /// <summary>The amounts that rise from what was built or removed, on the world layer.</summary>
        public FloatingAmounts Floats { get; private set; } = null!;

        /// <summary>The notices Avisos lists and the unread count of the Avisos button.</summary>
        public NoticeStore Notices { get; } = new NoticeStore();

        /// <summary>What the news line shows.</summary>
        public NoticeQueue News { get; } = new NoticeQueue();

        /// <summary>The news line in the bottom chrome's slot.</summary>
        public NewsLinePresenter NewsLine { get; private set; } = null!;

        /// <summary>The new-tower reset and the seeding of Avisos.</summary>
        public UiEpoch Epoch { get; private set; } = null!;

        /// <summary>The decision dialogs (bomb, fire) and the information dialogs (stars, tower rank, welcome).</summary>
        public EventDialogsPresenter EventDialogs { get; private set; } = null!;

        /// <summary>The Lupa's unit panel beside its unit.</summary>
        public FixedUnitPanel FixedPanel { get; private set; } = null!;

        /// <summary>The docks of the control-room layout: floors, side panel (Inspector), bottom dock and status bar.</summary>
        public ConsoleDocksPresenter Docks { get; private set; } = null!;

        /// <summary>What the unit window, the fixed panel and the rename window need.</summary>
        public UnitServices UnitServices { get; private set; } = null!;

        /// <summary>The portrait bakes of the person window and the people rows.</summary>
        public PortraitServices Portraits { get; private set; } = null!;

        /// <summary>What the person window and Personas seguidas need.</summary>
        public PersonServices PersonServices { get; private set; } = null!;

        /// <summary>The person of the front-most person window, or null when none is open.</summary>
        public string? SelectedPersonId
        {
            get
            {
                if (Windows == null) return null;
                var order = Windows.Stack.Order;
                for (var index = order.Count - 1; index >= 0; index--)
                {
                    if (order[index].Kind == WindowKind.Person && Windows.PresenterOf(WindowKind.Person, order[index].Target) != null) return order[index].Target;
                }
                return null;
            }
        }

        /// <summary>The unit of the Lupa's fixed panel, else of the front-most unit window, or null when neither is open.</summary>
        public string? SelectedUnitId
        {
            get
            {
                if (FixedPanel != null && FixedPanel.UnitId != null) return FixedPanel.UnitId;
                if (Windows == null) return null;
                var order = Windows.Stack.Order;
                for (var index = order.Count - 1; index >= 0; index--)
                {
                    if (order[index].Kind == WindowKind.Unit && Windows.PresenterOf(WindowKind.Unit, order[index].Target) != null) return order[index].Target;
                }
                return null;
            }
        }

        /// <summary>The green arrow over the selected person and the yellow line of their trip.</summary>
        public SelectionMarkerPresenter Selection { get; private set; } = null!;

        /// <summary>The start screens on the start layer: the login, the blockers, the start notices.</summary>
        public StartScreenPresenter StartScreen { get; private set; } = null!;

        /// <summary>The key shortcuts and the Esc chain.</summary>
        public ShortcutMap Shortcuts { get; private set; } = null!;

        /// <summary>The music and the sound effects, on the bootstrap's GameObject so they play on the start screens too.</summary>
        public AudioDirector Audio { get; private set; } = null!;

        /// <summary>
        /// The player's settings: read from settings.json at start, or the defaults in a run with
        /// -tmShots, -tmPerf or -runTests, which neither reads nor writes the file.
        /// </summary>
        public ClientSettings Settings { get; private set; } = new ClientSettings();

        /// <summary>
        /// Test only: when set, settings.json is read from and written to this folder, even in a
        /// -runTests run, and never the player's own. Display settings are still not applied.
        /// Read when a UI attaches; a test clears it in its teardown.
        /// </summary>
        public static string? SettingsDirectoryOverride { get; set; }

        /// <summary>
        /// True for a developer account's session (the developer flag of the save session the start
        /// resolved, TowerBootstrap.CurrentSession, which an env token learns from the server), or as
        /// DeveloperOverride forces it: the Menú shows the Debug row.
        /// </summary>
        public bool Developer => DeveloperOverride ?? SessionDeveloper();

        /// <summary>Where the session's developer flag comes from; tests replace it.</summary>
        internal Func<bool> SessionDeveloper { get; set; } = () => false;

        /// <summary>Forces the developer flag (the shot driver's open developer); null follows the session.</summary>
        internal bool? DeveloperOverride
        {
            get => developerOverride;
            set
            {
                developerOverride = value;
                if (Menu != null) Menu.SetRowShown(MenuPresenter.DebugRowId, Developer);
            }
        }

        bool? developerOverride;
        Label soundRow = null!;
        Slider effectsSlider = null!;
        Slider musicSlider = null!;
        SimHost? moneyHost;
        bool moneySent;

        /// <summary>True when this run applies the display settings: a player run, not a shot, measured or test run, nor the editor.</summary>
        bool displayApplies;

        /// <summary>
        /// Applies what Configuración's Aceptar gives: Sincronización vertical (in a player run
        /// only), Tamaño de la interfaz and Animar las noticias; then
        /// saves settings.json when this run uses it. The speed, auto pause and Dinero infinito are
        /// kept as they are now.
        /// </summary>
        public void ApplySettings(ClientSettings next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            Settings.VSync = next.VSync;
            Settings.UiSize = next.UiSize;
            Settings.AnimateNews = next.AnimateNews;
            SizeSetting = Settings.UiSize;
            ApplyDisplay();
            SaveSettings();
        }

        void ApplyDisplay()
        {
            if (!displayApplies) return;
            DisplaySettings.Apply(Settings);
        }

        /// <summary>
        /// The console's focus: the CameraInput.KeysBlocked delegate found at attach, which DevAttach
        /// sets to the console's focus; null in a release build. The shortcuts are off while it is true.
        /// </summary>
        public Func<bool>? ConsoleFocused { get; set; }

        /// <summary>True while the panel's focused element is a TextField (or inside one).</summary>
        public bool TextFieldFocused
        {
            get
            {
                if (Document == null) return false;
                var focused = Document.rootVisualElement?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
            }
        }

        /// <summary>Screen pixels per UI pixel.</summary>
        public float Scale { get; private set; }

        /// <summary>The scale the portraits were baked at; ScaleChanged clears the baker only when it moves.</summary>
        float portraitScale;

        /// <summary>The panel size in UI pixels (W and H).</summary>
        public Vector2 SizeUi { get; private set; }

        /// <summary>
        /// The panel's real size in UI pixels: SizeUi, except under ScreenSizeOverride, where the
        /// panel still covers the batch screen. The docks fit this size.
        /// </summary>
        public Vector2 PanelSizeUi { get; private set; }

        /// <summary>True below 1280 x 720 (or when a shot asks for the screen): only ui.windowTooSmall shows.</summary>
        public bool TooSmall { get; private set; }

        /// <summary>The "Tamaño de la interfaz" setting, one of UiScale.SizeSettings.</summary>
        public float SizeSetting
        {
            get => sizeSetting;
            set
            {
                if (sizeSetting == value) return;
                sizeSetting = value;
                Refresh(true);
            }
        }

        /// <summary>
        /// Null to draw on the screen, or a texture the panel draws into instead (shots, layout tests).
        /// The scale then follows the texture's size, and the panel clears it to transparent first.
        /// Setting it back to null also ends a forced too-small screen, which lasts for one shot.
        /// </summary>
        public RenderTexture? TargetTexture
        {
            get => targetTexture;
            set
            {
                targetTexture = value;
                if (value == null) forcedTooSmall = false;
                Panel.targetTexture = value;
                Panel.clearColor = value != null;
                Panel.colorClearValue = Color.clear;
                Refresh(true);
            }
        }

        /// <summary>Hides the whole UI and gives the camera its full height (a shot of the scene alone).</summary>
        public bool Hidden
        {
            get => hidden;
            set
            {
                hidden = value;
                if (rootElement != null) rootElement.style.display = value ? DisplayStyle.None : StyleKeyword.Null;
                ApplyInset();
            }
        }

        /// <summary>The screen size the scale follows instead of Screen, for tests on the batch screen of 640 x 480.</summary>
        internal Vector2Int? ScreenSizeOverride
        {
            get => screenSizeOverride;
            set
            {
                screenSizeOverride = value;
                Refresh(true);
            }
        }

        Vector2Int? screenSizeOverride;

        /// <summary>Shows the too-small state at any size (the shot screen tooSmall). Cleared by each Driver.Apply and when the target texture goes back to null.</summary>
        internal bool ForcedTooSmall
        {
            get => forcedTooSmall;
            set
            {
                forcedTooSmall = value;
                Refresh(true);
            }
        }

        public event Action<RenderFrame>? FrameUpdate;

        public event Action? ScaleChanged;

        public VisualElement Layer(UiLayer layer) => layers[(int)layer];

        /// <summary>Makes the UI on a child of the bootstrap and sets Current.</summary>
        internal static UiRoot Create(TowerBootstrap bootstrap)
        {
            var holder = new GameObject("Ui");
            // Inactive while the components are set up, so the UIDocument builds its tree once, with the panel set.
            holder.SetActive(false);
            holder.transform.SetParent(bootstrap.transform, false);
            var root = holder.AddComponent<UiRoot>();
            root.Init(bootstrap);
            holder.SetActive(true);
            root.Build();
            Current = root;
            return root;
        }

        /// <summary>The theme to load: the control-room theme, or the base theme when -tmTheme or TM_UI_THEME says obra.</summary>
        static string ChosenThemePath(string[] args)
        {
            string? chosen = Environment.GetEnvironmentVariable("TM_UI_THEME");
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-tmTheme") chosen = args[i + 1];
            }
            return chosen == "obra" ? ThemePath : CentroThemePath;
        }

        /// <summary>Raises Attached; the hook calls it last.</summary>
        internal static void RaiseAttached(UiRoot root) => Attached?.Invoke(root);

        void Init(TowerBootstrap bootstrap)
        {
            Bootstrap = bootstrap;
            var strings = Resources.Load<TextAsset>(StringsPath) ?? throw new InvalidOperationException("Resources/" + StringsPath + ".json is missing");
            Strings = StringTable.Parse(strings.text);
            CalendarText.Build(Strings);
            Panel = ScriptableObject.CreateInstance<PanelSettings>();
            Panel.name = "TowerMagnateUi";
            var themePath = ChosenThemePath(Environment.GetCommandLineArgs());
            Panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>(themePath) ?? throw new InvalidOperationException("Resources/" + themePath + ".tss is missing");
            Panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            Panel.sortingOrder = SortingOrder;
            Panel.clearColor = false;
            Document = gameObject.AddComponent<UIDocument>();
            Document.panelSettings = Panel;
            Document.visualTreeAsset = Resources.Load<VisualTreeAsset>(RootUxmlPath) ?? throw new InvalidOperationException("Resources/" + RootUxmlPath + ".uxml is missing");
            Driver = new UiDriver(() => Bootstrap.Frame, size => SizeSetting = size, () => ForcedTooSmall = false);
            Driver.OnScreen("tooSmall", () => ForcedTooSmall = true);
            LoadSettings(bootstrap, Environment.GetCommandLineArgs());
            WrapKeysBlocked();
        }

        /// <summary>
        /// Reads settings.json unless the run is a shot, measured or test run, restores the saved
        /// speed unless -tmSpeed set the start speed, and applies the display settings in a player
        /// run. The hook runs before the host is made, so InitialSpeed still counts. With
        /// SettingsDirectoryOverride set (tests), the file of that folder is read and written
        /// instead, in any run, and the speed and the display are left alone.
        /// </summary>
        void LoadSettings(TowerBootstrap bootstrap, string[] args)
        {
            var used = SettingsStore.UsedBy(args);
            displayApplies = used && !Application.isEditor;
            var directory = SettingsDirectoryOverride;
            if (directory != null)
            {
                settingsStore = new SettingsStore(directory);
                Settings = settingsStore.Load();
            }
            else if (used)
            {
                settingsStore = new SettingsStore(Application.persistentDataPath);
                Settings = settingsStore.Load();
                if (!SettingsStore.SpeedGiven(args)) bootstrap.InitialSpeed = Settings.Speed;
            }
            sizeSetting = Settings.UiSize;
            ApplyDisplay();
        }

        /// <summary>Keeps the speed the player picked in settings.json, when this run uses the file.</summary>
        void SaveSpeed(int speed)
        {
            if (settingsStore == null || Settings.Speed == speed) return;
            Settings.Speed = speed;
            SaveSettings();
        }

        /// <summary>Writes settings.json, when this run uses it; a disk that refuses only logs a warning.</summary>
        public void SaveSettings()
        {
            if (settingsStore == null) return;
            try
            {
                settingsStore.Save(Settings);
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("UiRoot: cannot write " + settingsStore.FilePath + ": " + e.Message);
            }
        }

        /// <summary>
        /// The camera keys (WASD, the arrows, + and -) stop while the console or a UI text field has
        /// focus. The UI hook runs after the Dev hook, so the delegate found here is the console's.
        /// </summary>
        void WrapKeysBlocked()
        {
            var found = CameraInput.KeysBlocked;
            if (found != null && found == installedKeysBlocked) found = installedConsoleFocused;
            ConsoleFocused = found;
            keysBlocked = () => ConsoleFocused?.Invoke() == true || TextFieldFocused;
            CameraInput.KeysBlocked = keysBlocked;
            installedKeysBlocked = keysBlocked;
            installedConsoleFocused = found;
        }

        /// <summary>The host once the first frame came, else null (the host is made after the UI hook).</summary>
        SimHost? StartedHost() => Bootstrap.Frame != null ? Bootstrap.Host : null;

        void Build()
        {
            var tree = Document.rootVisualElement;
            SetUpDocumentTree(tree);
            rootElement = tree.Q(RootName) ?? throw new InvalidOperationException("Uxml/Root has no " + RootName);
            for (var index = 0; index < LayerNames.Length; index++)
            {
                layers[index] = rootElement.Q(LayerNames[index]) ?? throw new InvalidOperationException("Uxml/Root has no " + LayerNames[index]);
            }
            tooSmallMessage = new Label(Strings.Get(StringKeys.WindowTooSmall)) { name = "tm-too-small", pickingMode = PickingMode.Ignore };
            tooSmallMessage.AddToClassList(TooSmallMessageClass);
            Layer(UiLayer.Start).Add(tooSmallMessage);
            // The host watches the target of each inspection entry while it is on the stack.
            Windows = new WindowHost(Layer(UiLayer.Windows), () => SizeUi, target => StartedHost()?.Watch(target), target => StartedHost()?.Unwatch(target));
            Windows.CloseTitle = Strings.Get(CloseTitleKey);
            Dialogs = new DialogHost(Layer(UiLayer.Dialogs));
            Pointer = new PointerGate(() => Document.rootVisualElement, () => Scale, DrawnHeight);
            Pointer.Install();
            Driver.OnPointer((x, y) => Pointer.ShotPoint = new Vector2(x, y));
            Driver.OnReset("pointer", () => Pointer.ShotPoint = null);
            // Back to front on the HUD layer: the ruler, the soil strip and its slots, then the top bar.
            Ruler = new LevelRulerPresenter(Layer(UiLayer.Hud), Strings, Bootstrap.TowerCamera, () => SizeUi, () => Scale, Pointer);
            BottomChrome = new BottomChromePresenter(Layer(UiLayer.Hud));
            Tooltip = new TooltipPresenter(Layer(UiLayer.Toasts));
            Tooltip.ShowTitlesUnder(rootElement);
            BuildBar = new BuildBarPresenter(BottomChrome.BuildBarSlot, Strings, () => Bootstrap.Frame, () => Ruler.HoveredLevel, direction => Bootstrap.TowerCamera.StepZoom(direction, null), Tooltip);
            Driver.OnTool(BuildBar.ApplyShot);
            Floats = new FloatingAmounts(Layer(UiLayer.World), Bootstrap.TowerCamera, () => Scale, null, () => SizeUi);
            Ghost = new GhostLabelPresenter(Layer(UiLayer.World), Strings, Bootstrap.TowerCamera, () => Scale, Bootstrap.Markers);
            Toasts = new ToastPresenter(Layer(UiLayer.Toasts));
            Commands = new UiCommands(StartedHost, () => Bootstrap.Frame, Strings, Toasts, Floats);
            Tools = new ToolInput(Bootstrap, BuildBar, Ghost, Pointer, Commands, Dialogs, Strings);
            BuildBar.ToolChanged += Tools.UseTool;
            Driver.OnPointer(Tools.ShotPointer);
            Driver.OnDrag(Tools.ShotDrag);
            Driver.OnReset("toolPreview", Tools.ShotReset);
            Driver.OnClick(Tools.ShotClick);
            BuildUnitWindows();
            foreach (var id in ConfirmDialogs.AllIds)
            {
                var dialogId = id;
                Driver.OnDialog(dialogId, () => Dialogs.Show(ToolInput.ConfirmSpec(Strings, ToolInput.SampleConfirmation(dialogId), () => { }, null, () => { })));
            }
            Driver.OnReset("confirmDialogs", CloseConfirmDialogs);
            Menu = new MenuPresenter(Layer(UiLayer.Toasts));
            // Before the top bar adds its window rows: the sound rows are the first of the Menú, in the same group.
            BuildSoundRows();
            TopBar = new TopBarPresenter(Layer(UiLayer.Hud), Strings, Windows, Menu, () => SizeUi);
            // The docks of the control-room layout: the side panel, the bottom dock and the status bar.
            Docks = new ConsoleDocksPresenter(Layer(UiLayer.Hud), rootElement!, Strings, Windows, BottomChrome, Notices, () => PanelSizeUi);
            Docks.OpenUnit = id =>
            {
                CenterOnUnit(id);
                Windows.Open(WindowKind.Unit, id);
            };
            Docks.OpenShaft = id => Windows.Open(WindowKind.Elevator, id);
            Docks.HostZoom(BuildBar.Zoom);
            Driver.OnOpen("dock", (target, _) => Docks.ShowPage(int.TryParse(target, out var dockPage) ? dockPage : 0));
            Driver.OnOpen("saveFailing", (_, _) => TopBar.ForcedSave = SaveStatus.Failing);
            Driver.OnReset("saveFailing", () => TopBar.ForcedSave = null);
            var startSpeed = Bootstrap.InitialSpeed >= GameSpeeds.Slowest ? Bootstrap.InitialSpeed : Settings.Speed;
            SpeedRow = new SpeedRowPresenter(Strings, StartedHost, () => Bootstrap.Frame, startSpeed, SaveSpeed);
            SpeedRow.AutoPause.Bomb = Settings.AutoPauseBomb;
            SpeedRow.AutoPause.Fire = Settings.AutoPauseFire;
            SpeedRow.AutoPause.Vip = Settings.AutoPauseVip;
            TopBar.HostSpeedRow(SpeedRow.Root);
            Driver.OnOpen("skip", (_, _) => SpeedRow.OpenList());
            Driver.OnReset("skip", SpeedRow.CloseList);
            Shortcuts = new ShortcutMap(SpeedRow, () => TextFieldFocused, () => ConsoleFocused?.Invoke() == true);
            // One Esc does one thing, in EscChain's order: drop the tool's gesture, else the front dialog
            // (a confirm closes with its safe choice, a decision takes the press and stays), else the
            // Menú, a window drag, the front window, the fixed unit panel, then back to the Lupa.
            Shortcuts.SetEscapeStep(EscStep.CancelDrag, () => Tools.Active, () => Tools.CancelGesture());
            Shortcuts.SetEscapeStep(EscStep.CloseDialog, () => Dialogs.Count > 0, () => Dialogs.CloseFrontWithSafeChoice());
            Shortcuts.SetEscapeStep(EscStep.CloseMenu, () => Menu.IsOpen, () => Menu.CloseIfOpen());
            Shortcuts.SetEscapeStep(EscStep.CancelWindowDrag, () => Windows.Dragging, Windows.CancelDrag);
            Shortcuts.SetEscapeStep(EscStep.CloseWindow, () => Windows.HasWindows, () => Windows.CloseFront());
            Shortcuts.SetEscapeStep(EscStep.CloseFixedPanel, () => FixedPanel.IsOpen, FixedPanel.Close);
            Shortcuts.SetEscapeStep(EscStep.SelectLupa, () => BuildBar.CurrentTool != ToolIds.Inspect, () => BuildBar.BackToInspect());
            Shortcuts.PickTool = BuildBar.Select;
            // The Menú is drawn over everything, so Esc closes it before the chain's first step.
            Shortcuts.Menu = Menu;
            BuildTowerWindows();
            BuildNotices();
            BuildMenuRows();
            BuildEventDialogs();
            BuildStartScreens();
            BuildAudio();
            // The docks set the window area first.
            ScaleChanged += Docks.UpdateFit;
            ScaleChanged += Windows.ClampAll;
            FrameUpdate += Windows.Refresh;
            FrameUpdate += FixedPanel.Refresh;
            FrameUpdate += TopBar.Refresh;
            FrameUpdate += Docks.Refresh;
            FrameUpdate += BuildBar.Refresh;
            ScaleChanged += TopBar.UpdateFit;
            BuildOverlays();
            Hidden = hidden;
            Refresh(true);
        }

        /// <summary>
        /// The unit, person, elevator, lobby and rename windows and the fixed unit panel: their
        /// factories, the Lupa click that opens them, the hover name, and the shot driver's unit:,
        /// person:, shaft:, lobby:, rename: and click.
        /// </summary>
        void BuildUnitWindows()
        {
            UnitServices = new UnitServices(Strings, Commands, Dialogs, Tooltip, () => Bootstrap.Frame, RenameWindowPresenter.OpenFor);
            var services = UnitServices;
            Portraits = new PortraitServices(Bootstrap.Portraits, Bootstrap.Atlases.Catalog, () => Scale);
            services.Portraits = Portraits;
            services.OpenPerson = (id, point) => Windows.Open(WindowKind.Person, id, point);
            PersonServices = new PersonServices(Strings, Commands, Tooltip, () => Bootstrap.Frame, RenameWindowPresenter.OpenFor, Portraits, Windows,
                (x, y) => Bootstrap.TowerCamera.CenterOn(x, y));
            var people = PersonServices;
            Windows.Register(WindowKind.Unit, entry => new UnitWindowPresenter(entry, services));
            Windows.Register(WindowKind.Person, entry => new PersonWindowPresenter(entry, people));
            Windows.Register(WindowKind.Followed, entry => new FollowedWindowPresenter(entry, people));
            // A new UI scale bakes every portrait again at its new size; a resize at the same scale keeps them.
            portraitScale = Scale;
            ScaleChanged += () =>
            {
                if (Scale == portraitScale) return;
                portraitScale = Scale;
                Bootstrap.Portraits.Clear();
            };
            Windows.Register(WindowKind.Elevator, entry => new ElevatorWindowPresenter(entry, services));
            Windows.Register(WindowKind.Lobby, entry => new LobbyWindowPresenter(entry, services));
            Windows.Register(WindowKind.Rename, entry => new RenameWindowPresenter(entry, Strings, Commands));
            RenameWindowPresenter.Host = Windows;
            FixedPanel = new FixedUnitPanel(Layer(UiLayer.Windows), rootElement!, Windows, services, Bootstrap.TowerCamera, () => Scale);
            Selection = new SelectionMarkerPresenter(Bootstrap.Markers, () => Bootstrap.Frame, () => SelectedPersonId,
                () => Bootstrap.RenderClock.T, () => Bootstrap.Animation.WrappedMs, () => Time.realtimeSinceStartupAsDouble * 1000.0)
            {
                SelectedUnit = () => SelectedUnitId,
                Focus = Bootstrap.SelectionFocus,
            };
            Tools.HoverTooltip = Tooltip;
            Tools.WorldToPanel = WorldPointToPanel;
            Tools.Inspected += OnInspected;
            BuildBar.ToolChanged += tool =>
            {
                if (tool != ToolIds.Inspect) FixedPanel.Close();
            };
            Driver.OnOpen("unit", (target, _) => Windows.Open(WindowKind.Unit, target));
            Driver.OnOpen("person", (target, _) => Windows.Open(WindowKind.Person, target));
            Driver.OnOpen("followed", (_, _) => Windows.Open(WindowKind.Followed));
            // shaft:<id> or shaft:auto, then the tab: shaft:auto:cars opens the first shaft on Cabinas.
            Driver.OnOpen("shaft", (target, rest) =>
            {
                if (Windows.Open(WindowKind.Elevator, target) is ElevatorWindowPresenter elevator) elevator.SelectTab(ElevatorWindowPresenter.ParseTab(rest));
            });
            Driver.OnOpen("lobby", (target, _) => Windows.Open(WindowKind.Lobby, target));
            Driver.OnOpen("rename", OpenRenameShot);
            Driver.OnReset("unitWindows", () =>
            {
                FixedPanel.Close();
                Windows.CloseTowerBound();
            });
            Driver.OnReset("followed", () => Windows.Close(WindowKind.Followed));
            Driver.OnSettle(UnitWindowsBuilt);
        }

        /// <summary>
        /// The overlay selector on the top bar and its legend on the HUD layer: Shift with 1 to 6,
        /// the names or digits as the bar's width allows, and the shot driver's overlay.
        /// </summary>
        void BuildOverlays()
        {
            OverlayLegend = new OverlayLegendPresenter(Layer(UiLayer.Hud), Strings);
            OverlaySelector = new OverlaySelectorPresenter(TopBar.OverlaySlot, Strings, StartedHost, () => Bootstrap.Frame, Tooltip);
            OverlaySelector.Changed += OverlayLegend.Show;
            OverlaySelector.ShowNames(TopBar.OverlayNamesShown);
            TopBar.FitChanged += () => OverlaySelector.ShowNames(TopBar.OverlayNamesShown);
            Shortcuts.PickOverlay = OverlaySelector.Select;
            Driver.OnOverlay(OverlaySelector.ApplyShot);
            Driver.OnSettle(() => OverlaySelector.Settled);
            FrameUpdate += OverlaySelector.Refresh;
        }

        /// <summary>
        /// The news line, Avisos, the unread badge and the new-tower reset; the shot driver's
        /// notices and avisos. A click on the news line opens Avisos and centers on the notice's
        /// unit; Ver in Avisos centers on the unit and opens its window.
        /// </summary>
        void BuildNotices()
        {
            Notices.Added += notice => News.Push(notice, RealMs());
            NewsLine = new NewsLinePresenter(BottomChrome.NewsLineSlot, Strings, News, () => Settings.AnimateNews, Tooltip);
            NewsLine.Clicked += OnNewsClicked;
            Windows.Register(WindowKind.Avisos, entry => new AvisosWindowPresenter(entry, Strings, Notices, SeeUnit));
            Epoch = new UiEpoch(Windows, FixedPanel, Dialogs, Toasts, Floats, News, Notices, BuildBar, Strings, StartedHost);
            Driver.OnOpen("avisos", (_, _) => Windows.Open(WindowKind.Avisos));
            Driver.OnReset("avisos", () =>
            {
                Windows.Close(WindowKind.Avisos);
                Windows.Stack.ForgetPlace(WindowKind.Avisos);
            });
            // The run to the shot's hour may have put real news on the line and on the badge; a shot starts with neither.
            Driver.OnReset("news", () =>
            {
                News.Clear();
                Notices.MarkRead();
                shotNotices = null;
            });
            Driver.OnNotices(keys => shotNotices = new List<string>(keys));
            // The shot waits for its notices and for the line to finish sliding in.
            Driver.OnSettle(() => shotNotices == null && !NewsLine.Sliding);
        }

        /// <summary>
        /// The Menú's rows after the window buttons that moved out of the bar (same group, so no
        /// rule between them): Configuración, Pausa automática with its note and three checkboxes,
        /// and Debug with Dinero infinito for developer sessions only. The account rows that
        /// follow the rule come from the start screens. Also Configuración's factory and the shot
        /// driver's settings, developer and menu (menu:autoPause and menu:debug open that section).
        /// </summary>
        void BuildMenuRows()
        {
            var group = TopBarPresenter.WindowRowGroup;
            Menu.AddRow(MenuPresenter.SettingsRowId, Strings.Get(StringKeys.WindowSettings), () => Windows.Open(WindowKind.Settings), group);

            var autoPause = new VisualElement { name = "tm-menu-autopause" };
            var note = new Label(Strings.Get(StringKeys.AutoPauseNote)) { name = MenuPresenter.AutoPauseNoteName, enableRichText = false };
            note.AddToClassList(MenuPresenter.NoteUssClassName);
            autoPause.Add(note);
            autoPause.Add(MenuPresenter.Checkbox(MenuPresenter.AutoPauseBombName, Strings.Get(StringKeys.AutoPauseBomb), Settings.AutoPauseBomb, on =>
            {
                Settings.AutoPauseBomb = on;
                SpeedRow.AutoPause.Bomb = on;
                SaveSettings();
            }));
            autoPause.Add(MenuPresenter.Checkbox(MenuPresenter.AutoPauseFireName, Strings.Get(StringKeys.AutoPauseFire), Settings.AutoPauseFire, on =>
            {
                Settings.AutoPauseFire = on;
                SpeedRow.AutoPause.Fire = on;
                SaveSettings();
            }));
            autoPause.Add(MenuPresenter.Checkbox(MenuPresenter.AutoPauseVipName, Strings.Get(StringKeys.AutoPauseVip), Settings.AutoPauseVip, on =>
            {
                Settings.AutoPauseVip = on;
                SpeedRow.AutoPause.Vip = on;
                SaveSettings();
            }));
            Menu.AddSection(MenuPresenter.AutoPauseRowId, Strings.Get(StringKeys.AutoPauseTitle), autoPause, group);

            // Dinero infinito goes to the host from LateUpdate (SyncInfiniteMoney), so a new host gets it too.
            var debug = new VisualElement { name = "tm-menu-debug" };
            debug.Add(MenuPresenter.Checkbox(MenuPresenter.InfiniteMoneyName, Strings.Get(StringKeys.DevInfiniteMoney), Settings.InfiniteMoney, on =>
            {
                Settings.InfiniteMoney = on;
                SaveSettings();
            }));
            Menu.AddSection(MenuPresenter.DebugRowId, Strings.Get(StringKeys.DevDebug), debug, group);
            SessionDeveloper = () => Bootstrap.CurrentSession?.Developer ?? false;
            Menu.SetRowShown(MenuPresenter.DebugRowId, Developer);

            Windows.Register(WindowKind.Settings, entry => new SettingsWindowPresenter(entry, Strings, () => Settings, ApplySettings));
            Driver.OnOpen("settings", (_, _) => Windows.Open(WindowKind.Settings));
            Driver.OnReset("settings", () =>
            {
                Windows.Close(WindowKind.Settings);
                Windows.Stack.ForgetPlace(WindowKind.Settings);
            });
            Driver.OnOpen("developer", (_, _) => DeveloperOverride = true);
            Driver.OnReset("developer", () => DeveloperOverride = null);
            Driver.OnOpen("menu", (section, _) =>
            {
                Menu.Open();
                if (section != null) Menu.Expand(section);
            });
            Driver.OnReset("menu", () =>
            {
                Menu.Close();
                Menu.Expand(null);
            });
        }

        /// <summary>
        /// The Menú's first rows, as GameMenu.tsx's SoundItems: "Sonido: sí" / "Sonido: no", which
        /// switches the sound and keeps the list open, and the Efectos and Música sliders, both off
        /// while the sound is off. Each change goes to the audio director and to settings.json; the
        /// Música slider and the Música window's volume bar are the same value.
        /// </summary>
        void BuildSoundRows()
        {
            var group = TopBarPresenter.WindowRowGroup;
            soundRow = new Label(SoundRowText()) { name = MenuPresenter.SoundName, enableRichText = false };
            soundRow.AddToClassList(MenuPresenter.RowUssClassName);
            Menu.AddEntry(MenuPresenter.SoundRowId, soundRow, group, () => SetSoundMuted(!Settings.SoundMuted));
            effectsSlider = MenuPresenter.SliderRow(MenuPresenter.EffectsName, Strings.Get(StringKeys.EffectsVolume), Settings.SoundVolume, SetSoundVolume);
            Menu.AddEntry(MenuPresenter.EffectsRowId, effectsSlider, group);
            musicSlider = MenuPresenter.SliderRow(MenuPresenter.MusicName, Strings.Get(StringKeys.MusicVolume), Settings.MusicVolume, SetMusicVolume);
            Menu.AddEntry(MenuPresenter.MusicRowId, musicSlider, group);
            ShowSound();
        }

        string SoundRowText() => Strings.Get(Settings.SoundMuted ? StringKeys.SoundOff : StringKeys.SoundOn);

        /// <summary>"Sonido: no" silences the effects and the music; the volumes are kept.</summary>
        internal void SetSoundMuted(bool muted)
        {
            Settings.SoundMuted = muted;
            SoundChanged();
        }

        /// <summary>The Efectos volume, 0 to 100.</summary>
        internal void SetSoundVolume(int volume)
        {
            Settings.SoundVolume = Mathf.Clamp(volume, 0, 100);
            SoundChanged();
        }

        /// <summary>The Música volume, 0 to 100, from the Menú or the Música window; the other one follows.</summary>
        internal void SetMusicVolume(int volume)
        {
            Settings.MusicVolume = Mathf.Clamp(volume, 0, 100);
            SoundChanged();
        }

        void SoundChanged()
        {
            if (Audio != null) Audio.ApplySettings(Settings);
            SaveSettings();
            ShowSound();
        }

        /// <summary>Writes the sound settings into the Menú rows and the Música window's volume bar.</summary>
        void ShowSound()
        {
            soundRow.text = SoundRowText();
            effectsSlider.SetEnabled(!Settings.SoundMuted);
            musicSlider.SetEnabled(!Settings.SoundMuted);
            if (Mathf.RoundToInt(effectsSlider.value) != Settings.SoundVolume) effectsSlider.SetValueWithoutNotify(Settings.SoundVolume);
            if (Mathf.RoundToInt(musicSlider.value) != Settings.MusicVolume) musicSlider.SetValueWithoutNotify(Settings.MusicVolume);
            if (Windows.PresenterOf(WindowKind.Music) is MusicWindowPresenter music) music.ShowVolume(Settings.MusicVolume);
        }

        /// <summary>Keeps music.playing in settings.json when play or stop changes it, as the web writes it.</summary>
        void OnMusicChanged()
        {
            var playing = Audio.Music.Playing;
            if (Settings.MusicPlaying == playing) return;
            Settings.MusicPlaying = playing;
            SaveSettings();
        }

        /// <summary>The Debug row follows the running session's developer flag, once a frame (no allocation, no disk).</summary>
        void RefreshDeveloper() => Menu.SetRowShown(MenuPresenter.DebugRowId, Developer);

        /// <summary>
        /// Dinero infinito reaches the host when a developer turns it on or off, and again for each
        /// new host (a new host starts without it), as the web sends it whenever the connection goes
        /// live. Nothing is sent for other accounts unless it was turned on before, as after a logout.
        /// </summary>
        void SyncInfiniteMoney(SimHost? host)
        {
            if (host == null) return;
            if (host != moneyHost)
            {
                moneyHost = host;
                moneySent = false;
            }
            var wanted = Developer && Settings.InfiniteMoney;
            if (wanted == moneySent) return;
            host.SetInfiniteMoney(wanted);
            moneySent = wanted;
        }

        /// <summary>
        /// The decision and information dialogs, and the shot driver's dialog bomb, fire, starsUp,
        /// towerRank and welcome. Between shots they close, so a shot shows only the one it asks for.
        /// </summary>
        void BuildEventDialogs()
        {
            EventDialogs = new EventDialogsPresenter(Dialogs, Strings, Commands, Notices.Add);
            FrameUpdate += EventDialogs.Refresh;
            foreach (var id in EventDialogsPresenter.ShotIds)
            {
                var dialogId = id;
                Driver.OnDialog(dialogId, () => EventDialogs.ShowForShot(dialogId));
            }
            Driver.OnReset("eventDialogs", EventDialogs.ResetForShot);
            Driver.OnSettle(() => EventDialogs.ShotSettled);
        }

        /// <summary>
        /// The start screens on the start layer and the Menú's account rows; the shot driver's
        /// start screens (login, register, connecting, loading, stale, cannotPlay, failed), the
        /// register form's errors (open registerErrors) and dialogs (newTower, newTowerSure, newTowerFailed, offline, conflictKept, serverWon).
        /// </summary>
        void BuildStartScreens()
        {
            StartScreen = new StartScreenPresenter(Layer(UiLayer.Start), Strings, Dialogs, Menu, Bootstrap);
            foreach (var id in StartScreenPresenter.ShotScreens)
            {
                var screenId = id;
                Driver.OnScreen(screenId, () => StartScreen.ShowForShot(screenId));
            }
            foreach (var id in StartScreenPresenter.ShotDialogs)
            {
                var dialogId = id;
                Driver.OnDialog(dialogId, () => StartScreen.ShowDialogForShot(dialogId));
            }
            Driver.OnOpen("registerErrors", (_, _) => StartScreen.FillRegisterErrorsForShot());
            Driver.OnOpen("sessionClosed", (_, _) => StartScreen.ShowSessionClosedForShot());
            Driver.OnReset("startScreen", StartScreen.ResetForShot);
        }

        /// <summary>
        /// The audio director on the bootstrap, configured from the settings (the music starts here
        /// when it was saved as playing, before any tower, in a run that uses settings.json), the car doors of each frame, and the
        /// click sound. The click listener is on the root element, which survives the UIDocument
        /// being turned off and on (KeepTreeInDocument), in the trickle-down phase so a button that
        /// stops the event still sounds. The host's events and command results join in Work. Also
        /// the Música window's factory and the shot driver's music, and music.playing saved on
        /// play and stop.
        /// </summary>
        void BuildAudio()
        {
            var director = Bootstrap.GetComponent<AudioDirector>();
            if (director == null)
            {
                director = Bootstrap.gameObject.AddComponent<AudioDirector>();
                // A run without settings.json (shots, perf, tests without SettingsDirectoryOverride) stays silent.
                director.Configure(Settings, settingsStore != null);
            }
            Audio = director;
            Audio.Groups = Commands.Sounds;
            FrameUpdate += Audio.OnFrame;
            Audio.Music.Changed += OnMusicChanged;
            // Música is not about the tower: the window host exists from the start, so it opens on the start screens too.
            Windows.Register(WindowKind.Music, entry => new MusicWindowPresenter(entry, Strings, Audio.Music, () => Settings.MusicVolume, SetMusicVolume));
            Driver.OnOpen("music", (_, _) => Windows.Open(WindowKind.Music));
            Driver.OnReset("music", () =>
            {
                Windows.Close(WindowKind.Music);
                Windows.Stack.ForgetPlace(WindowKind.Music);
            });
            rootElement!.RegisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
        }

        void OnUiClick(ClickEvent click)
        {
            if (ClickSounds(click.target as VisualElement, rootElement)) Audio.Trigger(SfxTriggers.UiClick);
        }

        /// <summary>
        /// True when the clicked element or an ancestor up to the root is a Button or a clickable row
        /// (Menú row, top bar window face, build tile), and none of them is a build bar tab or a
        /// window's close button: switching a tab and closing a window are not selections (App.tsx).
        /// </summary>
        internal static bool ClickSounds(VisualElement? target, VisualElement? root)
        {
            var sounds = false;
            for (var element = target; element != null; element = element.parent)
            {
                if (element.ClassListContains(BuildBarPresenter.TabUssClassName) || element.name == WindowPresenter.CloseButtonName) return false;
                if (element is Button || element.ClassListContains(MenuPresenter.RowUssClassName) || element.ClassListContains(TopBarPresenter.WindowUssClassName) ||
                    element.ClassListContains(BuildBarPresenter.TileUssClassName)) sounds = true;
                if (element == root) break;
            }
            return sounds;
        }

        static double RealMs() => Time.realtimeSinceStartupAsDouble * 1000.0;

        void OnNewsClicked(Notice notice)
        {
            Windows.Open(WindowKind.Avisos);
            if (notice.UnitId != null) CenterOnUnit(notice.UnitId);
        }

        /// <summary>Ver in Avisos: centers on the unit and opens its window, when the tower still has it.</summary>
        void SeeUnit(string unitId)
        {
            if (!CenterOnUnit(unitId)) return;
            Windows.Open(WindowKind.Unit, unitId);
        }

        /// <summary>Puts the middle of the unit at the middle of the view; false when the layout has no such unit.</summary>
        bool CenterOnUnit(string unitId)
        {
            if (!TryUnitFootprint(unitId, out var footprint)) return false;
            var bottom = WorldMap.FloorY(footprint.Level);
            var top = WorldMap.FloorYOfIndex(WorldMap.LevelIndex(footprint.Level) + footprint.Floors);
            Bootstrap.TowerCamera.CenterOn(footprint.X + footprint.Width / 2f, (bottom + top) / 2f);
            return true;
        }

        bool TryUnitFootprint(string unitId, out CellRect footprint)
        {
            footprint = default;
            var frame = Bootstrap.Frame;
            if (frame == null || frame.Phase != HostPhase.Running || frame.Layout == null) return false;
            if (!DemolishPlan.TryFindUnit(frame.Layout, unitId, out var unit)) return false;
            footprint = unit.Footprint;
            return true;
        }

        /// <summary>
        /// SimHost.EventRaised: an event of a newer tower resets the UI first (UiEpoch); one of an
        /// older tower is dropped. The event dialogs see every event. A news event goes to Avisos and the news line (the news the
        /// client words itself are skipped); money moved by a unit on screen floats over it.
        /// </summary>
        internal void OnEngineEvent(EngineEvent e, int epoch)
        {
            if (!Epoch.Observe(epoch)) return;
            EventDialogs.OnEvent(e, epoch);
            if (e is NewsEvent)
            {
                var notice = ClientEvents.ToNotice(e, e.Step, Strings);
                if (notice != null) Notices.Add(notice);
                return;
            }
            // The unit is looked up in the layout of the event's own tower: for a frame or so after a
            // Replace the newest frame may still be the old tower's, and the float would rise over another unit.
            if (IncomeEvents.TryFloat(e, out var amount, out var unitId) && Bootstrap.Frame?.TowerEpoch == epoch && TryUnitFootprint(unitId, out var footprint)) Floats.Income(amount, footprint);
        }

        /// <summary>
        /// The shot's notices, once Avisos has the tower's stored notices: each key (with or without
        /// <c>news.</c>, then <c>:unitId</c> for a notice tied to a unit) as a news event at the
        /// current step, with the fixture's sample parameters.
        /// </summary>
        void PushShotNotices(RenderFrame frame)
        {
            if (shotNotices == null || frame.Phase != HostPhase.Running || Epoch.SeededEpoch != frame.TowerEpoch) return;
            foreach (var token in shotNotices)
            {
                var colon = token.IndexOf(':');
                var name = colon < 0 ? token : token.Substring(0, colon);
                var key = name.StartsWith("news.", StringComparison.Ordinal) ? name : "news." + name;
                var unitId = colon < 0 ? null : token.Substring(colon + 1);
                OnEngineEvent(new NewsEvent { Key = key, UnitId = unitId, Step = frame.Step, Params = UiDriver.SampleParams(key) }, frame.TowerEpoch);
            }
            shotNotices = null;
        }

        static readonly WindowKind[] TowerWindowKinds = { WindowKind.Finance, WindowKind.Map, WindowKind.Stars, WindowKind.Forecast, WindowKind.Goals };

        /// <summary>
        /// Finanzas, Mapa de la torre, Estrellas, Pronóstico and Objetivos: their factories, M and
        /// F, and the shot driver's finance, map, stars, forecast and goals. Between shots they
        /// close and forget their places, so each shot shows them where a first opening puts them.
        /// </summary>
        void BuildTowerWindows()
        {
            var camera = Bootstrap.TowerCamera;
            Windows.Register(WindowKind.Finance, entry => new FinanceWindowPresenter(entry, Strings, Commands));
            Windows.Register(WindowKind.Map, entry => new MapWindowPresenter(entry, Strings, () => camera.Center, () => camera.Visible, camera.CenterOn));
            Windows.Register(WindowKind.Stars, entry => new StarsWindowPresenter(entry, Strings));
            Windows.Register(WindowKind.Forecast, entry => new ForecastWindowPresenter(entry, Strings));
            Windows.Register(WindowKind.Goals, entry => new GoalsWindowPresenter(entry, Strings));
            Shortcuts.ToggleWindow = Windows.Toggle;
            Driver.OnOpen("finance", (_, _) => Windows.Open(WindowKind.Finance));
            Driver.OnOpen("map", (_, _) => Windows.Open(WindowKind.Map));
            Driver.OnOpen("stars", (_, _) => Windows.Open(WindowKind.Stars));
            Driver.OnOpen("forecast", (_, _) => Windows.Open(WindowKind.Forecast));
            Driver.OnOpen("goals", (_, _) => Windows.Open(WindowKind.Goals));
            Driver.OnReset("towerWindows", () =>
            {
                foreach (var kind in TowerWindowKinds)
                {
                    Windows.Close(kind);
                    Windows.Stack.ForgetPlace(kind);
                }
            });
        }

        /// <summary>
        /// A Lupa click shows what it picked in the side panel: a unit or a site, a person, a shaft
        /// or one of its cars (the shaft's elevator window), or a lobby cell with nothing in front
        /// (PickOrder already tried the person, the car, the shaft and the unit first). A click on
        /// nothing empties the side panel. On a panel too narrow for the side panel the windows
        /// float beside the click, and a unit shows in the fixed panel.
        /// </summary>
        void OnInspected(PickResult pick, Vector2 panel)
        {
            var docking = Windows.DockSlot != null;
            if (pick.Kind == PickKind.Unit && !docking)
            {
                FixedPanel.Open(pick.Id);
                return;
            }
            FixedPanel.Close();
            switch (pick.Kind)
            {
                case PickKind.Unit:
                    Windows.Open(WindowKind.Unit, pick.Id, panel);
                    break;
                case PickKind.Person:
                    Windows.Open(WindowKind.Person, pick.Id, panel);
                    break;
                case PickKind.Shaft:
                case PickKind.Car:
                    Windows.Open(WindowKind.Elevator, pick.Id, panel);
                    break;
                case PickKind.Lobby:
                    Windows.Open(WindowKind.Lobby, pick.Id, panel);
                    break;
                default:
                    Windows.CloseDocked();
                    break;
            }
        }

        /// <summary><c>rename:unit:u3</c>: the rename window of the unit, with its type's name as placeholder.</summary>
        void OpenRenameShot(string? kind, string? id)
        {
            if (id == null || !RenameWindowPresenter.TryParse(kind + ":" + id, out var target)) throw new ArgumentException("ui.open rename:" + kind + ":" + id + ": rename needs unit:<id> or person:<id>");
            var placeholder = "";
            var layout = Bootstrap.Frame?.Layout;
            if (layout != null && target.Kind == InspectKind.Unit)
            {
                foreach (var unit in layout.Units)
                {
                    if (unit.Id == id) placeholder = UnitWindowModel.TypeName(Strings, unit.Type);
                }
            }
            RenameWindowPresenter.OpenFor(target, placeholder);
        }

        /// <summary>True when every inspection window and the fixed panel had their slot built (the shot's settle check). Allocates.</summary>
        bool UnitWindowsBuilt()
        {
            if (FixedPanel.Presenter != null && FixedPanel.Presenter.Status == SlotStatus.Empty) return false;
            foreach (var presenter in Windows.Presenters())
            {
                if (presenter is UnitWindowPresenter unit && unit.Status == SlotStatus.Empty) return false;
                if (presenter is ElevatorWindowPresenter elevator && elevator.Status == SlotStatus.Empty) return false;
                if (presenter is LobbyWindowPresenter lobby && lobby.Status == SlotStatus.Empty) return false;
                if (presenter is PersonWindowPresenter person && (person.Status == SlotStatus.Empty || (person.Status == SlotStatus.Live && person.Portrait.Texture == null))) return false;
            }
            return true;
        }

        /// <summary>A world point on the tower front in UI pixels, or null before the camera and the scale are known.</summary>
        Vector2? WorldPointToPanel(Vector2 world) =>
            GhostLabelPresenter.WorldToPanel(Bootstrap.TowerCamera, Scale, world.x, world.y, out var x, out var y) ? new Vector2(x, y) : (Vector2?)null;

        static void SetUpDocumentTree(VisualElement tree)
        {
            tree.pickingMode = PickingMode.Ignore;
            tree.style.position = Position.Absolute;
            tree.style.left = 0;
            tree.style.top = 0;
            tree.style.right = 0;
            tree.style.bottom = 0;
        }

        /// <summary>
        /// A UIDocument that was turned off and on again (the allocation baseline does it) makes a new
        /// tree from Uxml/Root; the UI's own tree, with every presenter's elements, goes back in its place.
        /// </summary>
        void KeepTreeInDocument()
        {
            if (rootElement == null || rootElement.panel != null) return;
            var tree = Document.rootVisualElement;
            if (tree == null || tree.panel == null) return;
            tree.Clear();
            SetUpDocumentTree(tree);
            tree.Add(rootElement);
        }

        /// <summary>Closes the confirm dialogs a shot's ui.dialog opened.</summary>
        void CloseConfirmDialogs()
        {
            foreach (var id in ConfirmDialogs.AllIds) Dialogs.Close(id);
        }

        /// <summary>The height in pixels of what the panel draws on: the target texture, else the screen.</summary>
        int DrawnHeight() => targetTexture != null ? targetTexture.height : Screen.height;

        /// <summary>
        /// The profiler marker around the presenters' work of a frame (LateUpdate). The perf recorder
        /// reads it with UI Toolkit's own PlayerLoop markers for the UI's main-thread time; dev code
        /// that drives the UI from outside (a measured window open) wraps its call in it too.
        /// </summary>
        public static readonly ProfilerMarker WorkMarker = new ProfilerMarker(WorkMarkerName);

        public const string WorkMarkerName = "TowerMagnate.Ui";

        void LateUpdate()
        {
            using (WorkMarker.Auto()) Work();
        }

        void Work()
        {
            KeepTreeInDocument();
            Refresh(false);
            Ruler.Refresh();
            var latest = Bootstrap.Frame;
            // A new tower resets the UI (UiEpoch); ToolInput makes its own state machines again.
            if (latest != null)
            {
                Epoch.Observe(latest.TowerEpoch);
                PushShotNotices(latest);
            }
            var host = StartedHost();
            if (host != null && host != eventsHost)
            {
                if (eventsHost != null)
                {
                    eventsHost.EventRaised -= SpeedRow.OnEvent;
                    eventsHost.EventRaised -= OnEngineEvent;
                    eventsHost.EventRaised -= Audio.OnEngineEvent;
                    eventsHost.CommandResolved -= Audio.OnCommandResolved;
                }
                eventsHost = host;
                host.EventRaised += SpeedRow.OnEvent;
                host.EventRaised += OnEngineEvent;
                host.EventRaised += Audio.OnEngineEvent;
                host.CommandResolved += Audio.OnCommandResolved;
            }
            RefreshDeveloper();
            SyncInfiniteMoney(host);
            // Speed, tools and shortcuts work only while the tower plays: not behind a start screen, not frozen.
            // The start screens refresh before the tools read the pointer, so on the frame a screen
            // starts covering, the tools are already blocked and the Lupa is back.
            StartScreen.Refresh();
            // Below 1280 x 720 every layer is hidden and the message covers the game, as a start screen does.
            var covering = StartScreen.Covering || TooSmall;
            // A cover that starts puts the Lupa back and drops a window drag, so nothing waits behind it.
            if (covering && !wasCovering)
            {
                BuildBar.ResetToInspect();
                if (Windows.Dragging) Windows.CancelDrag();
            }
            wasCovering = covering;
            Tools.Blocked = covering;
            var playable = host != null && !host.Frozen && !Bootstrap.Starting && !covering;
            SpeedRow.Enabled = playable;
            BuildBar.Enabled = playable;
            Shortcuts.Enabled = !covering;
            Tools.Update();
            Ghost.Refresh();
            Selection.Refresh();
            Floats.Refresh();
            Toasts.Update();
            Shortcuts.Update();
            Menu.Update();
            var frame = Bootstrap.Frame;
            if (frame != null)
            {
                SpeedRow.Refresh(frame);
                FrameUpdate?.Invoke(frame);
            }
            NewsLine.Refresh();
            TopBar.SetUnread(Notices.Unread);
        }

        /// <summary>
        /// Recomputes the scale and the UI size when the window or the display changed (the player
        /// resized the window or moved it to another monitor) or force is set; three integer compares
        /// otherwise. The scale follows the display's height, not the window's, so the UI keeps its
        /// size on screen whatever the window's size; a smaller window shows less of the tower. A
        /// target texture or ScreenSizeOverride stands for a whole display of its size (shots, tests).
        /// </summary>
        void Refresh(bool force)
        {
            if (rootElement == null) return;
            int width, height, displayHeight;
            if (targetTexture != null)
            {
                width = targetTexture.width;
                height = targetTexture.height;
                displayHeight = height;
            }
            else if (screenSizeOverride.HasValue)
            {
                width = screenSizeOverride.Value.x;
                height = screenSizeOverride.Value.y;
                displayHeight = height;
            }
            else
            {
                width = Screen.width;
                height = Screen.height;
                displayHeight = DisplayHeight(height);
            }
            if (!force && width == lastWidth && height == lastHeight && displayHeight == lastDisplayHeight) return;
            lastWidth = width;
            lastHeight = height;
            lastDisplayHeight = displayHeight;

            var previousScale = Scale;
            var previousSize = SizeUi;
            Scale = UiScale.Compute(displayHeight, sizeSetting);
            SizeUi = new Vector2(width / Scale, height / Scale);
            PanelSizeUi = targetTexture == null && screenSizeOverride.HasValue ? new Vector2(Screen.width / Scale, Screen.height / Scale) : SizeUi;
            Panel.scale = Scale;
            ApplyInset();
            rootElement.EnableInClassList(HalfScaleClass, UiScale.IsHalf(Scale));
            TooSmall = forcedTooSmall || UiScale.TooSmall(width, height);
            rootElement.EnableInClassList(TooSmallClass, TooSmall);
            // The start layer, which holds the message, takes the pointer over the whole panel, so
            // the tower, the wheel and a middle drag get nothing.
            Layer(UiLayer.Start).pickingMode = TooSmall ? PickingMode.Position : PickingMode.Ignore;
            if (Scale != previousScale || SizeUi != previousSize) ScaleChanged?.Invoke();
        }

        /// <summary>The height of the monitor the window is on, or the window's own height where the player has no display information (the batch screen).</summary>
        static int DisplayHeight(int windowHeight)
        {
            var display = Screen.currentResolution.height;
            return display > 0 && !Application.isBatchMode ? Math.Max(display, windowHeight) : windowHeight;
        }

        void ApplyInset()
        {
            if (Bootstrap == null) return;
            Bootstrap.TowerCamera.BottomInsetPixels = hidden ? 0f : UiScale.BottomChromeUi * Scale;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (eventsHost != null && SpeedRow != null) eventsHost.EventRaised -= SpeedRow.OnEvent;
            if (eventsHost != null) eventsHost.EventRaised -= OnEngineEvent;
            if (Audio != null && Audio.Music != null) Audio.Music.Changed -= OnMusicChanged;
            if (eventsHost != null && !ReferenceEquals(Audio, null))
            {
                eventsHost.EventRaised -= Audio.OnEngineEvent;
                eventsHost.CommandResolved -= Audio.OnCommandResolved;
            }
            eventsHost = null;
            if (keysBlocked != null && CameraInput.KeysBlocked == keysBlocked) CameraInput.KeysBlocked = ConsoleFocused;
            Pointer?.Uninstall();
            if (Panel != null)
            {
                Panel.targetTexture = null;
                Object.Destroy(Panel);
            }
        }
    }
}
