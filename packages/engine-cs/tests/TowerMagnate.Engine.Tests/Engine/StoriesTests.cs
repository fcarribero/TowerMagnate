using System.Collections.Generic;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.ProgressNews;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of stories.test.ts.</summary>
    public class StoriesTests
    {
        private const double Nine = 9 * Calendar.StepsPerHour;

        private static List<EngineEvent> RunDaily(TowerState state, double day)
        {
            state.Step = day * Clock.StepsPerDay + Nine;
            var context = new StepContext(state);
            Stories.StoryDailyHook.Run(context, new HookOccurrence(state.Step, day, 0));
            return context.Events;
        }

        private static void WithStory(TowerState state, Story story) =>
            state.Progress = new ProgressState { Story = story };

        private static TowerState HotelWith(params string[] grades)
        {
            var state = State.CreateTower(1);
            for (var index = 0; index < grades.Length; index++)
            {
                var room = Units.NewUnit($"u{index + 1}", "single-room", index * 10, 2);
                room.Evaluation = grades[index];
                state.Units.Set(room.Id, room);
            }
            return state;
        }

        [Fact(DisplayName = "a critic is pleased with more good rooms than poor ones")]
        public void CriticPleased()
        {
            Assert.True(Stories.StoryOutlook(HotelWith("good", "poor", "fair"), "critic"));
            Assert.False(Stories.StoryOutlook(HotelWith("good", "poor", "poor"), "critic"));
        }

        [Fact(DisplayName = "report how the visit goes each day and give the verdict on the last day")]
        public void ReportEachDay()
        {
            var state = HotelWith("good", "good", "fair");
            WithStory(state, new Story { Kind = "critic", StartStep = Nine, EndStep = 3 * Clock.StepsPerDay + Nine });
            Assert.Equal(new List<string> { "news.storyGoingWell" }, NewsKeys(RunDaily(state, 1)));
            Assert.Equal(new List<string> { "news.storyCriticGood" }, NewsKeys(RunDaily(state, 3)));
            Assert.Equal(60, Reputation.ReputationOf(state, "hotel"));
            Assert.Null(state.Progress!.Story);
            Assert.Equal(1, state.Progress.StoriesDone);
        }

        [Fact(DisplayName = "an inspector fines a tower with many poor grades")]
        public void InspectorFines()
        {
            var state = HotelWith("poor", "poor", "good");
            state.Stars = 2;
            WithStory(state, new Story { Kind = "inspector", StartStep = Nine, EndStep = 3 * Clock.StepsPerDay + Nine });
            var money = state.Money;
            Assert.Equal(new List<string> { "news.storyInspectorBad" }, NewsKeys(RunDaily(state, 3)));
            Assert.Equal(money - 50_000, state.Money);
        }

        [Fact(DisplayName = "nobody comes to a tower with nothing to see")]
        public void NobodyComes()
        {
            var state = State.CreateTower(1);
            for (var week = 0; week < 10; week++)
            {
                state.Step = week * 7 * Clock.StepsPerDay + Nine;
                var context = new StepContext(state);
                Stories.StoryArrivalHook.Run(context, new HookOccurrence(state.Step, week * 7, 0));
                Assert.Empty(context.Events);
            }
            Assert.Null(state.Progress?.Story);
        }

        [Fact(DisplayName = "a visitor comes in some of the weeks once there is something to see")]
        public void VisitorComes()
        {
            var state = HotelWith("good", "good", "good");
            var visits = 0;
            for (var week = 0; week < 20; week++)
            {
                state.Progress = new ProgressState();
                state.Step = week * 7 * Clock.StepsPerDay + Nine;
                var context = new StepContext(state);
                Stories.StoryArrivalHook.Run(context, new HookOccurrence(state.Step, week * 7, 0));
                if (state.Progress.Story != null) visits += 1;
            }
            Assert.True(visits > 3);
            Assert.True(visits < 17);
        }
    }
}
