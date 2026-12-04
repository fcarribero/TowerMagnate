using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>ScheduleDraft, a port of the web's scheduleDraft.test.ts.</summary>
    public sealed class ScheduleDraftTests
    {
        static readonly ScheduleBand Band = new ScheduleBand { Mode = "normal", DwellSeconds = 30, ResponseDistance = 5 };

        static List<ScheduleBand> Six()
        {
            var bands = new List<ScheduleBand>();
            for (var index = 0; index < 6; index++) bands.Add(Band);
            return bands;
        }

        static ScheduleDraft Draft()
        {
            var draft = new ScheduleDraft();
            draft.Reset(Six(), Six());
            return draft;
        }

        [Test]
        public void LabelsTheSixBandsFromMidnightToMidnight()
        {
            var ranges = ScheduleDraft.BandRanges();
            CollectionAssert.AreEqual(new[]
            {
                ("00:00", "07:00"),
                ("07:00", "10:00"),
                ("10:00", "12:00"),
                ("12:00", "14:00"),
                ("14:00", "17:00"),
                ("17:00", "24:00"),
            }, ranges);
        }

        [Test]
        public void AcceptsDwellFrom0To60InStepsOf10Only()
        {
            Assert.AreEqual(0, ScheduleDraft.ParseDwell("0"));
            Assert.AreEqual(60, ScheduleDraft.ParseDwell("60"));
            Assert.IsNull(ScheduleDraft.ParseDwell("25"));
            Assert.IsNull(ScheduleDraft.ParseDwell("70"));
            Assert.IsNull(ScheduleDraft.ParseDwell(""));
            Assert.IsNull(ScheduleDraft.ParseDwell("-10"));
        }

        [Test]
        public void AcceptsResponseDistanceFrom1To99Only()
        {
            Assert.AreEqual(1, ScheduleDraft.ParseResponse("1"));
            Assert.AreEqual(99, ScheduleDraft.ParseResponse("99"));
            Assert.IsNull(ScheduleDraft.ParseResponse("0"));
            Assert.IsNull(ScheduleDraft.ParseResponse("100"));
            Assert.IsNull(ScheduleDraft.ParseResponse("2.5"));
        }

        [Test]
        public void RoundTripsAScheduleThroughTheDraft()
        {
            var draft = Draft();
            var parsed = draft.Parse();
            Assert.IsNotNull(parsed);
            Assert.AreEqual(6, parsed!.Weekday.Count);
            Assert.AreEqual(6, parsed.Weekend.Count);
            foreach (var band in parsed.Weekday)
            {
                Assert.AreEqual("normal", band.Mode);
                Assert.AreEqual(30, band.DwellSeconds);
                Assert.AreEqual(5, band.ResponseDistance);
            }
            Assert.IsFalse(draft.Dirty);
            Assert.IsTrue(draft.SavedIs(Six(), Six()));
        }

        [Test]
        public void GivesNoScheduleWhileAFieldIsOutOfRange()
        {
            var draft = Draft();
            draft.SetResponse(DayType.Weekend, 5, "100");
            Assert.IsNull(draft.Parse());
            Assert.IsTrue(draft.Dirty);
            Assert.IsTrue(draft.HasBadResponse());
            Assert.IsFalse(draft.HasBadDwell());
        }

        [Test]
        public void CopiesOneDayTypeOntoTheOther()
        {
            var draft = Draft();
            draft.SetMode(DayType.Weekday, 1, "expressUp");
            draft.CopyDay(DayType.Weekday);
            Assert.AreEqual("expressUp", draft.Weekend[1].Mode);
            // A copy, not the same list: a later weekday edit leaves the weekend alone.
            draft.SetMode(DayType.Weekday, 1, "normal");
            Assert.AreEqual("expressUp", draft.Weekend[1].Mode);
        }

        [Test]
        public void FindsTheBandInForceOnAWeekdayAndOnTheWeekend()
        {
            // 2027-01-18 is a Monday and 2027-01-23 a Saturday.
            var mondayMorning = Calendar.StepOfDate(new CalendarDateTime { Year = 2027, Month = 1, Day = 18, Hour = 7, Minute = 0 });
            var saturdayNight = Calendar.StepOfDate(new CalendarDateTime { Year = 2027, Month = 1, Day = 23, Hour = 23, Minute = 59 });
            var mondayEarly = Calendar.StepOfDate(new CalendarDateTime { Year = 2027, Month = 1, Day = 18, Hour = 6, Minute = 59 });
            Assert.AreEqual(new BandInForce(DayType.Weekday, 1), ScheduleDraft.InForce(mondayMorning));
            Assert.AreEqual(new BandInForce(DayType.Weekday, 0), ScheduleDraft.InForce(mondayEarly));
            Assert.AreEqual(new BandInForce(DayType.Weekend, 5), ScheduleDraft.InForce(saturdayNight));
        }

        [Test]
        public void DiscardGoesBackToTheSavedBands()
        {
            var draft = Draft();
            draft.SetDwell(DayType.Weekday, 0, "50");
            Assert.IsTrue(draft.Dirty);
            draft.Discard();
            Assert.IsFalse(draft.Dirty);
            Assert.AreEqual("30", draft.Weekday[0].Dwell);
        }
    }
}
