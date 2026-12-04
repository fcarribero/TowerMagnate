using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// DecisionModel: the cases of the web's decisionModel.test.ts, then the whole dialog of a bomb
    /// and a fire and the notice of a decision that ran out of time (useNotices.ts).
    /// </summary>
    public sealed class DecisionModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        /// <summary>render/timeOfDay.ts stepAtHour: 360 steps an hour from Monday 00:00.</summary>
        static double StepAtHour(double hour) => hour * 60 * CalendarText.StepsPerMinute;

        static ActiveDecision Bomb(double ransom) => new ActiveDecision
        {
            Kind = "bomb", Id = "e1", DeadlineStep = StepAtHour(13), Amount = ransom, Options = new[] { "pay", "refuse" },
        };

        static ActiveDecision Fire(int level) => new ActiveDecision
        {
            Kind = "fire", Id = "e2", DeadlineStep = StepAtHour(25), Level = level, Options = new[] { "helicopter", "burn" },
        };

        // ---- deadlineText ----

        [Test]
        public void DeadlineNamesOnlyTheTimeOnTheSameDay()
        {
            Assert.AreEqual("Respondé antes de las 13:00", DecisionModel.DeadlineText(Strings, StepAtHour(10), StepAtHour(13)));
        }

        [Test]
        public void DeadlineAddsTheWeekdayOnAnotherDay()
        {
            Assert.AreEqual("Respondé antes del Martes 01:00", DecisionModel.DeadlineText(Strings, StepAtHour(23), StepAtHour(25)));
        }

        // ---- optionLabel ----

        [Test]
        public void WordsTheBombAndFireOptions()
        {
            Assert.AreEqual("Pagar $100.000", DecisionModel.OptionLabel(Strings, "bomb", "pay", "$100.000"));
            Assert.AreEqual("No pagar", DecisionModel.OptionLabel(Strings, "bomb", "refuse"));
            Assert.AreEqual("Llamar al helicóptero ($500.000)", DecisionModel.OptionLabel(Strings, "fire", "helicopter"));
            Assert.AreEqual("No llamar", DecisionModel.OptionLabel(Strings, "fire", "burn"));
        }

        [Test]
        public void AnUnknownOptionKeepsItsId()
        {
            Assert.AreEqual("wait", DecisionModel.OptionLabel(Strings, "bomb", "wait"));
        }

        // ---- fallbacks without amounts ----

        [Test]
        public void DropsTheRansomFromTheButtonAndTheText()
        {
            Assert.AreEqual("Pagar", DecisionModel.OptionLabel(Strings, "bomb", "pay"));
            StringAssert.DoesNotContain("{", DecisionModel.Body(Strings, "bomb", null, null));
            StringAssert.DoesNotContain("{", DecisionModel.Body(Strings, "fire", null, null));
        }

        [Test]
        public void NamesTheRansomAndTheFloorWhenKnown()
        {
            StringAssert.Contains("$100.000", DecisionModel.Body(Strings, "bomb", "$100.000", null));
            StringAssert.Contains("piso 12", DecisionModel.Body(Strings, "fire", null, 12));
        }

        // ---- decisionParams ----

        [Test]
        public void FormatsTheRansomOfABomb()
        {
            Assert.AreEqual("$250.000", DecisionModel.Ransom(Bomb(250000)));
            Assert.IsNull(DecisionModel.Level(Bomb(250000)));
        }

        [Test]
        public void PassesTheFloorOfAFire()
        {
            Assert.IsNull(DecisionModel.Ransom(Fire(12)));
            Assert.AreEqual(12, DecisionModel.Level(Fire(12)));
        }

        [Test]
        public void IsEmptyWhenTheTowerGaveNeither()
        {
            var bare = new ActiveDecision { Kind = "bomb", Id = "e1", DeadlineStep = 9, Options = new[] { "pay" } };
            Assert.IsNull(DecisionModel.Ransom(bare));
            Assert.IsNull(DecisionModel.Level(bare));
        }

        // ---- the whole dialog ----

        [Test]
        public void BuildsTheBombDialogWithTheDefaultLast()
        {
            var view = DecisionModel.Build(Bomb(200000), StepAtHour(9), Strings);

            Assert.AreEqual("e1", view.EventId);
            Assert.AreEqual("Amenaza de bomba", view.Title);
            StringAssert.Contains("$200.000", view.Body);
            Assert.AreEqual("Respondé antes de las 13:00", view.Deadline);
            Assert.AreEqual(2, view.Choices.Count);
            Assert.AreEqual("pay", view.Choices[0].Id);
            Assert.AreEqual("Pagar $200.000", view.Choices[0].Label);
            Assert.AreEqual("refuse", view.Choices[1].Id);
            Assert.AreEqual("No pagar", view.Choices[1].Label);
        }

        [Test]
        public void BuildsTheFireDialogOnItsFloor()
        {
            var view = DecisionModel.Build(Fire(40), StepAtHour(23), Strings);

            Assert.AreEqual("Incendio", view.Title);
            StringAssert.Contains("piso 40", view.Body);
            Assert.AreEqual("Respondé antes del Martes 01:00", view.Deadline);
            Assert.AreEqual("Llamar al helicóptero ($500.000)", view.Choices[0].Label);
            Assert.AreEqual("No llamar", view.Choices[1].Label);
        }

        // ---- the timed-out notice ----

        [Test]
        public void WordsTheTimedOutNoticeFromTheKindAndTheDefault()
        {
            var notice = DecisionModel.TimedOutNotice(Strings, "bomb", "refuse", StepAtHour(13));

            Assert.AreEqual("news.decisionDefault", notice.Key);
            Assert.AreEqual("Se terminó el plazo. Se aplicó: No pagar.", notice.Text);
            Assert.AreEqual("Lun 13:00", notice.Stamp);
            Assert.IsNull(notice.Id);
            Assert.IsNull(notice.UnitId);
            Assert.AreEqual("Se terminó el plazo. Se aplicó: No llamar.", DecisionModel.TimedOutNotice(Strings, "fire", "burn", 0).Text);
        }

        [Test]
        public void TheTimedOutNoticeNamesNoRansom()
        {
            Assert.AreEqual("Se terminó el plazo. Se aplicó: Pagar.", DecisionModel.TimedOutNotice(Strings, "bomb", "pay", 0).Text);
        }
    }
}
