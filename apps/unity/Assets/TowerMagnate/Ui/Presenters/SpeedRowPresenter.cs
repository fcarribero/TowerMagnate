using System;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The speed row under the date block (the web's SpeedControls, SkipAheadButton, useGameSpeed,
    /// useSkipAhead and useAutoPause): Pausa, 1x, 2x, 5x, 10x and 20x, and the skip-ahead button
    /// with its list. The active button is the speed the host runs at, or the one this row just
    /// asked for until the host took it. Space pauses and resumes at the speed picked last.
    /// A skip runs at x20 and goes back to that speed; picking a speed or pausing ends it. The
    /// automatic pause and the end of a skip listen to the host's events. Each frame writes only
    /// what changed, so a steady frame allocates nothing.
    /// </summary>
    public sealed class SpeedRowPresenter
    {
        public const string UssClassName = "tm-speed";
        public const string ItemUssClassName = "tm-speed__item";
        public const string FirstItemUssClassName = "tm-speed__item--first";
        public const string ButtonUssClassName = "tm-speed__button";
        public const string ActiveUssClassName = "tm-speed__button--active";
        public const string TextUssClassName = "tm-speed__text";
        public const string SkipUssClassName = "tm-speed__skip";
        public const string ListUssClassName = "tm-speed__list";
        public const string ListClosedUssClassName = "tm-speed__list--closed";
        public const string ListFaceUssClassName = "tm-speed__list-face";
        public const string ListItemUssClassName = "tm-speed__list-item";

        const string ShadowToken = "--shadow-control";

        static readonly SkipTarget[] Targets = { SkipTarget.Tomorrow7, SkipTarget.NextMonday, SkipTarget.NextEvent };
        static readonly string[] TargetKeys = { StringKeys.SkipMorning, StringKeys.SkipMonday, StringKeys.SkipEvent };

        readonly StringTable strings;
        readonly Func<SimHost?> host;
        readonly Func<RenderFrame?> frame;
        readonly Action<int>? picked;
        readonly VisualElement[] faces = new VisualElement[GameSpeeds.Fastest + 1];
        readonly VisualElement skipFace;
        readonly Shadowed list;

        int remembered;
        int? pending;
        int shownSpeed = -1;
        bool? skipLit;
        bool? skipRunning;
        bool enabled = true;
        bool listOpen;
        int epoch = -1;

        /// <param name="host">The host, or null before it exists.</param>
        /// <param name="frame">The newest frame, or null.</param>
        /// <param name="remembered">The speed (1 to 5) Space resumes at and a skip goes back to, at start.</param>
        /// <param name="picked">Called with the speed each time the player picks one (to save it).</param>
        public SpeedRowPresenter(StringTable strings, Func<SimHost?> host, Func<RenderFrame?> frame, int remembered, Action<int>? picked)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.picked = picked;
            this.remembered = Math.Max(GameSpeeds.Slowest, Math.Min(GameSpeeds.Fastest, remembered));

            Root = new VisualElement { name = "tm-speed", pickingMode = PickingMode.Ignore };
            Root.AddToClassList(UssClassName);

            for (var speed = GameSpeeds.Paused; speed <= GameSpeeds.Fastest; speed++)
            {
                var face = new VisualElement { name = "tm-speed-" + speed.ToString(CultureInfo.InvariantCulture) };
                face.AddToClassList(ButtonUssClassName);
                if (speed == GameSpeeds.Paused)
                {
                    face.Add(new ObraIcon { Icon = "pause" });
                    // SpeedControls.tsx: the name and the key.
                    face.tooltip = strings.Get(StringKeys.SpeedPause) + " (Espacio)";
                    face.AddManipulator(new Clickable(TogglePause));
                }
                else
                {
                    // The multiplier and its sign, as the web draws them ("5x").
                    var text = GameSpeeds.Multipliers[speed].ToString(CultureInfo.InvariantCulture) + "x";
                    var label = new Label(text) { pickingMode = PickingMode.Ignore };
                    label.AddToClassList(TextUssClassName);
                    face.Add(label);
                    face.tooltip = text + " (" + speed.ToString(CultureInfo.InvariantCulture) + ")";
                    var value = speed;
                    face.AddManipulator(new Clickable(() => Pick(value)));
                }
                faces[speed] = face;
                Root.Add(Wrap(face, speed == GameSpeeds.Paused));
            }

            var skip = new VisualElement { name = "tm-speed-skip", pickingMode = PickingMode.Ignore };
            skip.AddToClassList(ItemUssClassName);
            skip.AddToClassList(SkipUssClassName);
            skipFace = new VisualElement { name = "tm-speed-skip-button" };
            skipFace.AddToClassList(ButtonUssClassName);
            skipFace.Add(new ObraIcon { Icon = "skip" });
            skipFace.tooltip = strings.Get(StringKeys.SkipTitle);
            skipFace.AddManipulator(new Clickable(OnSkipButton));
            var skipBlock = new Shadowed { ShadowToken = ShadowToken, name = "tm-speed-skip-block" };
            skipBlock.Add(skipFace);
            skip.Add(skipBlock);

            list = new Shadowed { ShadowToken = ShadowToken, name = "tm-speed-list" };
            list.AddToClassList(ListUssClassName);
            list.AddToClassList(ListClosedUssClassName);
            list.Face.AddToClassList(ListFaceUssClassName);
            for (var index = 0; index < Targets.Length; index++)
            {
                var item = new Label(strings.Get(TargetKeys[index])) { name = "tm-speed-list-" + Targets[index] };
                item.AddToClassList(ListItemUssClassName);
                var target = Targets[index];
                item.AddManipulator(new Clickable(() =>
                {
                    CloseList();
                    StartSkip(target);
                }));
                list.Add(item);
            }
            skip.Add(list);
            Root.Add(skip);
        }

        /// <summary>The row; TopBarPresenter puts it under the date block.</summary>
        public VisualElement Root { get; }

        public SkipAhead Skip { get; } = new SkipAhead();

        public AutoPause AutoPause { get; } = new AutoPause();

        /// <summary>The speed (1 to 5) Space resumes at and a skip goes back to.</summary>
        public int Remembered => remembered;

        /// <summary>True while the skip list shows.</summary>
        public bool ListOpen => listOpen;

        /// <summary>The list under the skip button (tests).</summary>
        internal VisualElement List => list;

        /// <summary>The face of the button of a speed, 0 for Pausa (tests).</summary>
        internal VisualElement Button(int speed) => faces[speed];

        internal VisualElement SkipButton => skipFace;

        /// <summary>False while the host is frozen or the start flow runs: the buttons and keys do nothing.</summary>
        public bool Enabled
        {
            set
            {
                if (value == enabled) return;
                enabled = value;
                Root.SetEnabled(value);
                if (!value) CloseList();
            }
        }

        /// <summary>The speed the row shows: the one it asked for until the host took it, else the host's.</summary>
        public int Current => pending ?? host()?.Speed ?? GameSpeeds.Paused;

        /// <summary>Picks a speed (1 to 5): it stays, ends a skip and is remembered.</summary>
        public void Pick(int speed)
        {
            if (!enabled || speed < GameSpeeds.Slowest || speed > GameSpeeds.Fastest) return;
            if (!Send(speed)) return;
            Skip.Cancel();
            remembered = speed;
            picked?.Invoke(speed);
        }

        /// <summary>Space and the Pausa button: pauses, or resumes at the speed picked last. Pausing ends a skip.</summary>
        public void TogglePause()
        {
            if (!enabled) return;
            var current = Current;
            if (current == GameSpeeds.Paused)
            {
                Send(remembered);
                return;
            }
            if (!Send(GameSpeeds.Paused)) return;
            if (Skip.Running)
            {
                // The old speed goes back under the pause, as on the web.
                remembered = Skip.Previous;
                Skip.Cancel();
            }
            else
            {
                remembered = current;
            }
        }

        /// <summary>Runs the game at x20 to the target; it goes back to the speed picked last when it ends.</summary>
        public void StartSkip(SkipTarget target)
        {
            var latest = frame();
            if (!enabled || latest == null || latest.Phase != HostPhase.Running) return;
            Skip.Start(target, latest.Step, remembered);
            Send(SkipAhead.SkipSpeed);
        }

        /// <summary>Ends a running skip and goes back to the speed it started from (the lit skip button).</summary>
        public void CancelSkip()
        {
            if (!Skip.Running) return;
            var previous = Skip.Previous;
            Skip.Cancel();
            remembered = previous;
            Send(previous);
        }

        public void OpenList()
        {
            if (!enabled || Skip.Running) return;
            SetListOpen(true);
        }

        public void CloseList() => SetListOpen(false);

        /// <summary>
        /// SimHost.EventRaised: the automatic pause, and the end of a skip. Events of a tower older
        /// than the one on screen are dropped.
        /// </summary>
        public void OnEvent(EngineEvent engineEvent, int towerEpoch)
        {
            if (towerEpoch < epoch) return;
            var current = Current;
            var pause = AutoPause.ShouldPause(engineEvent, current);
            var back = Skip.OnEvent(engineEvent);
            if (back.HasValue) remembered = back.Value;
            else if (pause) remembered = current;
            if (pause) Send(GameSpeeds.Paused);
            else if (back.HasValue) Send(back.Value);
        }

        /// <summary>Once a frame: the end step of a skip, the active button, the skip button and a press outside the list.</summary>
        public void Refresh(RenderFrame latest)
        {
            var current = host();
            if (pending.HasValue && (current == null || current.Speed == pending.Value || current.Frozen)) pending = null;

            if (latest.Phase == HostPhase.Running)
            {
                if (latest.TowerEpoch != epoch)
                {
                    // A skip does not carry over to another tower.
                    if (epoch >= 0) CancelSkip();
                    epoch = latest.TowerEpoch;
                }
                var back = Skip.Tick(latest.Step);
                if (back.HasValue)
                {
                    remembered = back.Value;
                    Send(back.Value);
                }
            }

            var speed = Current;
            if (speed != shownSpeed)
            {
                if (shownSpeed >= 0 && shownSpeed < faces.Length) faces[shownSpeed].RemoveFromClassList(ActiveUssClassName);
                shownSpeed = speed;
                if (speed >= 0 && speed < faces.Length) faces[speed].AddToClassList(ActiveUssClassName);
            }
            var lit = Skip.Running || listOpen;
            if (lit != skipLit)
            {
                skipLit = lit;
                skipFace.EnableInClassList(ActiveUssClassName, lit);
            }
            if (Skip.Running != skipRunning)
            {
                // SkipAheadButton.tsx: while a skip runs, the cancel text and the target.
                skipRunning = Skip.Running;
                skipFace.tooltip = Skip.Running
                    ? strings.Get(StringKeys.SkipCancel) + ": " + strings.Get(TargetKeys[Array.IndexOf(Targets, Skip.Target)])
                    : strings.Get(StringKeys.SkipTitle);
            }
            CloseListOnPressOutside();
        }

        void OnSkipButton()
        {
            if (Skip.Running) CancelSkip();
            else SetListOpen(!listOpen);
        }

        bool Send(int speed)
        {
            var current = host();
            if (!enabled || current == null || current.Frozen) return false;
            current.SetSpeed(speed);
            pending = speed;
            return true;
        }

        void SetListOpen(bool open)
        {
            if (open == listOpen) return;
            listOpen = open;
            list.EnableInClassList(ListClosedUssClassName, !open);
        }

        /// <summary>The web closes the list on a pointer press outside it and its button.</summary>
        void CloseListOnPressOutside()
        {
            if (!listOpen) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            var panel = Root.panel;
            if (panel == null) return;
            var position = pointer.position.ReadValue();
            // Input System positions start at the bottom left of the screen; panel positions at the top left.
            var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(position.x, Screen.height - position.y));
            if (list.worldBound.Contains(point) || skipFace.worldBound.Contains(point)) return;
            SetListOpen(false);
        }

        static Shadowed Wrap(VisualElement face, bool first)
        {
            var block = new Shadowed { ShadowToken = ShadowToken, name = face.name + "-block" };
            block.AddToClassList(ItemUssClassName);
            if (first) block.AddToClassList(FirstItemUssClassName);
            block.Add(face);
            return block;
        }
    }
}
