using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/accept-stars.ts.</summary>
    public static class AcceptStars
    {
        /// <summary>The player accepted the new rating message: the clock runs again. Accepting twice does nothing.</summary>
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            context.State.StarsPending = false;
            return Structure.Accept();
        }
    }
}
