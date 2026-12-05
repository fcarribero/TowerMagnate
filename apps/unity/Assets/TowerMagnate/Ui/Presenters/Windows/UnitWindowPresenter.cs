using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The unit window (ui.md 6.2, the web's UnitWindow.tsx): 280 wide, the unit's custom name or
    /// "Tipo · Piso n" as the title with the pencil that opens the rename window, and UnitBody below.
    /// It reads the unit slot that WindowHost watches for its entry and builds the body again only
    /// when that slot's Version moved, so a steady frame writes nothing. A slot not built yet shows a
    /// blank body under the title of the layout's unit; a Gone slot keeps the last rows under
    /// "Ya no está en la torre." with the controls off. The fixed unit panel is this window, shown by
    /// FixedUnitPanel beside its unit instead of through WindowHost.
    /// </summary>
    public sealed class UnitWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 280f;
        public const string PencilName = "tm-unit-rename";

        readonly UnitServices services;
        readonly InspectTarget target;
        UnitBody body = null!;
        Button pencil = null!;
        int shownVersion = -1;
        SlotStatus shownStatus = SlotStatus.Empty;
        int shownLayoutVersion = -1;
        string? customName;
        string placeholder = "";

        public UnitWindowPresenter(WindowEntry entry, UnitServices services) : base(entry)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            if (entry.Target == null) throw new ArgumentException("A unit window needs its unit id", nameof(entry));
            UnitId = entry.Target;
            target = InspectTarget.Unit(UnitId);
        }

        public override float Width => WindowWidth;

        public string UnitId { get; }

        /// <summary>The rows and controls under the title bar.</summary>
        public UnitBody UnitBody => body;

        /// <summary>The status of the slot last shown: Empty until the first build.</summary>
        public SlotStatus Status => shownStatus;

        /// <summary>The rename pencil in the title bar.</summary>
        public Button Pencil => pencil;

        protected override void Build(VisualElement root)
        {
            body = new UnitBody(root, services) { UnitId = UnitId };
            // UnitWindow.tsx and PersonWindow.tsx title the pencil "Cambiar nombre".
            pencil = new Button { name = PencilName, tooltip = services.Strings.Get(StringKeys.UnitRename) };
            pencil.AddToClassList("tm-window__title-action");
            pencil.Add(new ObraIcon { Icon = "pencil" });
            pencil.clicked += OpenRename;
            pencil.style.display = DisplayStyle.None;
            // Right after the title, before the close button.
            TitleBar.Insert(TitleBar.IndexOf(CloseButton), pencil);
            SetTitle("");
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            body.RefreshPortraits();
            var inspections = frame.Ui.Inspections;
            if (inspections.TryFind(target, out InspectionSlot<UnitInspection> slot))
            {
                if (slot.Version == shownVersion && slot.Status == shownStatus) return;
                shownVersion = slot.Version;
                if (slot.Status == SlotStatus.Live) ShowLive(slot.View, frame);
                else if (slot.Status == SlotStatus.Gone) ShowGone();
                shownStatus = slot.Status;
                return;
            }
            // Not built yet: a blank body under the layout's title, never "gone".
            if (shownStatus != SlotStatus.Empty || frame.LayoutVersion == shownLayoutVersion) return;
            shownLayoutVersion = frame.LayoutVersion;
            ShowBlank(frame);
        }

        public override void Closed()
        {
            body.CloseAsking();
            services.Tooltip.Hide();
        }

        void ShowLive(UnitInspection view, RenderFrame frame)
        {
            body.Show(view, frame.Money);
            customName = view.Name;
            placeholder = UnitWindowModel.TypeName(services.Strings, view.Type);
            var rows = body.Rows!;
            SetTitle(rows.Title, rows.Subtitle);
            pencil.style.display = DisplayStyle.Flex;
        }

        void ShowGone()
        {
            body.ShowGone();
            pencil.style.display = DisplayStyle.None;
            if (body.Rows == null) SetTitle(Title);
        }

        void ShowBlank(RenderFrame frame)
        {
            body.ShowNothing();
            pencil.style.display = DisplayStyle.None;
            var layout = frame.Layout;
            if (layout == null) return;
            foreach (var unit in layout.Units)
            {
                if (unit.Id != UnitId) continue;
                SetTitle(UnitWindowModel.UnitTitle(services.Strings, null, unit.Type, unit.Level));
                return;
            }
            foreach (var site in layout.Sites)
            {
                if (site.Id != UnitId) continue;
                SetTitle(UnitWindowModel.UnitTitle(services.Strings, null, site.Type, site.Level));
                return;
            }
        }

        void OpenRename()
        {
            if (body.Gone || body.Rows == null) return;
            services.Rename(target, placeholder, customName);
        }
    }
}
