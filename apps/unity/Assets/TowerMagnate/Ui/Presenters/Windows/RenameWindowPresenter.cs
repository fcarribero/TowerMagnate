using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The rename window of a unit or a person (the web's PromptDialog under dialog.rename): 200
    /// wide, "Nombre" over a field of 24 characters that starts with the current name and shows the
    /// type's name when empty, then Cancelar and Aceptar. Aceptar or Enter sends RenameUnitCommand
    /// or RenamePersonCommand with the trimmed name when it changed; an empty name removes the
    /// custom one. Only one rename window is open at a time (WindowStack's limit for the kind); its
    /// stack target is "unit:u3" or "person:p12".
    /// </summary>
    public sealed class RenameWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 200f;
        public const int NameMaxLength = UnitWindowModel.NameMaxLength;
        public const string FieldName = "tm-rename-field";
        public const string AcceptName = "tm-rename-accept";
        public const string CancelName = "tm-rename-cancel";
        const string UxmlPath = "Uxml/RenameWindow";

        /// <summary>What OpenFor asked for each stack target, read by the window it opens.</summary>
        static readonly Dictionary<string, (string Placeholder, string? Current)> asked = new Dictionary<string, (string, string?)>();

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly UiCommands commands;
        TextField field = null!;
        string placeholder = "";
        string current = "";

        public RenameWindowPresenter(WindowEntry entry, StringTable strings, UiCommands commands) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.commands = commands ?? throw new ArgumentNullException(nameof(commands));
            if (entry.Target == null || !TryParse(entry.Target, out var target)) throw new ArgumentException("A rename window needs unit:<id> or person:<id>", nameof(entry));
            Target = target;
        }

        /// <summary>The windows the static OpenFor opens through; set by UiRoot.</summary>
        public static WindowHost? Host { get; set; }

        public override float Width => WindowWidth;

        public InspectTarget Target { get; }

        /// <summary>The name field.</summary>
        public TextField Field => field;

        /// <summary>The placeholder shown while the field is empty: the type's name.</summary>
        public string Placeholder => placeholder;

        /// <summary>Opens the rename window of a unit or a person, near the pointer's window, with the type's name as placeholder.</summary>
        public static void OpenFor(InspectTarget target, string placeholder) => OpenFor(target, placeholder, null);

        /// <summary>Opens it with the current custom name in the field.</summary>
        public static void OpenFor(InspectTarget target, string placeholder, string? current)
        {
            if (Host == null) throw new InvalidOperationException("RenameWindowPresenter.Host is not set");
            var key = TargetOf(target);
            asked[key] = (placeholder ?? "", current);
            // Opened again on the same target, the window comes to the front with the field filled again.
            (Host.PresenterOf(WindowKind.Rename, key) as RenameWindowPresenter)?.Fill();
            Host.Open(WindowKind.Rename, key);
        }

        /// <summary>"unit:u3" or "person:p12".</summary>
        public static string TargetOf(InspectTarget target)
        {
            switch (target.Kind)
            {
                case InspectKind.Unit: return "unit:" + target.Id;
                case InspectKind.Person: return "person:" + target.Id;
                default: throw new ArgumentException("Only units and people have names", nameof(target));
            }
        }

        public static bool TryParse(string text, out InspectTarget target)
        {
            target = default;
            var colon = text.IndexOf(':');
            if (colon <= 0 || colon == text.Length - 1) return false;
            var id = text.Substring(colon + 1);
            switch (text.Substring(0, colon))
            {
                case "unit":
                    target = InspectTarget.Unit(id);
                    return true;
                case "person":
                    target = InspectTarget.Person(id);
                    return true;
                default:
                    return false;
            }
        }

        protected override void Build(VisualElement body)
        {
            var tree = Template().CloneTree();
            while (tree.childCount > 0) body.Add(tree[0]);
            SetTitle(strings.Upper(StringKeys.RenameTitle));
            var label = body.Q<Label>("tm-rename-label");
            label.enableRichText = false;
            label.text = strings.Get(StringKeys.UnitName);
            field = body.Q<TextField>(FieldName);
            field.maxLength = NameMaxLength;
            field.isDelayed = false;
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                evt.StopPropagation();
                Accept();
            }, TrickleDown.TrickleDown);
            var accept = body.Q<Button>(AcceptName);
            accept.text = strings.Upper(StringKeys.Accept);
            accept.clicked += Accept;
            var cancel = body.Q<Button>(CancelName);
            cancel.text = strings.Upper(StringKeys.Cancel);
            cancel.clicked += Close;
            Fill();
            field.schedule.Execute(() => field.Focus());
        }

        public override void Refresh(RenderFrame frame)
        {
        }

        public override void Closed()
        {
            asked.Remove(Entry.Target!);
        }

        /// <summary>Sends the trimmed name when it differs from the current one, then closes.</summary>
        public void Accept()
        {
            var name = (field.value ?? "").Trim();
            if (name.Length > NameMaxLength) name = name.Substring(0, NameMaxLength);
            if (name != current)
            {
                if (Target.Kind == InspectKind.Unit) commands.Submit(new RenameUnitCommand { UnitId = Target.Id, Name = name });
                else commands.Submit(new RenamePersonCommand { PersonId = Target.Id, Name = name });
            }
            Close();
        }

        void Fill()
        {
            if (Entry.Target != null && asked.TryGetValue(Entry.Target, out var request))
            {
                placeholder = request.Placeholder;
                current = request.Current ?? "";
            }
            field.SetValueWithoutNotify(current);
            field.textEdition.placeholder = placeholder;
            field.textEdition.hidePlaceholderOnFocus = false;
        }

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
