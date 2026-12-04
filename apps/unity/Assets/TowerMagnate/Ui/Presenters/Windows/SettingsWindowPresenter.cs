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
    /// Configuración (spec "Settings"), from the Menú: 280 wide, Sincronización vertical, Tamaño de
    /// la interfaz (85, 100, 115 and 130 %) and Animar las noticias. There is no screen mode or
    /// resolution: the game always runs in a window the player can resize. The fields edit a copy of the settings; Aceptar
    /// hands it to UiRoot, which applies and saves it, and closes the window; Cancelar closes it
    /// and changes nothing. The window sends no command.
    /// </summary>
    public sealed class SettingsWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 280f;
        const string UxmlPath = "Uxml/SettingsWindow";

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly Func<ClientSettings> current;
        readonly Action<ClientSettings> accept;
        ClientSettings draft = new ClientSettings();
        bool filling;

        DropdownField vsync = null!;
        DropdownField uiSize = null!;
        DropdownField news = null!;
        Button acceptButton = null!;
        Button cancelButton = null!;

        /// <param name="current">The settings in use; the window edits a copy.</param>
        /// <param name="accept">Applies and saves the edited copy (Aceptar).</param>
        public SettingsWindowPresenter(WindowEntry entry, StringTable strings, Func<ClientSettings> current, Action<ClientSettings> accept) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.current = current ?? throw new ArgumentNullException(nameof(current));
            this.accept = accept ?? throw new ArgumentNullException(nameof(accept));
        }

        public override float Width => WindowWidth;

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
            Label(body, "tm-settings-vsync-label", StringKeys.SettingsVsync);
            Label(body, "tm-settings-size-label", StringKeys.SettingsUiSize);
            Label(body, "tm-settings-news-label", StringKeys.SettingsNewsMotion);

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
