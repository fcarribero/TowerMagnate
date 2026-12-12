using System;
using TowerMagnate.Client.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// Camera bindings, as cameraInput.ts in the web client: middle-button drag pans, the wheel scrolls
    /// (Shift for sideways), arrows and WASD step a floor or 8 columns, Ctrl+wheel and + / - zoom.
    /// Left and right click do nothing.
    /// </summary>
    [RequireComponent(typeof(TowerCamera))]
    public sealed class CameraInput : MonoBehaviour
    {
        /// <summary>Screen pixels one wheel notch scrolls.</summary>
        public const float WheelNotchPixels = 300f;
        const float WheelZoomThreshold = 100f;
        const float WheelNotchDelta = 120f;
        const float KeyRepeatDelay = 0.3f;
        const float KeyRepeatInterval = 0.1f;
        const int KeyScrollColumns = 8;

        /// <summary>Set by tools that take the keyboard (the dev console). While it returns true the keys are ignored.</summary>
        public static Func<bool>? KeysBlocked;

        /// <summary>
        /// Set by the UI. While it returns true the pointer is over the UI: the wheel does nothing and a
        /// middle press starts no drag. A middle drag already under way keeps going.
        /// </summary>
        public static Func<bool>? PointerBlocked;

        /// <summary>Degrees the dev orbit turns per screen pixel of middle drag.</summary>
        const float OrbitDegreesPerPixel = 0.25f;

        /// <summary>
        /// Set by the dev tools. While it returns true a middle drag turns the camera around the middle of
        /// the view (TowerCamera.Orbit) instead of panning.
        /// </summary>
        public static Func<bool>? OrbitMode;

        TowerCamera? tower;
        bool orbiting;
        Vector2 orbitFrom;
        bool dragging;
        Vec2 dragAnchor;
        float zoomDelta;
        Key heldKey;
        float heldTime;
        float nextRepeat;

        void Awake() => tower = GetComponent<TowerCamera>();

        void Update()
        {
            var cam = tower;
            if (cam == null) return;
            var mouse = Mouse.current;
            if (mouse != null) HandleMouse(cam, mouse);
            var keyboard = Keyboard.current;
            if (keyboard != null && KeysBlocked?.Invoke() != true) HandleKeys(cam, keyboard);
            else heldKey = Key.None;
        }

        void HandleMouse(TowerCamera cam, Mouse mouse)
        {
            var pointer = mouse.position.ReadValue();
            // A press over the UI starts no drag; a drag that began in the view keeps going over the UI.
            if (mouse.middleButton.wasPressedThisFrame && PointerBlocked?.Invoke() != true)
            {
                if (OrbitMode?.Invoke() == true)
                {
                    orbiting = true;
                    orbitFrom = pointer;
                }
                else
                {
                    dragging = true;
                    dragAnchor = cam.ScreenToFront(pointer);
                }
            }
            if (!mouse.middleButton.isPressed)
            {
                dragging = false;
                orbiting = false;
            }
            if (orbiting)
            {
                var delta = pointer - orbitFrom;
                orbitFrom = pointer;
                // Dragging right swings the camera to the right of the tower, dragging up lifts it.
                cam.Orbit(-delta.x * OrbitDegreesPerPixel, delta.y * OrbitDegreesPerPixel);
            }
            if (dragging)
            {
                // The world point grabbed on z = 0 stays under the pointer.
                var now = cam.ScreenToFront(pointer);
                cam.MoveBy(dragAnchor.X - now.X, dragAnchor.Y - now.Y);
            }

            var scroll = mouse.scroll.ReadValue();
            var perNotch = NotchDelta();
            var notches = scroll.y / perNotch;
            var sideways = scroll.x / perNotch;
            if (notches == 0f && sideways == 0f) return;
            if (PointerBlocked?.Invoke() == true) return;
            var keyboard = Keyboard.current;
            var ctrl = keyboard != null && keyboard.ctrlKey.isPressed;
            var shift = keyboard != null && keyboard.shiftKey.isPressed;
            if (ctrl)
            {
                zoomDelta += notches * WheelZoomThreshold;
                if (Mathf.Abs(zoomDelta) < WheelZoomThreshold) return;
                var direction = zoomDelta > 0f ? 1 : -1;
                zoomDelta = 0f;
                cam.StepZoom(direction, pointer);
                return;
            }
            var move = WheelMove(notches, sideways, shift, cam.UnitsPerPixel);
            cam.MoveBy(move.X, move.Y);
        }

        /// <summary>
        /// The scroll value of one wheel notch: 1 when the Input System makes scrolling uniform across
        /// platforms (its default), 120 when it keeps the platform's own range.
        /// </summary>
        static float NotchDelta() =>
            InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms ? 1f : WheelNotchDelta;

        /// <summary>
        /// World units the view moves for wheel notches (positive y is wheel up). Shift turns the vertical wheel
        /// into sideways scrolling, and wheel down then moves the view right, as in the web.
        /// </summary>
        public static Vec2 WheelMove(float notches, float sidewaysNotches, bool shift, float unitsPerPixel)
        {
            var vertical = shift ? 0f : notches;
            var horizontal = shift ? -notches : sidewaysNotches;
            return new Vec2(horizontal * WheelNotchPixels * unitsPerPixel, vertical * WheelNotchPixels * unitsPerPixel);
        }

        void HandleKeys(TowerCamera cam, Keyboard keyboard)
        {
            if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame) cam.StepZoom(1, null);
            if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame) cam.StepZoom(-1, null);

            var key = HeldScrollKey(keyboard);
            if (key == Key.None)
            {
                heldKey = Key.None;
                return;
            }
            if (key != heldKey || keyboard[key].wasPressedThisFrame)
            {
                heldKey = key;
                heldTime = 0f;
                nextRepeat = KeyRepeatDelay;
                Step(cam, key);
                return;
            }
            heldTime += Time.unscaledDeltaTime;
            while (heldTime >= nextRepeat)
            {
                Step(cam, key);
                nextRepeat += KeyRepeatInterval;
            }
        }

        static Key HeldScrollKey(Keyboard k)
        {
            if (k.leftArrowKey.isPressed) return Key.LeftArrow;
            if (k.rightArrowKey.isPressed) return Key.RightArrow;
            if (k.upArrowKey.isPressed) return Key.UpArrow;
            if (k.downArrowKey.isPressed) return Key.DownArrow;
            if (k.aKey.isPressed) return Key.A;
            if (k.dKey.isPressed) return Key.D;
            if (k.wKey.isPressed) return Key.W;
            if (k.sKey.isPressed) return Key.S;
            return Key.None;
        }

        static void Step(TowerCamera cam, Key key)
        {
            switch (key)
            {
                case Key.LeftArrow:
                case Key.A:
                    cam.MoveBy(-KeyScrollColumns, 0f);
                    break;
                case Key.RightArrow:
                case Key.D:
                    cam.MoveBy(KeyScrollColumns, 0f);
                    break;
                case Key.UpArrow:
                case Key.W:
                    cam.MoveBy(0f, WorldMap.FloorHeight);
                    break;
                case Key.DownArrow:
                case Key.S:
                    cam.MoveBy(0f, -WorldMap.FloorHeight);
                    break;
            }
        }
    }
}
