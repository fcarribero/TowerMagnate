using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/follow-person.ts (`followPersonCommand` and `unfollowPersonCommand`).</summary>
    public static class FollowPerson
    {
        private static CommandOutcome OutcomeOf(string? error) =>
            error != null ? Structure.Reject(error) : Structure.Accept();

        public static CommandOutcome Follow(CommandContext context, Command command)
        {
            var personId = People.ParsePersonId(((FollowPersonCommand)command).PersonId);
            if (personId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            return OutcomeOf(People.FollowPerson(context.State.People, personId.Value));
        }

        public static CommandOutcome Unfollow(CommandContext context, Command command)
        {
            var personId = People.ParsePersonId(((UnfollowPersonCommand)command).PersonId);
            if (personId == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            return OutcomeOf(People.UnfollowPerson(context.State.People, personId.Value));
        }
    }
}
