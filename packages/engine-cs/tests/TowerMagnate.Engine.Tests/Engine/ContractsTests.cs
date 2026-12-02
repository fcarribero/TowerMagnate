using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.ProgressNews;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of contracts.test.ts.</summary>
    public class ContractsTests
    {
        private static List<EngineEvent> RunMidnight(TowerState state, double day)
        {
            state.Step = day * Clock.StepsPerDay;
            var context = new StepContext(state);
            Contracts.ContractsHook.Run(context, new HookOccurrence(state.Step, day, 0));
            return context.Events;
        }

        private static List<EngineEvent> RunHour(TowerState state)
        {
            state.Step = Math.Ceiling((state.Step + 1) / 360) * 360;
            var context = new StepContext(state);
            Contracts.ContractSystem(context);
            return context.Events;
        }

        [Fact(DisplayName = "fill the open places at 00:00 with different goals and the same draw for the same day")]
        public void FillOpenPlaces()
        {
            var state = State.CreateTower(1);
            var events = RunMidnight(state, 1);
            var contracts = state.Progress?.Contracts ?? new List<Contract>();
            Assert.Equal((int)Progress.ContractsActive, contracts.Count);
            Assert.Equal((int)Progress.ContractsActive,
                contracts.Select(contract => $"{contract.Kind}:{contract.UnitType ?? ""}").Distinct().Count());
            Assert.All(contracts, contract => Assert.Equal(8 * Clock.StepsPerDay, contract.DeadlineStep));
            Assert.Equal(new List<string> { "news.contractNew" }, NewsKeys(events));

            var again = State.CreateTower(1);
            RunMidnight(again, 1);
            Assert.Equal(JsonConvert.SerializeObject(contracts), JsonConvert.SerializeObject(again.Progress?.Contracts));
        }

        [Fact(DisplayName = "pay the reward and raise the reputation once the target is met")]
        public void PayTheReward()
        {
            var state = State.CreateTower(1);
            var contract = new Contract
            {
                Id = 1,
                Kind = "units",
                UnitType = "office",
                Target = 2,
                Reward = 60_000,
                Segment = "business",
                DeadlineStep = 10 * Clock.StepsPerDay,
            };
            state.Progress = new ProgressState { Contracts = new List<Contract> { contract } };
            state.Units.Set("u1", Units.NewUnit("u1", "office", 10, 2));
            Assert.Equal(1, Contracts.ContractProgress(state, contract));
            Assert.Empty(RunHour(state));

            state.Units.Set("u2", Units.NewUnit("u2", "office", 20, 2));
            var money = state.Money;
            var events = RunHour(state);
            Assert.Equal(money + 60_000, state.Money);
            Assert.Empty(state.Progress.Contracts!);
            Assert.Equal(1, state.Progress.ContractsDone);
            Assert.Equal(54, Reputation.ReputationOf(state, "business"));
            Assert.Equal(new List<string> { "news.contractDone" }, NewsKeys(events));
        }

        [Fact(DisplayName = "end unmet at the deadline and say so")]
        public void EndUnmet()
        {
            var state = State.CreateTower(1);
            RunMidnight(state, 1);
            var events = RunMidnight(state, 8);
            Assert.Contains("news.contractFailed", NewsKeys(events));
            Assert.All(state.Progress!.Contracts!, contract => Assert.True(contract.DeadlineStep > state.Step));
        }

        [Fact(DisplayName = "ask for more than the tower has")]
        public void AskForMore()
        {
            var state = State.CreateTower(1);
            state.Units.Set("u1", Units.NewUnit("u1", "office", 10, 2));
            for (var id = 1; id < 20; id++)
            {
                var contract = Contracts.DrawContract(state, id, 3);
                if (contract != null) Assert.True(Contracts.ContractProgress(state, contract) < contract.Target);
            }
        }
    }
}
