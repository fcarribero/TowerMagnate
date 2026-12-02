using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/rename-person.ts.</summary>
    public static class RenamePerson
    {
        public static CommandOutcome Handle(CommandContext context, Command command)
        {
            var rename = (RenamePersonCommand)command;
            var personId = People.ParsePersonId(rename.PersonId);
            if (personId == null || rename.Name == null) return Structure.Reject(ErrorCodes.InvalidCommand);
            var error = People.RenamePerson(context.State.People, personId.Value, Names.NormalizeName(rename.Name));
            if (error != null) return Structure.Reject(error);
            return Structure.Accept();
        }
    }
}
