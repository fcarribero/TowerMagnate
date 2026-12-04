using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of apps/web/src/ui/auth/authValidation.test.ts, plus the 128 character password limit.</summary>
    public sealed class AuthValidationTests
    {
        const string Password = "secreto123";

        static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string> errors) =>
            errors.ToDictionary(pair => pair.Key, pair => pair.Value);

        [Test]
        public void LoginAsksForBothFields()
        {
            CollectionAssert.AreEquivalent(
                new Dictionary<string, string> { ["user"] = "auth.required", ["password"] = "auth.required" },
                Copy(AuthValidation.Login("", "")));
        }

        [Test]
        public void LoginLeavesTheRulesToTheServerOnceBothAreFilled()
        {
            Assert.AreEqual(0, AuthValidation.Login("X", "y").Count);
        }

        [Test]
        public void RegisterAcceptsAValidAccount()
        {
            Assert.AreEqual(0, AuthValidation.Register("ana_42", Password, Password).Count);
        }

        [TestCase("ab")]
        [TestCase("aaaaaaaaaaaaaaaaaaaaa")]
        [TestCase("Ana")]
        [TestCase("ana perez")]
        [TestCase("añil")]
        [TestCase("ana\n")]
        public void RegisterRejectsTheUsername(string user)
        {
            var errors = AuthValidation.Register(user, Password, Password);
            Assert.AreEqual("auth.usernameInvalid", errors["user"]);
        }

        [Test]
        public void RegisterAcceptsUsernamesOfExactly3And20Characters()
        {
            Assert.AreEqual(0, AuthValidation.Register("abc", Password, Password).Count);
            Assert.AreEqual(0, AuthValidation.Register(new string('a', 20), Password, Password).Count);
        }

        [Test]
        public void RegisterWantsAPasswordOfAtLeast8Characters()
        {
            CollectionAssert.AreEquivalent(
                new Dictionary<string, string> { ["password"] = "auth.passwordShort" },
                Copy(AuthValidation.Register("ana_42", "corto12", "corto12")));
        }

        [Test]
        public void RegisterWantsAPasswordOfAtMost128Characters()
        {
            var longest = new string('p', 128);
            Assert.AreEqual(0, AuthValidation.Register("ana_42", longest, longest).Count);
            var tooLong = new string('p', 129);
            CollectionAssert.AreEquivalent(
                new Dictionary<string, string> { ["password"] = "auth.passwordLong" },
                Copy(AuthValidation.Register("ana_42", tooLong, tooLong)));
        }

        [Test]
        public void RegisterWantsTheRepeatedPasswordToMatch()
        {
            CollectionAssert.AreEquivalent(
                new Dictionary<string, string> { ["repeat"] = "auth.passwordMismatch" },
                Copy(AuthValidation.Register("ana_42", Password, "otracosa1")));
        }

        [Test]
        public void RegisterMarksEveryEmptyFieldAsRequired()
        {
            CollectionAssert.AreEquivalent(
                new Dictionary<string, string> { ["user"] = "auth.required", ["password"] = "auth.required", ["repeat"] = "auth.required" },
                Copy(AuthValidation.Register("", "", "")));
        }

        [Test]
        public void EveryKeyIsInTheStringTable()
        {
            var table = StringTableTests.Table;
            foreach (var key in new[]
            {
                StringKeys.AuthRequired, StringKeys.AuthUsernameInvalid, StringKeys.AuthPasswordShort, StringKeys.AuthPasswordLong,
                StringKeys.AuthPasswordMismatch, StringKeys.AuthUsernameTaken, StringKeys.AuthWrongCredentials,
                StringKeys.AuthRateLimited, StringKeys.AuthNetworkError, StringKeys.AuthNoServer,
            })
            {
                Assert.IsTrue(table.Has(key), key);
            }
        }
    }
}
