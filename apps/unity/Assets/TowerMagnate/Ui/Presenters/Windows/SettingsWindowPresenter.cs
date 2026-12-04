using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Configuración (spec "Settings"), from the Menú: 280 wide, Pantalla (Ventana, Pantalla
    /// completa, Ventana sin bordes), Resolución (the monitor's sizes of 1280 x 720 and up; only in
    /// Ventana and Pantalla completa), Sincronización vertical, Tamaño de la interfaz (85, 100,
    /// 115 and 130 %) and Animar las noticias. The fields edit a copy of the settings; Aceptar
    /// hands it to UiRoot, which applies and saves it, and closes the window; Cancelar closes it
    /// and changes nothing. The window sends no command.
    /// </summary>
    public sealed class SettingsWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 280f;
        const string UxmlPath = "Uxml/SettingsWindow";

        static readonly string[] DisplayModes = { ClientSettings.Window, ClientSettings.Fullscreen, ClientSettings.Borderless };

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly Func<ClientSettings> current;
        readonly Action<ClientSettings> accept;
        readonly Func<IReadOnlyList<(int Width, int Height)>> resolutions;
        readonly List<(int Width, int Height)> sizes = new List<(int Width, int Height)>();
        ClientSettings draft = new ClientSettings();
        bool filling;

        DropdownField display = null!;
        DropdownField resolution = null!;
        DropdownField vsync = null!;
        DropdownField uiSize = null!;
        DropdownField news = null!;
        Button acceptButton = null!;
        Button cancelButton = null!;

        /// <param name="current">The settings in use; the window edits a copy.</param>
        /// <param name="accept">Applies and saves the edited copy (Aceptar).</param>
        /// <param name="resolutions">The monitor's sizes to offer, of 1280 x 720 and up.</param>
        public SettingsWindowPresenter(WindowEntry entry, StringTable strings, Func<ClientSettings> current, Action<ClientSettings> accept,
            Func<IReadOnlyList<(int Width, int Height)>> resolutions) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.current = current ?? throw new ArgumentNullException(nameof(current));
            this.accept = accept ?? throw new ArgumentNullException(nameof(accept));
            this.resolutions = resolutions ?? throw new ArgumentNullException(nameof(resolutions));
        }

        public override float Width => WindowWidth;

        public DropdownField DisplayField => display;

        public DropdownField ResolutionField => resolution;

        public DropdownField VSyncField => vsync;

        public DropdownField UiSizeField => uiSize;

        public DropdownField NewsField => news;

        public Button AcceptButton => acceptButton;

        public Button CancelButton => cancelButton;

        /// <summary>The settings as the fields have them now.</summary>
        public ClientSettings Draft => draft;

        protected override void Build(VisualElement body)
        {
            var tree = Template().CloneTree();
            while (tree.childCount > 0) body.Add(tree[0]);
            SetTitle(strings.Upper(StringKeys.WindowSettings));
            Label(body, "tm-settings-display-label", StringKeys.SettingsDisplay);
            Label(body, "tm-settings-resolution-label", StringKeys.SettingsResolution);
            Label(body, "tm-settings-vsync-label", StringKeys.SettingsVsync);
            Label(body, "tm-settings-size-label", StringKeys.SettingsUiSize);
            Label(body, "tm-settings-news-label", StringKeys.SettingsNewsMotion);

            display = Find<DropdownField>(body, "tm-settings-display");
            display.choices = new List<string> { strings.Get(StringKeys.SettingsWindow), strings.Get(StringKeys.SettingsFullscreen), strings.Get(StringKeys.SettingsBorderless) };
            display.RegisterValueChangedCallback(_ =>
            {
                if (filling || display.index < 0) return;
                draft.DisplayMode = DisplayModes[display.index];
                FillResolution();
            });

            resolution = Find<DropdownField>(body, "tm-settings-resolution");
            resolution.RegisterValueChangedCallback(_ =>
            {
                if (filling || resolution.index < 0 || resolution.index >= sizes.Count) return;
                draft.Width = sizes[resolution.index].Width;
                draft.Height = sizes[resolution.index].Height;
            });

            var yesNo = new List<string> { strings.Get(StringKeys.SettingsYes), strings.Get(StringKeys.SettingsNo) };
            vsync = Find<DropdownField>(body, "tm-settings-vsync");
            vsync.choices = new List<string>(yesNo);
            vsync.RegisterValueChangedCallback(_ => { if (!filling && vsync.index >= 0) draft.VSync = vsync.index == 0; });

            uiSize = Find<DropdownField>(body, "tm-settings-size");
            var sizeChoices = new List<string>(UiScale.SizeSettings.Length);
            foreach (var size in UiScale.SizeSettings)
            {
                sizeChoices.Add(strings.Format(StringKeys.SettingsUiSizeValue, ("n", Mathf.RoundToInt(size * 100f).ToString(CultureInfo.InvariantCulture))));
            }
            uiSize.choices = sizeChoices;
            uiSize.RegisterValueChangedCallback(_ => { if (!filling && uiSize.index >= 0) draft.UiSize = UiScale.SizeSettings[uiSize.index]; });

            news = Find<DropdownField>(body, "tm-settings-news");
            news.choices = new List<string>(yesNo);
            news.RegisterValueChangedCallback(_ => { if (!filling && news.index >= 0) draft.AnimateNews = news.index == 0; });

            acceptButton = Find<Button>(body, "tm-settings-accept");
            acceptButton.text = strings.Upper(StringKeys.Accept);
            acceptButton.clicked += Accept;
            cancelButton = Find<Button>(body, "tm-settings-cancel");
            cancelButton.text = strings.Upper(StringKeys.Cancel);
            cancelButton.clicked += Close;
            Fill();
        }

        public override void Refresh(RenderFrame frame)
        {
        }

        /// <summary>Hands the edited settings to UiRoot (it applies and saves them) and closes.</summary>
        public void Accept()
        {
            accept(draft.Copy());
            Close();
        }

        /// <summary>Puts the settings in use into the fields.</summary>
        void Fill()
        {
            draft = current().Copy();
            filling = true;
            try
            {
                display.index = Math.Max(0, Array.IndexOf(DisplayModes, draft.DisplayMode));
                vsync.index = draft.VSync ? 0 : 1;
                var sizeIndex = 1;
                for (var index = 0; index < UiScale.SizeSettings.Length; index++)
                {
                    if (Math.Abs(UiScale.SizeSettings[index] - draft.UiSize) < 1e-4f) sizeIndex = index;
                }
                uiSize.index = sizeIndex;
                news.index = draft.AnimateNews ? 0 : 1;
            }
            finally
            {
                filling = false;
            }
            FillResolution();
        }

        /// <summary>
        /// The sizes offered and the one picked: the setting's, else the monitor's own. A saved size
        /// the monitor does not list is offered too. Off in Ventana sin bordes, which always uses the
        /// monitor's own size.
        /// </summary>
        void FillResolution()
        {
            sizes.Clear();
            sizes.AddRange(resolutions());
            var picked = draft.Width.HasValue && draft.Height.HasValue ? (draft.Width.Value, draft.Height.Value) : DisplaySettings.Native();
            if (!sizes.Contains(picked) && picked.Item1 >= ClientSettings.MinWidth && picked.Item2 >= ClientSettings.MinHeight) sizes.Add(picked);
            var choices = new List<string>(sizes.Count);
            foreach (var size in sizes)
            {
                choices.Add(strings.Format(StringKeys.SettingsResolutionValue,
                    ("w", size.Width.ToString(CultureInfo.InvariantCulture)), ("h", size.Height.ToString(CultureInfo.InvariantCulture))));
            }
            filling = true;
            try
            {
                resolution.choices = choices;
                var at = sizes.IndexOf(picked);
                if (at >= 0) resolution.index = at;
                else resolution.SetValueWithoutNotify("");
            }
            finally
            {
                filling = false;
            }
            resolution.SetEnabled(DisplaySettings.HasResolution(draft.DisplayMode) && sizes.Count > 0);
        }

        void Label(VisualElement body, string name, string key)
        {
            var label = Find<Label>(body, name);
            label.enableRichText = false;
            label.text = strings.Get(key);
        }

        static T Find<T>(VisualElement body, string name) where T : VisualElement =>
            body.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
