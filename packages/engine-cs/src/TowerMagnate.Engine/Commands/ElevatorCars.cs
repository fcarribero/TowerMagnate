using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of commands/elevator-cars.ts.</summary>
    public static class ElevatorCars
    {
        /// <summary>C-41. A new car waits idle at its home level, which must be inside the shaft.</summary>
        public static CommandOutcome AddCar(CommandContext context, Command command)
        {
            var add = (AddCarCommand)command;
            var homeLevel = add.HomeLevel;
            if (add.ShaftId == null || !Structure.IsInteger(homeLevel)) return Structure.Reject(ErrorCodes.InvalidCommand);
            var state = context.State;
            var balanceError = Structure.NegativeBalanceError(state);
            if (balanceError != null) return Structure.Reject(balanceError);
            if (!state.Shafts.TryGetValue(add.ShaftId, out var shaft)) return Structure.Reject(ErrorCodes.UnknownEntity);
            if (shaft.Cars.Count >= Shafts.MaxCarsPerShaft(shaft.Type)) return Structure.Reject(ErrorCodes.CarLimit);
            if (!Shafts.IsInsideShaft(shaft, homeLevel)) return Structure.Reject(ErrorCodes.OutOfBounds);
            if (shaft.Type == "express" && !Shafts.IsExpressStop(homeLevel)) return Structure.Reject(ErrorCodes.ExpressStopNotAllowed);

            var cost = Shafts.ShaftPrices(shaft.Type).Car;
            var paymentError = Structure.PayForConstruction(state, cost);
            if (paymentError != null) return Structure.Reject(paymentError);
            shaft.Cars.Add(Shafts.IdleCar(homeLevel, cost, state.Step));
            return Structure.Accept(cost);
        }

        /// <summary>C-42 and C-44, in the demolition check order.</summary>
        public static CommandOutcome RemoveCar(CommandContext context, Command command)
        {
            var remove = (RemoveCarCommand)command;
            var carIndex = remove.CarIndex;
            if (remove.ShaftId == null || !Structure.IsInteger(carIndex)) return Structure.Reject(ErrorCodes.InvalidCommand);
            context.State.Shafts.TryGetValue(remove.ShaftId, out var shaft);
            var hasCar = shaft != null && carIndex >= 0 && carIndex < shaft.Cars.Count;
            if (shaft == null || !hasCar) return Structure.Reject(ErrorCodes.NothingToDemolish);
            var index = (int)carIndex;
            if (shaft.Cars[index].Riders.Count > 0) return Structure.Reject(ErrorCodes.ShaftInUse);
            if (shaft.Cars.Count == 1) return Structure.Reject(ErrorCodes.LastCar);
            shaft.Cars.RemoveAt(index);
            return Structure.Accept();
        }
    }
}
