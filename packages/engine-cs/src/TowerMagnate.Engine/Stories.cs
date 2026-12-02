using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of stories.ts.</summary>
    public static class Stories
    {
        private const double StorySalt = 0x73746f72;

        private static readonly IReadOnlyDictionary<string, string> ArrivalNews = new Dictionary<string, string>
        {
            ["critic"] = "news.storyCriticArrives",
            ["inspector"] = "news.storyInspectorArrives",
            ["influencer"] = "news.storyInfluencerArrives",
        };

        private static readonly IReadOnlyDictionary<string, (string Good, string Bad)> ResultNews = new Dictionary<string, (string Good, string Bad)>
        {
            ["critic"] = ("news.storyCriticGood", "news.storyCriticBad"),
            ["inspector"] = ("news.storyInspectorGood", "news.storyInspectorBad"),
            ["influencer"] = ("news.storyInfluencerGood", "news.storyInfluencerBad"),
        };

        private static List<Unit> HotelRooms(TowerState state) =>
            state.Units.Values.Where(unit => Units.IsHotelRoomType(unit.Type)).ToList();

        /// <summary>The food venues and shops, which keep daily customer counts.</summary>
        private static List<Unit> Venues(TowerState state) =>
            state.Units.Values.Where(unit => unit.Type == "fast-food" || unit.Type == "restaurant" || unit.Type == "retail-shop").ToList();

        private static double ByStars(double[] table, double stars) =>
            JsMath.IsInteger(stars) && stars >= 0 && stars < table.Length ? table[(int)stars] : 0;

        /// <summary>Whether a visitor of this kind has anything to see in the tower now.</summary>
        private static bool CanVisit(TowerState state, string kind)
        {
            switch (kind)
            {
                case "critic":
                    return HotelRooms(state).Count >= 3;
                case "inspector":
                    return state.Stars >= 2;
                case "influencer":
                    return Venues(state).Count >= 2;
                default:
                    throw new InvalidOperationException("Unknown story kind " + kind);
            }
        }

        /// <summary>
        /// How the visit is going now: true when the visitor would leave pleased. The critic looks at the
        /// hotel rooms' grades, the inspector at the share of units graded poor and the influencer at
        /// yesterday's customers of the food venues and shops.
        /// </summary>
        public static bool StoryOutlook(TowerState state, string kind)
        {
            if (kind == "critic")
            {
                var rooms = HotelRooms(state);
                var good = rooms.Count(room => room.Evaluation == "good");
                var poor = rooms.Count(room => room.Evaluation == "poor");
                return rooms.Count > 0 && good >= poor && good > 0;
            }
            if (kind == "inspector")
            {
                var graded = state.Units.Values.Where(unit => unit.Evaluation != null).ToList();
                double poor = graded.Count(unit => unit.Evaluation == "poor");
                return graded.Count > 0 && poor * 100 <= graded.Count * Shared.Progress.StoryInspectorMaxPoorPercent;
            }
            var list = Venues(state);
            if (list.Count == 0) return false;
            double visits = 0;
            foreach (var unit in list) visits += unit.Venue?.PreviousDayCount ?? 0;
            return visits / list.Count >= Shared.Progress.StoryInfluencerVisits;
        }

        private static void Finish(StepContext context, Story story)
        {
            var state = context.State;
            var pleased = StoryOutlook(state, story.Kind);
            var news = ResultNews[story.Kind];
            double? amount = null;
            if (story.Kind == "inspector")
            {
                if (pleased)
                {
                    amount = Money.CreditMoney(state, "events", ByStars(Shared.Progress.StoryInspectorGrantByStars, state.Stars));
                }
                else
                {
                    amount = ByStars(Shared.Progress.StoryInspectorFineByStars, state.Stars);
                    Money.ChargeMoney(state, "events", amount.Value);
                }
            }
            else
            {
                var segment = story.Kind == "critic" ? "hotel" : "business";
                Reputation.AddReputation(state, segment, pleased ? Shared.Progress.StoryReputationGain : -Shared.Progress.StoryReputationLoss);
            }
            var progress = Milestones.ProgressOf(state);
            progress.Story = null;
            progress.StoriesDone = (progress.StoriesDone ?? 0) + 1;
            context.Events.AddRange(News.EmitNews(
                state,
                pleased ? news.Good : news.Bad,
                amount == null ? new NewsTarget() : new NewsTarget { Params = new NoticeParams { Amount = amount } }));
        }

        /// <summary>
        /// Every Monday at 09:00 a visitor may come for STORY_DAYS days: a hotel critic, a city inspector
        /// or an influencer, among those with something to see. The pick is a hash of the week, never the
        /// simulation's random stream. While the visit lasts, each 09:00 posts how it is going.
        /// </summary>
        public static readonly ScheduledHook StoryArrivalHook = new ScheduledHook(
            "story-arrival",
            HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 9, 0),
            (context, occurrence) =>
            {
                var state = context.State;
                if (state.Progress?.Story != null) return;
                var week = Math.Floor(occurrence.DayNumber / 7);
                var roll = Couriers.KeyedHash(StorySalt, week);
                if (roll % 100 >= Shared.Progress.StoryWeeklyChancePercent) return;
                var kinds = Shared.Progress.StoryKinds.Where(kind => CanVisit(state, kind)).ToList();
                if (kinds.Count == 0) return;
                var kind = kinds[(int)((JsMath.ToUint32(roll) >> 8) % kinds.Count)];
                Milestones.ProgressOf(state).Story = new Story
                {
                    Kind = kind,
                    StartStep = state.Step,
                    EndStep = state.Step + Shared.Progress.StoryDays * Clock.StepsPerDay,
                };
                context.Events.AddRange(News.EmitNews(state, ArrivalNews[kind], new NewsTarget
                {
                    Params = new NoticeParams { N = Shared.Progress.StoryDays },
                }));
            });

        /// <summary>Every day at 09:00 a visit under way says how it is going, or ends on its last day.</summary>
        public static readonly ScheduledHook StoryDailyHook = new ScheduledHook(
            "story-daily",
            HookSchedule.EveryDay(9, 0),
            (context, _) =>
            {
                var state = context.State;
                var story = state.Progress?.Story;
                if (story == null || story.StartStep == state.Step) return;
                if (state.Step >= story.EndStep)
                {
                    Finish(context, story);
                    return;
                }
                var pleased = StoryOutlook(state, story.Kind);
                context.Events.AddRange(News.EmitNews(state, pleased ? "news.storyGoingWell" : "news.storyGoingBadly"));
            });
    }
}
