using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The login and register form checks, ported from the web's authValidation.ts. Each returns
    /// the fields with an error (UserField, PasswordField, RepeatField) and the auth.* key of the
    /// error, in field order; empty when the form is valid. Register also caps the password at
    /// 128 characters, as the server's schema does.
    /// </summary>
    public static class AuthValidation
    {
        public const string UserField = "user";
        public const string PasswordField = "password";
        public const string RepeatField = "repeat";

        public const int UsernameMinLength = 3;
        public const int UsernameMaxLength = 20;
        public const int PasswordMinLength = 8;
        public const int PasswordMaxLength = 128;

        static readonly Regex UsernamePattern = new Regex(@"^[a-z0-9_]+\z", RegexOptions.CultureInvariant);

        /// <summary>Login only checks that both fields are filled; the server decides the rest.</summary>
        public static IReadOnlyDictionary<string, string> Login(string user, string password)
        {
            var errors = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(user)) errors[UserField] = StringKeys.AuthRequired;
            if (string.IsNullOrEmpty(password)) errors[PasswordField] = StringKeys.AuthRequired;
            return errors;
        }

        public static IReadOnlyDictionary<string, string> Register(string user, string password, string repeat)
        {
            var errors = new Dictionary<string, string>();
            var userError = CheckUsername(user ?? "");
            if (userError != null) errors[UserField] = userError;
            var passwordError = CheckNewPassword(password ?? "");
            if (passwordError != null) errors[PasswordField] = passwordError;
            if (string.IsNullOrEmpty(repeat)) errors[RepeatField] = StringKeys.AuthRequired;
            else if (repeat != password) errors[RepeatField] = StringKeys.AuthPasswordMismatch;
            return errors;
        }

        static string? CheckUsername(string user)
        {
            if (user.Length == 0) return StringKeys.AuthRequired;
            var lengthOk = user.Length >= UsernameMinLength && user.Length <= UsernameMaxLength;
            if (!lengthOk || !UsernamePattern.IsMatch(user)) return StringKeys.AuthUsernameInvalid;
            return null;
        }

        static string? CheckNewPassword(string password)
        {
            if (password.Length == 0) return StringKeys.AuthRequired;
            if (password.Length < PasswordMinLength) return StringKeys.AuthPasswordShort;
            if (password.Length > PasswordMaxLength) return StringKeys.AuthPasswordLong;
            return null;
        }
    }
}
