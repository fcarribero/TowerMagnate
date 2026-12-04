using System;
using System.Runtime.CompilerServices;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;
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
        const string StringsPath = "Strings/es";
        const string RootName = "tm-root";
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
        int lastWidth = -1;
        int lastHeight = -1;

        public TowerBootstrap Bootstrap { get; private set; } = null!;

        public StringTable Strings { get; private set; } = null!;

        public PanelSettings Panel { get; private set; } = null!;

        public UIDocument Document { get; private set; } = null!;

        public UiDriver Driver { get; private set; } = null!;

        /// <summary>The floating windows on the windows layer.</summary>
        public WindowHost Windows { get; private set; } = null!;

        /// <summary>The dialogs on the dialogs layer.</summary>
        public DialogHost Dialogs { get; private set; } = null!;

        /// <summary>The top bar on the HUD layer.</summary>
        public TopBarPresenter TopBar { get; private set; } = null!;

        /// <summary>The Menú list under the logo, on the toasts layer.</summary>
        public MenuPresenter Menu { get; private set; } = null!;

        /// <summary>Screen pixels per UI pixel.</summary>
        public float Scale { get; private set; }

        /// <summary>The panel size in UI pixels (W and H).</summary>
        public Vector2 SizeUi { get; private set; }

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
            Panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ThemePath) ?? throw new InvalidOperationException("Resources/" + ThemePath + ".tss is missing");
            Panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            Panel.sortingOrder = SortingOrder;
            Panel.clearColor = false;
            Document = gameObject.AddComponent<UIDocument>();
            Document.panelSettings = Panel;
            Document.visualTreeAsset = Resources.Load<VisualTreeAsset>(RootUxmlPath) ?? throw new InvalidOperationException("Resources/" + RootUxmlPath + ".uxml is missing");
            Driver = new UiDriver(() => Bootstrap.Frame, size => SizeSetting = size, () => ForcedTooSmall = false);
            Driver.OnScreen("tooSmall", () => ForcedTooSmall = true);
        }

        void Build()
        {
            var tree = Document.rootVisualElement;
            tree.pickingMode = PickingMode.Ignore;
            tree.style.position = Position.Absolute;
            tree.style.left = 0;
            tree.style.top = 0;
            tree.style.right = 0;
            tree.style.bottom = 0;
            rootElement = tree.Q(RootName) ?? throw new InvalidOperationException("Uxml/Root has no " + RootName);
            for (var index = 0; index < LayerNames.Length; index++)
            {
                layers[index] = rootElement.Q(LayerNames[index]) ?? throw new InvalidOperationException("Uxml/Root has no " + LayerNames[index]);
            }
            tooSmallMessage = new Label(Strings.Get(StringKeys.WindowTooSmall)) { name = "tm-too-small", pickingMode = PickingMode.Ignore };
            tooSmallMessage.AddToClassList(TooSmallMessageClass);
            Layer(UiLayer.Start).Add(tooSmallMessage);
            Windows = new WindowHost(Layer(UiLayer.Windows), () => SizeUi);
            Dialogs = new DialogHost(Layer(UiLayer.Dialogs));
            Menu = new MenuPresenter(Layer(UiLayer.Toasts));
            TopBar = new TopBarPresenter(Layer(UiLayer.Hud), Strings, Windows, Menu, () => SizeUi);
            Driver.OnOpen("menu", (_, _) => Menu.Open());
            Driver.OnReset("menu", Menu.Close);
            ScaleChanged += Windows.ClampAll;
            FrameUpdate += Windows.Refresh;
            FrameUpdate += TopBar.Refresh;
            ScaleChanged += TopBar.UpdateFit;
            Hidden = hidden;
            Refresh(true);
        }

        void LateUpdate()
        {
            Refresh(false);
            Menu.Update();
            var frame = Bootstrap.Frame;
            if (frame != null) FrameUpdate?.Invoke(frame);
        }

        /// <summary>Recomputes the scale when the screen size changed or force is set; two integer compares otherwise.</summary>
        void Refresh(bool force)
        {
            if (rootElement == null) return;
            int width, height;
            if (targetTexture != null)
            {
                width = targetTexture.width;
                height = targetTexture.height;
            }
            else if (screenSizeOverride.HasValue)
            {
                width = screenSizeOverride.Value.x;
                height = screenSizeOverride.Value.y;
            }
            else
            {
                width = Screen.width;
                height = Screen.height;
            }
            if (!force && width == lastWidth && height == lastHeight) return;
            lastWidth = width;
            lastHeight = height;

            var previousScale = Scale;
            var previousSize = SizeUi;
            Scale = UiScale.Compute(height, sizeSetting);
            SizeUi = new Vector2(width / Scale, height / Scale);
            Panel.scale = Scale;
            ApplyInset();
            rootElement.EnableInClassList(HalfScaleClass, UiScale.IsHalf(Scale));
            TooSmall = forcedTooSmall || UiScale.TooSmall(width, height);
            rootElement.EnableInClassList(TooSmallClass, TooSmall);
            if (Scale != previousScale || SizeUi != previousSize) ScaleChanged?.Invoke();
        }

        void ApplyInset()
        {
            if (Bootstrap == null) return;
            Bootstrap.TowerCamera.BottomInsetPixels = hidden ? 0f : UiScale.BottomChromeUi * Scale;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (Panel != null)
            {
                Panel.targetTexture = null;
                Object.Destroy(Panel);
            }
        }
    }
}
