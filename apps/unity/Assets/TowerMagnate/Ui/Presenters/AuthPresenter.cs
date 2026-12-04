using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    public enum AuthMode
    {
        Login,
        Register,
    }

    /// <summary>
    /// The login and register windows (the web's AuthScreen): the game name in an ink block with
    /// yellow text over a 240 wide window with the window frame. Login has Usuario and Contraseña,
    /// Entrar ("Entrando..." while it runs) and the link to register; register adds the hints and
    /// Repetir contraseña, Crear cuenta ("Creando...") and the link back. Enter in a field submits.
    /// The form is checked on submit (AuthValidation): an error shows under its field, whose border
    /// turns red; a server message without a field shows above the button. Every sign-in goes
    /// through the shared AccountFlow. Switching forms keeps the username and clears the rest.
    /// </summary>
    public sealed class AuthPresenter
    {
        public const string UssClassName = "tm-auth";
        public const string WindowHiddenUssClassName = "tm-auth__window--hidden";
        public const string MessageHiddenUssClassName = "tm-auth__message--hidden";
        public const string InvalidUssClassName = "tm-auth__input--invalid";

        const string LoginUxmlPath = "Uxml/Login";
        const string RegisterUxmlPath = "Uxml/Register";
        const string ShadowToken = "--shadow-window";

        static readonly string[] Fields = { AuthValidation.UserField, AuthValidation.PasswordField, AuthValidation.RepeatField };

        /// <summary>One window: its frame and the elements of its form.</summary>
        sealed class Form
        {
            public Shadowed Frame = null!;
            public Label Title = null!;
            public Label Notice = null!;
            public TextField User = null!;
            public TextField Password = null!;
            public TextField? Repeat;
            public Label General = null!;
            public Button Submit = null!;
            public Button Switch = null!;
            public readonly Dictionary<string, Label> Labels = new Dictionary<string, Label>();
            public readonly Dictionary<string, Label> Hints = new Dictionary<string, Label>();
            public readonly Dictionary<string, Label> Errors = new Dictionary<string, Label>();
            public readonly Dictionary<string, TextField> Inputs = new Dictionary<string, TextField>();
        }

        readonly StringTable strings;
        readonly Func<AccountFlow> account;
        readonly Form login;
        readonly Form register;
        AuthMode mode = AuthMode.Login;
        string? noticeKey;
        bool busy;

        /// <param name="account">The shared account flow; it exists once the bootstrap started.</param>
        public AuthPresenter(StringTable strings, Func<AccountFlow> account)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.account = account ?? throw new ArgumentNullException(nameof(account));
            Root = new VisualElement { name = "tm-auth", pickingMode = PickingMode.Ignore };
            Root.AddToClassList(UssClassName);
            var name = new Shadowed { ShadowToken = ShadowToken, name = "tm-auth-game-name" };
            name.AddToClassList("tm-auth__game-name");
            name.Face.AddToClassList("tm-auth__game-name-face");
            GameName = new Label(strings.Get(StringKeys.GameName)) { name = "tm-auth-game-name-text", pickingMode = PickingMode.Ignore };
            GameName.AddToClassList("tm-auth__game-name-text");
            name.Add(GameName);
            Root.Add(name);
            login = Build(LoginUxmlPath, AuthMode.Login);
            register = Build(RegisterUxmlPath, AuthMode.Register);
            Root.Add(login.Frame);
            Root.Add(register.Frame);
            Show();
        }

        /// <summary>The game name over the window and the window, centered in their parent.</summary>
        public VisualElement Root { get; }

        public AuthMode Mode => mode;

        /// <summary>True while this form's sign-in runs.</summary>
        public bool Busy => busy;

        /// <summary>Raised when the shown form changes.</summary>
        public event Action<AuthMode>? ModeChanged;

        public Label GameName { get; }

        public Label Title => Current.Title;

        public TextField User => Current.User;

        public TextField Password => Current.Password;

        /// <summary>Repetir contraseña: only the register form has it.</summary>
        public TextField Repeat => register.Repeat!;

        public Button Submit => Current.Submit;

        /// <summary>The link to the other form.</summary>
        public Button Switch => Current.Switch;

        /// <summary>The server's message that belongs to no field.</summary>
        public Label GeneralError => Current.General;

        /// <summary>The closed-session notice above the form.</summary>
        public Label Notice => Current.Notice;

        public Label LabelOf(string field) => Current.Labels[field];

        public Label HintOf(string field) => Current.Hints[field];

        public Label ErrorOf(string field) => Current.Errors[field];

        Form Current => mode == AuthMode.Login ? login : register;

        /// <summary>Shows a form; the username goes along, the passwords and the messages are cleared.</summary>
        public void SetMode(AuthMode next)
        {
            if (next == mode) return;
            var user = Current.User.value;
            mode = next;
            Current.User.SetValueWithoutNotify(user);
            ClearSecrets(Current);
            ClearErrors(Current);
            // As the web's switch, a notice goes away once the player moves on.
            noticeKey = null;
            Show();
            ModeChanged?.Invoke(next);
        }

        /// <summary>The notice above the form (auth.sessionClosed), or null for none.</summary>
        public void SetNotice(string? key)
        {
            noticeKey = key;
            Show();
        }

        /// <summary>Empties the password and repeat fields of both forms (the start screen hid them).</summary>
        public void ClearPasswords()
        {
            ClearSecrets(login);
            ClearSecrets(register);
        }

        /// <summary>Back to an empty login form, as after a logout: no values, no messages.</summary>
        public void Reset()
        {
            foreach (var form in new[] { login, register })
            {
                form.User.SetValueWithoutNotify("");
                ClearSecrets(form);
                ClearErrors(form);
            }
            noticeKey = null;
            mode = AuthMode.Login;
            Show();
            ModeChanged?.Invoke(mode);
        }

        /// <summary>
        /// Checks the form and, when it is valid, signs in through the account flow. Does nothing
        /// while a sign-in of this form runs. The result shows when the call ends: a field's error
        /// under it, a server message above the button; a sign-in that worked changes the client's
        /// state, and the start screen follows it.
        /// </summary>
        public void SubmitForm()
        {
            if (busy) return;
            var form = Current;
            var user = form.User.value ?? "";
            var password = form.Password.value ?? "";
            var errors = mode == AuthMode.Login
                ? AuthValidation.Login(user, password)
                : AuthValidation.Register(user, password, form.Repeat!.value ?? "");
            ClearErrors(form);
            if (errors.Count > 0)
            {
                foreach (var pair in errors) ShowFieldError(form, pair.Key, pair.Value);
                return;
            }
            noticeKey = null;
            Show();
            _ = Run(form, user, password);
        }

        /// <summary>Fills the shown form and submits it (the shot <c>registerErrors</c>).</summary>
        internal void FillAndSubmit(string user, string password, string repeat)
        {
            var form = Current;
            form.User.SetValueWithoutNotify(user);
            form.Password.SetValueWithoutNotify(password);
            form.Repeat?.SetValueWithoutNotify(repeat);
            SubmitForm();
        }

        async Task Run(Form form, string user, string password)
        {
            var flow = account();
            SetBusy(true);
            AccountResult? result = null;
            try
            {
                result = mode == AuthMode.Login ? await flow.LoginAsync(user, password) : await flow.RegisterAsync(user, password);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                SetBusy(false);
                // As the web's form, which unmounts after a sign-in: the password does not stay in a field.
                ClearSecrets(form);
            }
            if (result == null || result.Ok || result.ErrorKey == null) return;
            if (result.Field != null && form.Errors.ContainsKey(result.Field)) ShowFieldError(form, result.Field, result.ErrorKey);
            else
            {
                form.General.text = strings.Get(result.ErrorKey);
                form.General.RemoveFromClassList(MessageHiddenUssClassName);
            }
        }

        void SetBusy(bool value)
        {
            busy = value;
            foreach (var form in new[] { login, register })
            {
                var isLogin = form == login;
                form.Submit.text = strings.Upper(isLogin
                    ? (value ? StringKeys.AuthLoginBusy : StringKeys.AuthLoginSubmit)
                    : (value ? StringKeys.AuthRegisterBusy : StringKeys.AuthRegisterSubmit));
                form.Submit.SetEnabled(!value);
                form.Switch.SetEnabled(!value);
                foreach (var input in form.Inputs.Values) input.SetEnabled(!value);
            }
        }

        void Show()
        {
            login.Frame.EnableInClassList(WindowHiddenUssClassName, mode != AuthMode.Login);
            register.Frame.EnableInClassList(WindowHiddenUssClassName, mode != AuthMode.Register);
            foreach (var form in new[] { login, register })
            {
                form.Notice.text = noticeKey == null ? "" : strings.Get(noticeKey);
                form.Notice.EnableInClassList(MessageHiddenUssClassName, noticeKey == null);
            }
        }

        void ShowFieldError(Form form, string field, string key)
        {
            if (!form.Errors.TryGetValue(field, out var label)) return;
            label.text = strings.Get(key);
            label.RemoveFromClassList(MessageHiddenUssClassName);
            form.Inputs[field].AddToClassList(InvalidUssClassName);
        }

        static void ClearErrors(Form form)
        {
            foreach (var pair in form.Errors)
            {
                pair.Value.text = "";
                pair.Value.AddToClassList(MessageHiddenUssClassName);
                form.Inputs[pair.Key].RemoveFromClassList(InvalidUssClassName);
            }
            form.General.text = "";
            form.General.AddToClassList(MessageHiddenUssClassName);
        }

        static void ClearSecrets(Form form)
        {
            form.Password.SetValueWithoutNotify("");
            form.Repeat?.SetValueWithoutNotify("");
        }

        Form Build(string path, AuthMode formMode)
        {
            var frame = new Shadowed { ShadowToken = ShadowToken, name = "tm-auth-window-" + (formMode == AuthMode.Login ? "login" : "register") };
            frame.Face.AddToClassList("tm-window__frame");
            frame.Face.AddToClassList("tm-auth__window-face");
            var template = Resources.Load<VisualTreeAsset>(path) ?? throw new InvalidOperationException("Resources/" + path + ".uxml is missing");
            template.CloneTree(frame.Face);
            var isLogin = formMode == AuthMode.Login;
            var form = new Form
            {
                Frame = frame,
                Title = Find<Label>(frame, "tm-auth-title", path),
                Notice = Find<Label>(frame, "tm-auth-notice", path),
                User = Find<TextField>(frame, "tm-auth-user", path),
                Password = Find<TextField>(frame, "tm-auth-password", path),
                Repeat = isLogin ? null : Find<TextField>(frame, "tm-auth-repeat", path),
                General = Find<Label>(frame, "tm-auth-error", path),
                Submit = Find<Button>(frame, "tm-auth-submit", path),
                Switch = Find<Button>(frame, "tm-auth-switch", path),
            };
            form.Title.text = strings.Upper(isLogin ? StringKeys.AuthLoginTitle : StringKeys.AuthRegisterTitle);
            form.Submit.text = strings.Upper(isLogin ? StringKeys.AuthLoginSubmit : StringKeys.AuthRegisterSubmit);
            form.Switch.text = strings.Get(isLogin ? StringKeys.AuthToRegister : StringKeys.AuthToLogin);
            form.Password.isPasswordField = true;
            form.User.maxLength = AuthValidation.UsernameMaxLength;
            form.Password.maxLength = AuthValidation.PasswordMaxLength;
            foreach (var field in Fields)
            {
                var input = field == AuthValidation.UserField ? form.User : field == AuthValidation.PasswordField ? form.Password : form.Repeat;
                if (input == null) continue;
                form.Inputs[field] = input;
                form.Labels[field] = Find<Label>(frame, "tm-auth-label-" + field, path);
                form.Errors[field] = Find<Label>(frame, "tm-auth-error-" + field, path);
                var hint = frame.Q<Label>("tm-auth-hint-" + field);
                if (hint != null) form.Hints[field] = hint;
                // Enter in a field submits, as in the web's form.
                input.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            }
            if (form.Repeat != null)
            {
                form.Repeat.isPasswordField = true;
                form.Repeat.maxLength = AuthValidation.PasswordMaxLength;
            }
            form.Labels[AuthValidation.UserField].text = strings.Upper(StringKeys.AuthUsername);
            form.Labels[AuthValidation.PasswordField].text = strings.Upper(StringKeys.AuthPassword);
            if (form.Labels.TryGetValue(AuthValidation.RepeatField, out var repeatLabel)) repeatLabel.text = strings.Upper(StringKeys.AuthPasswordRepeat);
            if (form.Hints.TryGetValue(AuthValidation.UserField, out var userHint)) userHint.text = strings.Get(StringKeys.AuthUsernameHint);
            if (form.Hints.TryGetValue(AuthValidation.PasswordField, out var passwordHint)) passwordHint.text = strings.Get(StringKeys.AuthPasswordHint);
            form.Submit.clicked += SubmitForm;
            form.Switch.clicked += () => SetMode(isLogin ? AuthMode.Register : AuthMode.Login);
            ClearErrors(form);
            return form;
        }

        void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            SubmitForm();
            evt.StopPropagation();
        }

        static T Find<T>(VisualElement root, string name, string path) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException("Resources/" + path + ".uxml has no " + name);
    }
}
