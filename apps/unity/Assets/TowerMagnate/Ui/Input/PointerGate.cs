using System;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Decides once a frame whether the pointer is over the UI: panel.Pick at the pointer's panel
    /// position, so elements with picking-mode Ignore (the layers, the ruler, the toast) let the
    /// pointer through and the opaque soil strip does not. It sets CameraInput.PointerBlocked: while
    /// the pointer is over the UI the wheel and a new middle press go to the UI. A drag that began in
    /// the tower view keeps going over the UI (DragStartedInWorld, which ToolInput sets for its drags;
    /// CameraInput keeps its own middle drag going).
    /// </summary>
    public sealed class PointerGate
    {
        readonly Func<VisualElement?> root;
        readonly Func<float> scale;
        readonly Func<int> height;
        readonly Func<bool> blocked;
        int frame = -1;
        bool overUi;
        bool hasPointer;
        Vector2 screen;
        Vector2 panelPosition;

        /// <param name="root">The document's root element; its panel is the one picked.</param>
        /// <param name="scale">Screen pixels per UI pixel.</param>
        /// <param name="height">The height in pixels of what the panel draws on (the screen or the target texture).</param>
        public PointerGate(Func<VisualElement?> root, Func<float> scale, Func<int> height)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            this.scale = scale ?? throw new ArgumentNullException(nameof(scale));
            this.height = height ?? throw new ArgumentNullException(nameof(height));
            blocked = () => OverUi && !DragStartedInWorld;
        }

        /// <summary>True when the pointer is over an element of the UI that takes the pointer.</summary>
        public bool OverUi
        {
            get
            {
                Update();
                return overUi;
            }
        }

        /// <summary>Set while a drag that began in the tower view is held; the pointer then still belongs to the view.</summary>
        public bool DragStartedInWorld { get; set; }

        /// <summary>True when a mouse is present.</summary>
        public bool HasPointer
        {
            get
            {
                Update();
                return hasPointer;
            }
        }

        /// <summary>The pointer in UI pixels from the top left of the panel.</summary>
        public Vector2 PanelPosition
        {
            get
            {
                Update();
                return panelPosition;
            }
        }

        /// <summary>The pointer in screen pixels, origin bottom left.</summary>
        public Vector2 ScreenPosition
        {
            get
            {
                Update();
                return screen;
            }
        }

        /// <summary>
        /// A shot's pointer: the world point (x, y) on the tower front under it, in place of the mouse. Null in play.
        /// </summary>
        public Vector2? ShotPoint { get; set; }

        /// <summary>A screen position (origin bottom left) used in place of the mouse, for tests that run without one.</summary>
        internal Vector2? ScreenOverride { get; set; }

        /// <summary>Installs the gate as CameraInput.PointerBlocked.</summary>
        public void Install() => CameraInput.PointerBlocked = blocked;

        /// <summary>Removes the gate from CameraInput, if it is still the one installed.</summary>
        public void Uninstall()
        {
            if (CameraInput.PointerBlocked == blocked) CameraInput.PointerBlocked = null;
        }

        void Update()
        {
            var now = Time.frameCount;
            if (now == frame) return;
            frame = now;
            overUi = false;
            var mouse = Mouse.current;
            hasPointer = mouse != null || ScreenOverride.HasValue;
            if (!hasPointer) return;
            screen = ScreenOverride ?? mouse!.position.ReadValue();
            var pixels = scale();
            if (pixels <= 0f) return;
            panelPosition = new Vector2(screen.x / pixels, (height() - screen.y) / pixels);
            var tree = root();
            var panel = tree?.panel;
            if (panel == null) return;
            var picked = panel.Pick(panelPosition);
            overUi = picked != null && picked != tree && picked != panel.visualTree;
        }
    }
}
