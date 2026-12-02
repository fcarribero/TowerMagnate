using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/index.ts: the tower's handlers by command type, under the TS keys.</summary>
    public static class Commands
    {
        public static readonly IReadOnlyDictionary<string, CommandHandler> TowerCommandHandlers =
            new Dictionary<string, CommandHandler>(StringComparer.Ordinal)
            {
                ["answerEvent"] = AnswerEvent.Handle,
                ["buildFloor"] = BuildFloor.Handle,
                ["buildLobby"] = BuildLobby.Handle,
                ["buildTransport"] = BuildTransport.Handle,
                ["buildUnit"] = BuildUnit.Handle,
                ["buildShaft"] = BuildShaft.Handle,
                ["resizeShaft"] = BuildShaft.HandleResize,
                ["configureShaft"] = ConfigureShaft.Handle,
                ["setShaftEnabled"] = ConfigureShaft.HandleSetEnabled,
                ["addCar"] = ElevatorCars.AddCar,
                ["removeCar"] = ElevatorCars.RemoveCar,
                ["demolish"] = Demolish.Handle,
                ["renameUnit"] = RenameUnit.Handle,
                ["renamePerson"] = RenamePerson.Handle,
                ["setPrice"] = SetPrice.Handle,
                ["setListed"] = SetListed.Handle,
                ["buyBackCondo"] = BuyBackCondo.Handle,
                ["buyUpgrade"] = BuyUpgrade.Handle,
                ["takeLoan"] = Loans.TakeLoan,
                ["repayLoan"] = Loans.RepayLoan,
                ["setSitePriority"] = SetSitePriority.Handle,
                ["setVenueHours"] = SetVenueHours.Handle,
                ["setVenueEnabled"] = SetVenueHours.HandleEnabled,
                ["changeFilm"] = Films.ChangeFilm,
                ["followPerson"] = FollowPerson.Follow,
                ["unfollowPerson"] = FollowPerson.Unfollow,
                ["acceptStars"] = AcceptStars.Handle,
            };
    }
}
