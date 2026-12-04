using System;
using System.Collections;
using NUnit.Framework;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TowerMagnate.Client.Tests.PlayMode
{
    /// <summary>
    /// CameraInput.PointerBlocked with the test mouse: the wheel and a new middle press stop while the
    /// pointer is over the UI, and a middle drag that began in the tower view keeps panning over it.
    /// </summary>
    public sealed class CameraInputPlayTests
    {
        const float Tolerance = 0.001f;

        readonly InputTestFixture input = new InputTestFixture();
        GameObject? holder;
        Func<bool>? previousBlocked;
        Mouse? mouse;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            previousBlocked = CameraInput.PointerBlocked;
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void TearDown()
        {
            CameraInput.PointerBlocked = previousBlocked;
            if (holder != null) Object.Destroy(holder);
            holder = null;
            input.TearDown();
        }

        TowerCamera Make()
        {
            holder = new GameObject("TestCamera");
            holder.AddComponent<Camera>();
            var cam = holder.AddComponent<TowerCamera>();
            holder.AddComponent<CameraInput>();
            // Away from the limits, so a scroll or a pan always moves the view.
            cam.CenterOn(187.5f, 200f);
            return cam;
        }

        [UnityTest]
        public IEnumerator PointerBlockedStopsWheelAndMiddlePress()
        {
            var cam = Make();
            var blocked = true;
            CameraInput.PointerBlocked = () => blocked;
            input.Set(mouse!.position, new Vector2(320f, 240f));
            yield return null;

            var before = cam.Center;
            input.Set(mouse.scroll, new Vector2(0f, 120f));
            yield return null;
            yield return null;
            Assert.AreEqual(before.Y, cam.Center.Y, Tolerance, "the wheel does nothing over the UI");

            input.Press(mouse.middleButton);
            yield return null;
            input.Set(mouse.position, new Vector2(220f, 140f));
            yield return null;
            yield return null;
            Assert.AreEqual(before.X, cam.Center.X, Tolerance, "a middle press over the UI starts no drag");
            Assert.AreEqual(before.Y, cam.Center.Y, Tolerance, "a middle press over the UI starts no drag");
            input.Release(mouse.middleButton);
            yield return null;

            blocked = false;
            input.Set(mouse.scroll, new Vector2(0f, 120f));
            yield return null;
            yield return null;
            Assert.Greater(cam.Center.Y, before.Y + Tolerance, "the wheel scrolls the view up off the UI");
        }

        [UnityTest]
        public IEnumerator MiddleDragStartedInTheViewKeepsGoingOverTheUi()
        {
            var cam = Make();
            var blocked = false;
            CameraInput.PointerBlocked = () => blocked;
            input.Set(mouse!.position, new Vector2(320f, 240f));
            yield return null;

            var before = cam.Center;
            input.Press(mouse.middleButton);
            yield return null;
            // The pointer goes over the UI while the button is held.
            blocked = true;
            input.Set(mouse.position, new Vector2(220f, 140f));
            yield return null;
            yield return null;
            Assert.Greater(cam.Center.X, before.X + Tolerance, "dragging left moves the view right");
            Assert.Greater(cam.Center.Y, before.Y + Tolerance, "dragging down moves the view up");
            input.Release(mouse.middleButton);
            yield return null;
        }
    }
}
