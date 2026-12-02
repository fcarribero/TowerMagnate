using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of doctors.test.ts.</summary>
    public class DoctorsTests
    {
        private const string Center = "u1";
        private const double PerShift = PeopleSchedules.DoctorsPerShift;

        private sealed class SeenDoctor
        {
            public int Slot { get; set; }
            public DoctorTask? Task { get; set; }
            public double Level { get; set; }
            public string? Outfit { get; set; }
        }

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;

        /// <summary>A medical center on level 3 reached by an elevator, at 05:00 on day 0.</summary>
        private static TowerState Tower()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 30, Bottom = 1, Top = 3, Cars = 2 });
            plan.Units.Add(new PlannedUnit { Type = "medical-center", Level = 3, X = 60 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Money = 99_999_999;
            state.Stars = 6;
            state.Step = At(0, 5);
            return state;
        }

        private static TowerState RunTo(TowerState state, double target) =>
            Step.Run(state, new QueuedCommand[0], (int)(target - state.Step)).State;

        private static List<SeenDoctor> Doctors(TowerState state)
        {
            var pool = state.People;
            return global::TowerMagnate.Engine.Doctors.DoctorSlotsOf(pool, 1).Select(slot => new SeenDoctor
            {
                Slot = slot,
                Task = global::TowerMagnate.Engine.Doctors.DecodeDoctorTask(slot < pool.Trip.Count ? pool.Trip[slot] : 0),
                Level = pool.Level[slot],
                Outfit = Outfit.OutfitOf(pool, slot),
            }).ToList();
        }

        private static int Working(TowerState state) => Doctors(state).Count(doctor => doctor.Task?.Phase == "working");

        [Fact(DisplayName = "round-trip every phase, shift and spot and are never zero")]
        public void RoundTrip()
        {
            foreach (var phase in new[] { "arriving", "changingIn", "working", "changingOut", "leaving" })
            {
                foreach (var shift in new double[] { 0, 1 })
                {
                    for (var spot = 0; spot < PerShift; spot++)
                    {
                        var code = global::TowerMagnate.Engine.Doctors.EncodeDoctorTask(new DoctorTask(phase, shift, spot));
                        Assert.True(code > 0);
                        var task = global::TowerMagnate.Engine.Doctors.DecodeDoctorTask(code);
                        Assert.NotNull(task);
                        Assert.Equal(phase, task!.Phase);
                        Assert.Equal(shift, task.Shift);
                        Assert.Equal(spot, task.Spot);
                    }
                }
            }
        }

        [Fact(DisplayName = "runs the day shift from 08:00 and the night shift from 20:00")]
        public void Shifts()
        {
            Assert.Equal(0, global::TowerMagnate.Engine.Doctors.DoctorShiftAt(At(0, 8)));
            Assert.Equal(0, global::TowerMagnate.Engine.Doctors.DoctorShiftAt(At(0, 19, 59)));
            Assert.Equal(1, global::TowerMagnate.Engine.Doctors.DoctorShiftAt(At(0, 20)));
            Assert.Equal(1, global::TowerMagnate.Engine.Doctors.DoctorShiftAt(At(1, 7, 59)));
        }

        [Fact(DisplayName = "brings in four day doctors who arrive in everyday clothes and work in the white coat")]
        public void DayDoctors()
        {
            var state = RunTo(Tower(), At(0, 7, 5));
            // At 05:00 the night shift is on, so the new center first gets four night doctors.
            var arriving = Doctors(state).Where(doctor => doctor.Task?.Shift == 0).ToList();
            Assert.Equal((int)PerShift, arriving.Count);
            Assert.Equal(new HashSet<double> { 0, 1, 2, 3 }, new HashSet<double>(arriving.Select(doctor => doctor.Task!.Spot)));
            Assert.All(arriving, doctor => Assert.Null(doctor.Outfit));
            state = RunTo(state, At(0, 9));
            Assert.Equal((int)PerShift, Working(state));
            Assert.Equal((int)PerShift, Doctors(state).Count);
            foreach (var doctor in Doctors(state))
            {
                Assert.Equal(3, doctor.Level);
                Assert.Equal("uniform", doctor.Outfit);
            }
        }

        [Fact(DisplayName = "keeps four doctors at work around the clock, the night shift relieving the day one")]
        public void AroundTheClock()
        {
            var state = RunTo(Tower(), At(0, 8));
            var least = int.MaxValue;
            var most = 0;
            while (state.Step < At(1, 8, 30))
            {
                state = RunTo(state, state.Step + Calendar.StepsPerMinute);
                least = Math.Min(least, Working(state));
                most = Math.Max(most, Doctors(state).Count);
            }
            Assert.True(least >= PerShift);
            // At a change of shift both shifts are briefly in the tower, never more.
            Assert.True(most <= 2 * PerShift);
            // After the morning change only the day shift is left.
            state = RunTo(state, At(1, 10));
            Assert.Equal(new double?[] { 0, 0, 0, 0 }, Doctors(state).Select(doctor => doctor.Task?.Shift).ToArray());
        }

        [Fact(DisplayName = "sends the day doctors home only after the night doctor of the same spot is at work")]
        public void RelievedBeforeLeaving()
        {
            var state = RunTo(Tower(), At(0, 19, 55));
            while (state.Step < At(0, 22))
            {
                state = RunTo(state, state.Step + 1);
                var doctors = Doctors(state);
                foreach (var doctor in doctors)
                {
                    if (doctor.Task?.Shift != 0 || doctor.Task.Phase != "changingOut") continue;
                    var relief = doctors.FirstOrDefault(other => other.Task?.Shift == 1 && other.Task.Spot == doctor.Task.Spot);
                    Assert.Equal("working", relief?.Task?.Phase);
                }
            }
        }

        [Fact(DisplayName = "records no stress for doctors")]
        public void NoStress()
        {
            var state = RunTo(Tower(), At(0, 12));
            foreach (var doctor in Doctors(state)) Assert.Equal(0, state.People.Stress[doctor.Slot]);
        }

        [Fact(DisplayName = "keeps the doctors through a save and restore")]
        public void SaveAndRestore()
        {
            var state = RunTo(Tower(), At(0, 12));
            var restored = Serialization.DeserializeState(Serialization.SerializeState(state));
            string Tasks(TowerState tower) =>
                string.Join(";", Doctors(tower).Select(doctor => doctor.Task == null ? "-" : $"{doctor.Task.Phase},{doctor.Task.Shift},{doctor.Task.Spot}"));
            Assert.Equal(Tasks(state), Tasks(restored));
        }

        [Fact(DisplayName = "removes the doctors when the medical center is demolished")]
        public void RemovedOnDemolish()
        {
            var state = RunTo(Tower(), At(0, 12));
            var demolish = new QueuedCommand { Id = "c1", Command = new DemolishCommand { Target = new DemolishUnit { Id = Center } } };
            var after = Step.Run(state, new[] { demolish }, (int)Calendar.StepsPerMinute).State;
            var left = 0;
            for (var slot = 0; slot < after.People.Id.Count; slot++)
            {
                if (global::TowerMagnate.Engine.Doctors.IsDoctor(after.People, slot)) left += 1;
            }
            Assert.Equal(0, left);
        }
    }
}
