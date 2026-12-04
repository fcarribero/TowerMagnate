using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>What the start layer shows over the game.</summary>
    public enum StartScreen
    {
        /// <summary>Nothing: the game plays.</summary>
        None,
        Connecting,
        Login,
        Register,
        Loading,
        Stale,
        CannotPlay,
        Failed,
    }

    /// <summary>
    /// The start screens, one per row of the spec's "Login, account and start" table, from
    /// TowerBootstrap.State: "Conectando..." over the night backdrop; the login or register window
    /// (also after a closed session, with auth.sessionClosed above the form and the speed at 0);
    /// "Cargando la torre…" over the scene; and the blockers of a stale tower (Jugar acá, Salir del
    /// juego), a start that gave nothing to play (the reason, the server's code, Reintentar, Cerrar
    /// sesión, Salir del juego) and a failed tower (Reintentar, Salir del juego). The bootstrap's
    /// notices become information dialogs (no connection, a kept conflict copy, a newer server
    /// save, a new tower that could not start); they show again if a new tower's reset closed them
    /// before the player read them. The Menú's "Empezar una torre nueva" (two confirms) and
    /// "Cerrar sesión" ("Guardando..." while it runs) rows live here too. Every account action goes
    /// through the bootstrap's AccountFlow.
    /// </summary>
    public sealed class StartScreenPresenter
    {
        public const string UssClassName = "tm-start-screen";
        public const string HiddenUssClassName = "tm-start-screen--hidden";
        public const string PartHiddenUssClassName = "tm-start-part--hidden";
        public const string ScrimUssClassName = "tm-start-blocker--scrim";
        public const string LogoutRowId = "logout";
        public const string NewTowerRowId = "newTower";
        /// <summary>The Menú group of the account rows: after every other row, below a rule.</summary>
        public const int AccountRowGroup = 100;

        public const string NewTowerDialogId = "newTower";
        public const string NewTowerSureDialogId = "newTowerSure";
        public const string NewTowerFailedDialogId = "newTowerFailed";
        public const string OfflineDialogId = "offline";
        public const string ConflictKeptDialogId = "conflictKept";
        public const string ServerWonDialogId = "serverWon";

        /// <summary>The screen ids of the shot driver that this presenter shows.</summary>
        public static readonly string[] ShotScreens = { "login", "register", "connecting", "loading", "stale", "cannotPlay", "failed" };

        /// <summary>The dialog ids of the shot driver that this presenter shows.</summary>
        public static readonly string[] ShotDialogs = { NewTowerDialogId, NewTowerSureDialogId, NewTowerFailedDialogId, OfflineDialogId, ConflictKeptDialogId, ServerWonDialogId };

        const string ShadowToken = "--shadow-dialog";

        readonly StringTable strings;
        readonly DialogHost dialogs;
        readonly MenuPresenter menu;
        readonly TowerBootstrap bootstrap;
        readonly VisualElement root;
        readonly Shadowed box;
        readonly Label boxText;
        readonly VisualElement blocker;
        readonly VisualElement buttonRow;
        readonly List<Button> buttons = new List<Button>();
        /// <summary>The information dialogs of the notices the player has not closed yet.</summary>
        readonly List<DialogSpec> notices = new List<DialogSpec>();
        ClientState? forced;
        ClientState? shownState;
        StartScreen shown = StartScreen.None;
        bool backdropShown;
        bool accountRunning;
        bool loggingOut;
        /// <summary>The speed a closed session paused, given back when a tower plays again; 0 for none.</summary>
        int pausedSpeed;

        public StartScreenPresenter(VisualElement layer, StringTable strings, DialogHost dialogs, MenuPresenter menu, TowerBootstrap bootstrap)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            this.menu = menu ?? throw new ArgumentNullException(nameof(menu));
            this.bootstrap = bootstrap ?? throw new ArgumentNullException(nameof(bootstrap));

            // The root lets the pointer through: a tower loading during play shows its box over a
            // scene that still takes clicks. The backdrop and the blocker catch the pointer themselves.
            root = new VisualElement { name = "tm-start-screen", pickingMode = PickingMode.Ignore };
            root.AddToClassList(UssClassName);
            root.AddToClassList(HiddenUssClassName);
            Backdrop = new NightBackdrop { name = "tm-night-backdrop" };
            root.Add(Backdrop);

            box = new Shadowed { ShadowToken = ShadowToken, name = "tm-start-box", pickingMode = PickingMode.Ignore };
            box.Face.AddToClassList("tm-start-box__face");
            boxText = new Label { name = "tm-start-box-text", pickingMode = PickingMode.Ignore };
            boxText.AddToClassList("tm-start-box__text");
            box.Add(boxText);
            root.Add(box);

            Auth = new AuthPresenter(strings, () => bootstrap.Account);
            Auth.ModeChanged += OnModeChanged;
            root.Add(Auth.Root);

            blocker = new VisualElement { name = "tm-start-blocker" };
            blocker.AddToClassList("tm-start-blocker");
            var dialog = new Shadowed { ShadowToken = ShadowToken, name = "tm-start-dialog" };
            dialog.Face.AddToClassList("tm-start-dialog__face");
            var stripe = new StripeFill { StripeWidth = StripeFill.HazardWidth, name = "tm-start-dialog-stripe" };
            stripe.AddToClassList("tm-stripe--hazard");
            stripe.AddToClassList("tm-start-dialog__stripe");
            dialog.Add(stripe);
            BlockerText = new Label { name = "tm-start-dialog-text", pickingMode = PickingMode.Ignore };
            BlockerText.AddToClassList("tm-start-dialog__text");
            dialog.Add(BlockerText);
            CodeText = new Label { name = "tm-start-dialog-code", pickingMode = PickingMode.Ignore };
            CodeText.AddToClassList("tm-start-dialog__code");
            dialog.Add(CodeText);
            buttonRow = new VisualElement { name = "tm-start-dialog-buttons" };
            buttonRow.AddToClassList("tm-dialog__buttons");
            buttonRow.AddToClassList("tm-start-dialog__buttons");
            dialog.Add(buttonRow);
            blocker.Add(dialog);
            root.Add(blocker);
            layer.Add(root);
            Hide(box);
            Hide(Auth.Root);
            Hide(blocker);

            bootstrap.Notice += OnNotice;
            menu.AddRow(NewTowerRowId, strings.Get(StringKeys.NewTower), AskNewTower, AccountRowGroup);
            menu.AddRow(LogoutRowId, strings.Get(StringKeys.Logout), Logout, AccountRowGroup);
        }

        /// <summary>The screen on the start layer now.</summary>
        public StartScreen Shown => shown;

        /// <summary>True while a start screen covers the game: no speed, tools or shortcuts.</summary>
        public bool Covering => shown != StartScreen.None;

        /// <summary>The login and register windows.</summary>
        public AuthPresenter Auth { get; }

        /// <summary>The night skyline behind the login, the connection box and a start with nothing to play.</summary>
        public NightBackdrop Backdrop { get; }

        /// <summary>The blocker's text: the reason it shows.</summary>
        public Label BlockerText { get; }

        /// <summary>The server's code under a start that gave nothing to play.</summary>
        public Label CodeText { get; }

        /// <summary>The blocker's buttons, left to right.</summary>
        public IReadOnlyList<Button> BlockerButtons => buttons;

        /// <summary>The text of the connection box.</summary>
        internal Label BoxText => boxText;

        /// <summary>Shows a state instead of the bootstrap's (tests and shots); null follows the bootstrap again.</summary>
        internal void Force(ClientState? state)
        {
            forced = state;
            Refresh();
        }

        /// <summary>A shot's screen: the state it stands for, and for the register forms their mode (and the errors).</summary>
        internal void ShowForShot(string id)
        {
            switch (id)
            {
                case "login":
                    Force(ClientState.Of(ClientPhase.NeedsLogin));
                    Auth.SetMode(AuthMode.Login);
                    break;
                case "register":
                    Force(ClientState.Of(ClientPhase.NeedsLogin));
                    Auth.SetMode(AuthMode.Register);
                    break;
                case "connecting":
                    Force(ClientState.Of(ClientPhase.Connecting));
                    break;
                case "loading":
                    Force(ClientState.Of(ClientPhase.Loading));
                    break;
                case "stale":
                    Force(ClientState.Of(ClientPhase.Stale));
                    break;
                case "cannotPlay":
                    Force(ClientState.CannotPlay(CannotPlayReason.DownloadFailed, ApiStatus.ServerError));
                    break;
                case "failed":
                    Force(ClientState.Of(ClientPhase.Failed));
                    break;
                default:
                    throw new ArgumentException("no start screen " + id, nameof(id));
            }
        }

        /// <summary>
        /// The shot's <c>open: ["registerErrors"]</c> after <c>screen: "register"</c>: fills the form
        /// with a username too short, a password too short and a repeat that does not match, and submits it.
        /// </summary>
        internal void FillRegisterErrorsForShot()
        {
            if (Auth.Mode != AuthMode.Register) throw new ArgumentException("ui.open registerErrors needs ui.screen register");
            Auth.FillAndSubmit("yo", "corta", "otra");
        }

        /// <summary>
        /// The shot's <c>open: ["sessionClosed"]</c> after <c>screen: "login"</c>: the login form with the
        /// notice a closed session puts above it (auth.sessionClosed), as the SessionLost state shows it.
        /// </summary>
        internal void ShowSessionClosedForShot()
        {
            if (Auth.Mode != AuthMode.Login) throw new ArgumentException("ui.open sessionClosed needs ui.screen login");
            Auth.SetNotice(StringKeys.AuthSessionClosed);
        }

        /// <summary>A shot's dialog: the two new-tower confirms, or a notice with a sample path.</summary>
        internal void ShowDialogForShot(string id)
        {
            var path = Path.Combine(Application.persistentDataPath, "towers", "42", "conflict-20261204-153000.tmsave");
            switch (id)
            {
                case NewTowerDialogId:
                    AskNewTower();
                    break;
                case NewTowerSureDialogId:
                    AskNewTowerSure();
                    break;
                case NewTowerFailedDialogId:
                    OnNotice(new ClientNotice(ClientNoticeKind.NewTowerFailed));
                    break;
                case OfflineDialogId:
                    OnNotice(new ClientNotice(ClientNoticeKind.Offline));
                    break;
                case ConflictKeptDialogId:
                    OnNotice(new ClientNotice(ClientNoticeKind.ConflictKept, path));
                    break;
                case ServerWonDialogId:
                    OnNotice(new ClientNotice(ClientNoticeKind.ServerWon, path));
                    break;
                default:
                    throw new ArgumentException("no start dialog " + id, nameof(id));
            }
        }

        /// <summary>Between shots: the bootstrap's state again, an empty login form, no start dialog.</summary>
        internal void ResetForShot()
        {
            notices.Clear();
            foreach (var id in ShotDialogs) dialogs.Close(id);
            forced = null;
            Auth.Reset();
            Refresh();
        }

        /// <summary>
        /// Follows the state once a frame (UiRoot.LateUpdate, after the new-tower reset): a new state
        /// rebuilds the screen, the account rows follow a running account call, and a notice dialog
        /// a reset closed shows again. Allocates nothing while nothing changes.
        /// </summary>
        public void Refresh()
        {
            var state = forced ?? bootstrap.State;
            if (!ReferenceEquals(state, shownState)) Apply(state, forced != null);
            var running = AccountRunning();
            if (running != accountRunning)
            {
                accountRunning = running;
                menu.SetRowEnabled(NewTowerRowId, !running);
                menu.SetRowEnabled(LogoutRowId, !running);
                foreach (var button in buttons) button.SetEnabled(!running);
            }
            for (var index = 0; index < notices.Count; index++)
            {
                if (!dialogs.IsOpen(notices[index].Id)) dialogs.Show(notices[index]);
            }
        }

        bool AccountRunning()
        {
            try
            {
                return bootstrap.Account.Running;
            }
            catch (InvalidOperationException)
            {
                // Before the bootstrap's Start made the account flow.
                return false;
            }
        }

        void Apply(ClientState state, bool isForced)
        {
            var previous = shownState;
            shownState = state;
            var phase = state.Phase;
            if (!isForced) Follow(previous?.Phase, phase);
            var hadBackdrop = backdropShown;
            shown = ScreenOf(state);
            var backdrop = shown == StartScreen.Connecting || shown == StartScreen.Login || shown == StartScreen.Register || shown == StartScreen.CannotPlay
                // A tower loading right after the login keeps the backdrop until it plays; one loaded during play shows over the scene.
                || (shown == StartScreen.Loading && hadBackdrop);
            backdropShown = backdrop;
            root.EnableInClassList(HiddenUssClassName, shown == StartScreen.None);
            SetShown(Backdrop, backdrop);
            SetShown(box, shown == StartScreen.Connecting || shown == StartScreen.Loading);
            var form = shown == StartScreen.Login || shown == StartScreen.Register;
            SetShown(Auth.Root, form);
            if (!form) Auth.ClearPasswords();
            var blocked = shown == StartScreen.Stale || shown == StartScreen.CannotPlay || shown == StartScreen.Failed;
            SetShown(blocker, blocked);
            blocker.EnableInClassList(ScrimUssClassName, blocked && !backdrop);
            if (shown == StartScreen.Connecting) boxText.text = strings.Upper(StringKeys.Connecting);
            else if (shown == StartScreen.Loading) boxText.text = strings.Upper(StringKeys.Loading);
            if (blocked) BuildBlocker(state);
            if (shown != StartScreen.None) menu.Close();
        }

        /// <summary>
        /// What a real change of state does beyond the screen: a closed session pauses the tower
        /// and asks for the login again with its notice; a logout starts from an empty form; a
        /// tower that plays after a closed session gets its speed back.
        /// </summary>
        void Follow(ClientPhase? previous, ClientPhase phase)
        {
            if (phase == ClientPhase.SessionLost && previous != ClientPhase.SessionLost)
            {
                if (bootstrap.Frame != null)
                {
                    var host = bootstrap.Host;
                    if (host.Speed > 0) pausedSpeed = host.Speed;
                    host.SetSpeed(0);
                }
                Auth.Reset();
                Auth.SetNotice(StringKeys.AuthSessionClosed);
            }
            else if (phase == ClientPhase.NeedsLogin && previous != ClientPhase.NeedsLogin)
            {
                Auth.Reset();
            }
            else if ((phase == ClientPhase.Playing || phase == ClientPhase.Offline) && pausedSpeed > 0)
            {
                var host = bootstrap.Host;
                if (host.Speed == 0) host.SetSpeed(pausedSpeed);
                pausedSpeed = 0;
            }
        }

        StartScreen ScreenOf(ClientState state)
        {
            switch (state.Phase)
            {
                case ClientPhase.Connecting:
                    return StartScreen.Connecting;
                case ClientPhase.NeedsLogin:
                case ClientPhase.SessionLost:
                    return Auth.Mode == AuthMode.Login ? StartScreen.Login : StartScreen.Register;
                case ClientPhase.Loading:
                    return StartScreen.Loading;
                case ClientPhase.Stale:
                    return StartScreen.Stale;
                case ClientPhase.CannotPlay:
                    return StartScreen.CannotPlay;
                case ClientPhase.Failed:
                    return StartScreen.Failed;
                default:
                    return StartScreen.None;
            }
        }

        void OnModeChanged(AuthMode mode)
        {
            if (shown == StartScreen.Login || shown == StartScreen.Register) shown = mode == AuthMode.Login ? StartScreen.Login : StartScreen.Register;
        }

        /// <summary>
        /// The HTTP status an ApiStatus stands for (TowerApi.Map read backwards), shown as the
        /// server's code. Null for an unreachable server, which answered nothing.
        /// </summary>
        public static int? HttpCode(ApiStatus status)
        {
            switch (status)
            {
                case ApiStatus.Ok:
                    return 200;
                case ApiStatus.NotLoggedIn:
                    return 401;
                case ApiStatus.NoTower:
                case ApiStatus.NoSave:
                    return 404;
                case ApiStatus.Invalid:
                case ApiStatus.Unsupported:
                case ApiStatus.ResetNotConfirmed:
                    return 400;
                case ApiStatus.Stale:
                case ApiStatus.UsernameTaken:
                    return 409;
                case ApiStatus.TooLarge:
                    return 413;
                case ApiStatus.RateLimited:
                    return 429;
                case ApiStatus.ServerError:
                    return 500;
                default:
                    return null;
            }
        }

        void BuildBlocker(ClientState state)
        {
            buttons.Clear();
            buttonRow.Clear();
            CodeText.text = "";
            Hide(CodeText);
            switch (state.Phase)
            {
                case ClientPhase.Stale:
                    BlockerText.text = strings.Get(StringKeys.StartStale);
                    AddButton(StringKeys.PlayHere, Play, true);
                    AddButton(StringKeys.Quit, Quit, false);
                    break;
                case ClientPhase.CannotPlay:
                    BlockerText.text = strings.Get(ReasonKey(state.Reason ?? CannotPlayReason.StartFailed));
                    var code = state.Status == null ? null : HttpCode(state.Status.Value);
                    if (code != null)
                    {
                        CodeText.text = strings.Format(StringKeys.StartCode, ("code", code.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        SetShown(CodeText, true);
                    }
                    AddButton(StringKeys.Retry, Play, true);
                    AddButton(StringKeys.Logout, Logout, false);
                    AddButton(StringKeys.Quit, Quit, false);
                    break;
                default:
                    BlockerText.text = strings.Get(StringKeys.GameFatal);
                    AddButton(StringKeys.Retry, Play, true);
                    AddButton(StringKeys.Quit, Quit, false);
                    break;
            }
        }

        /// <summary>The string key of each reason a start gave nothing to play.</summary>
        public static string ReasonKey(CannotPlayReason reason)
        {
            switch (reason)
            {
                case CannotPlayReason.NoUserForLocalCopy:
                    return StringKeys.StartNoUser;
                case CannotPlayReason.PlayRefused:
                    return StringKeys.StartPlayRefused;
                case CannotPlayReason.DownloadFailed:
                    return StringKeys.StartDownloadFailed;
                case CannotPlayReason.NoServerNoLocalCopy:
                    return StringKeys.StartNoServerNoCopy;
                case CannotPlayReason.ConflictNotKept:
                    return StringKeys.StartConflictNotKept;
                default:
                    return StringKeys.StartFailed;
            }
        }

        void AddButton(string key, Action onClick, bool isDefault)
        {
            var button = new Button(onClick) { name = "tm-start-button-" + buttons.Count, text = strings.Upper(key) };
            button.AddToClassList(DialogHost.ButtonUssClassName);
            button.EnableInClassList(DialogHost.DefaultButtonUssClassName, isDefault);
            button.EnableInClassList(DialogHost.FirstButtonUssClassName, buttons.Count == 0);
            button.SetEnabled(!accountRunning);
            buttons.Add(button);
            buttonRow.Add(button);
        }

        /// <summary>Jugar acá and Reintentar: the start again, through the account flow.</summary>
        void Play() => _ = bootstrap.Account.PlayAsync();

        static void Quit() => Application.Quit();

        /// <summary>Cerrar sesión: the row says "Guardando..." until the logout ends.</summary>
        void Logout() => _ = LogoutAsync();

        async Task LogoutAsync()
        {
            var account = bootstrap.Account;
            if (loggingOut || account.Running) return;
            loggingOut = true;
            menu.SetRowText(LogoutRowId, strings.Get(StringKeys.Saving));
            try
            {
                await account.LogoutAsync();
            }
            finally
            {
                loggingOut = false;
                menu.SetRowText(LogoutRowId, strings.Get(StringKeys.Logout));
            }
        }

        /// <summary>The first of the web's two confirms before a new tower.</summary>
        void AskNewTower()
        {
            dialogs.Show(new DialogSpec(NewTowerDialogId, DialogKind.Confirm, strings.Upper(StringKeys.NewTowerTitle), strings.Get(StringKeys.NewTowerBody), new[]
            {
                new DialogButton(strings.Upper(StringKeys.NewTowerConfirm), AskNewTowerSure, true),
                new DialogButton(strings.Upper(StringKeys.Cancel), () => { }),
            }, 1));
        }

        /// <summary>The second confirm; only its confirm starts the new tower.</summary>
        void AskNewTowerSure()
        {
            dialogs.Show(new DialogSpec(NewTowerSureDialogId, DialogKind.Confirm, strings.Upper(StringKeys.NewTowerSureTitle), strings.Get(StringKeys.NewTowerSureBody), new[]
            {
                new DialogButton(strings.Upper(StringKeys.NewTowerSureConfirm), () => _ = NewTowerAsync(), true),
                new DialogButton(strings.Upper(StringKeys.Cancel), () => { }),
            }, 1));
        }

        async Task NewTowerAsync()
        {
            var started = await bootstrap.Account.NewTowerAsync();
            // The account flow raises NewTowerFailed itself when the server refused; a call ignored
            // because another one ran gets the same message. One dialog per id, so it shows once.
            if (!started) OnNotice(new ClientNotice(ClientNoticeKind.NewTowerFailed));
        }

        /// <summary>A notice of the bootstrap as an information dialog with Aceptar, kept until the player closes it.</summary>
        void OnNotice(ClientNotice notice)
        {
            string id, title, body;
            switch (notice.Kind)
            {
                case ClientNoticeKind.Offline:
                    id = OfflineDialogId;
                    title = strings.Upper(StringKeys.Offline);
                    body = strings.Get(StringKeys.StartOffline);
                    break;
                case ClientNoticeKind.ConflictKept:
                    id = ConflictKeptDialogId;
                    title = strings.Upper(StringKeys.StartConflictTitle);
                    body = strings.Format(StringKeys.StartConflictKept, ("path", notice.Path ?? ""));
                    break;
                case ClientNoticeKind.ServerWon:
                    id = ServerWonDialogId;
                    title = strings.Upper(StringKeys.StartConflictTitle);
                    body = strings.Format(StringKeys.StartServerWon, ("path", notice.Path ?? ""));
                    break;
                default:
                    id = NewTowerFailedDialogId;
                    title = strings.Upper(StringKeys.NewTowerFailedTitle);
                    body = strings.Get(StringKeys.NewTowerFailedBody);
                    break;
            }
            DialogSpec? spec = null;
            spec = new DialogSpec(id, DialogKind.Information, title, body, new[]
            {
                new DialogButton(strings.Upper(StringKeys.Accept), () => notices.Remove(spec!), true),
            }, 0);
            for (var index = notices.Count - 1; index >= 0; index--)
            {
                if (notices[index].Id == id) notices.RemoveAt(index);
            }
            notices.Add(spec);
            dialogs.Show(spec);
        }

        static void SetShown(VisualElement element, bool value) => element.EnableInClassList(PartHiddenUssClassName, !value);

        static void Hide(VisualElement element) => SetShown(element, false);
    }
}
