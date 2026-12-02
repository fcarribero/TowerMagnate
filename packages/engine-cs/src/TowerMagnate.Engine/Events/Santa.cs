using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of events/santa.ts.</summary>
    public static class Santa
    {
        private static readonly double SantaStepOfDay =
            Balance.SantaTime.Hour * Calendar.StepsPerHour + Balance.SantaTime.Minute * Calendar.StepsPerMinute;

        public static bool IsSantaStep(double step)
        {
            if (step % Clock.StepsPerDay != SantaStepOfDay) return false;
            var date = Calendar.DateOfStep(step);
            return date.Month == Balance.SantaTime.Month && date.Day == Balance.SantaTime.Day;
        }

        /// <summary>Events spec section 8: a cosmetic notice for the client, with no draw and no other effect.</summary>
        public static void RunSanta(StepContext context)
        {
            if (!IsSantaStep(context.State.Step)) return;
            AnnounceSanta(context);
        }

        public static void AnnounceSanta(StepContext context)
        {
            context.Events.AddRange(News.EmitNews(context.State, "news.santa"));
        }
    }
}
