using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>
    /// Port of events/decisions.test.ts. The C# step changes its input in place, so a balance TS reads
    /// from the input after a step is read before the step here.
    /// </summary>
    public class DecisionsTests
    {
        private const double Ransom = 300_000;
        private const double FireOpenStep = 100;
        private const double FireDeadlineStep = FireOpenStep + Balance.DecisionDeadlineSteps;
        private const int DeadlineSteps = (int)Balance.DecisionDeadlineSteps;

        private static StepContext WithContext(TowerState state) => new StepContext(state);

        private static (TowerState State, string Id) TowerWithFire()
        {
            var tower = State.CreateTower(1);
            tower.Step = FireOpenStep;
            return (tower, Decisions.OpenFire(WithContext(tower), 5)!.Id);
        }

        private static (TowerState State, string Id) TowerWithBomb()
        {
            var tower = State.CreateTower(1);
            return (tower, Decisions.OpenBombThreat(WithContext(tower), Ransom, new BombCell { X = 0, Level = 2 })!.Id);
        }

        private static QueuedCommand Answer(string eventId, string choice, string id = "c1") =>
            new QueuedCommand { Id = id, Command = new AnswerEventCommand { EventId = eventId, Choice = choice } };

        private static StepResult Run(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps) => Step.Run(state, commands, steps);

        private static StepResult Run(TowerState state, int steps) => Step.Run(state, new QueuedCommand[0], steps);

        private static string Json(object? value) => TestJson.Canonical(value);

        [Fact(DisplayName = "takes an id from nextId, lists options with the default last and a deadline an hour on")]
        public void OpensFire()
        {
            var tower = State.CreateTower(1);
            tower.Step = 500;
            tower.NextId = 7;
            var context = WithContext(tower);
            var fire = Decisions.OpenFire(context, 5);
            Assert.Equal(
                Json(new
                {
                    kind = "fire",
                    id = "e7",
                    startStep = 500,
                    level = 5,
                    levels = new { },
                    guards = new { },
                    decision = new
                    {
                        openStep = 500,
                        deadlineStep = 860,
                        options = new[] { "helicopter", "burn" },
                        defaultChoice = "burn",
                        choice = (string?)null,
                    },
                }),
                Json(fire));
            Assert.Equal(8, tower.NextId);
            Assert.Equal(
                Json(new[]
                {
                    new { type = "decisionOpened", step = 500, eventId = "e7", kind = "fire", deadlineStep = 860, options = new[] { "helicopter", "burn" } },
                }),
                Json(context.Events));
        }

        [Fact(DisplayName = "gives the bomb pay and refuse, refuse by default")]
        public void BombOptions()
        {
            var (state, _) = TowerWithBomb();
            var decision = state.ActiveEvents[0].Decision;
            Assert.Equal(new List<string> { "pay", "refuse" }, decision.Options);
            Assert.Equal("refuse", decision.DefaultChoice);
        }

        [Fact(DisplayName = "keeps a single disaster active at a time")]
        public void SingleDisaster()
        {
            var (state, _) = TowerWithBomb();
            var context = WithContext(state);
            Assert.Null(Decisions.OpenFire(context, 5));
            Assert.Null(Decisions.OpenBombThreat(context, Ransom, new BombCell { X = 0, Level = 2 }));
            Assert.Single(state.ActiveEvents);
            Assert.Empty(context.Events);
        }

        [Fact(DisplayName = "accepts an answer at once, closes the decision and charges the helicopter")]
        public void HelicopterAnswer()
        {
            var (tower, id) = TowerWithFire();
            var money = tower.Money;
            var result = Run(tower, new[] { Answer(id, "helicopter") }, 0);
            var only = Assert.Single(result.Results);
            Assert.Equal("c1", only.Id);
            Assert.True(only.Ok);
            Assert.Equal(FireOpenStep, only.Step);
            Assert.Equal(Balance.HelicopterCost, only.Cost);
            Assert.Equal(0, only.Refund);
            Assert.Equal(
                Json(new[] { new { type = "decisionClosed", step = FireOpenStep, commandId = "c1", eventId = id, choice = "helicopter" } }),
                Json(result.Events));
            Assert.Equal("helicopter", result.State.ActiveEvents[0].Decision.Choice);
            Assert.Equal(new List<string> { id }, result.State.ClosedDecisions);
            Assert.Equal(money - Balance.HelicopterCost, result.State.Money);
            Assert.Equal(-Balance.HelicopterCost, result.State.Ledger.CurrentWeek["events"].Expense);
        }

        [Fact(DisplayName = "accepts an answer one step before the deadline")]
        public void OneStepBeforeDeadline()
        {
            var (tower, id) = TowerWithFire();
            var late = Run(tower, DeadlineSteps - 1).State;
            Assert.True(Run(late, new[] { Answer(id, "burn") }, 0).Results[0].Ok);
        }

        [Fact(DisplayName = "rejects an answer at the deadline step with EVENT_EXPIRED")]
        public void AtDeadline()
        {
            var (tower, id) = TowerWithFire();
            var due = Run(tower, DeadlineSteps).State;
            var result = Run(due, new[] { Answer(id, "helicopter") }, 0).Results[0];
            Assert.False(result.Ok);
            Assert.Equal("EVENT_EXPIRED", result.Error);
        }

        [Fact(DisplayName = "checks the deadline step itself, not only whether the deadline already ran")]
        public void DeadlineStepItself()
        {
            var (tower, id) = TowerWithFire();
            tower.Step = FireDeadlineStep;
            Assert.Equal("EVENT_EXPIRED", Run(tower, new[] { Answer(id, "helicopter") }, 0).Results[0].Error);
        }

        [Fact(DisplayName = "rejects a second answer to the same decision")]
        public void SecondAnswer()
        {
            var (tower, id) = TowerWithFire();
            var money = tower.Money;
            var result = Run(tower, new[] { Answer(id, "burn"), Answer(id, "helicopter", "c2") }, 0);
            Assert.False(result.Results[1].Ok);
            Assert.Equal("EVENT_EXPIRED", result.Results[1].Error);
            Assert.Equal(money, result.State.Money);
        }

        [Fact(DisplayName = "rejects a choice the decision does not offer")]
        public void InvalidChoice()
        {
            var (tower, id) = TowerWithFire();
            var result = Run(tower, new[] { Answer(id, "pay") }, 0);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("INVALID_CHOICE", result.Results[0].Error);
            Assert.Null(result.State.ActiveEvents[0].Decision.Choice);
        }

        [Fact(DisplayName = "rejects an id that is neither open nor recently closed")]
        public void UnknownId()
        {
            var (tower, _) = TowerWithFire();
            Assert.Equal("UNKNOWN_ENTITY", Run(tower, new[] { Answer("e999", "burn") }, 0).Results[0].Error);
        }

        [Fact(DisplayName = "reports an unknown or expired id before a bad choice")]
        public void UnknownBeforeBadChoice()
        {
            var (tower, id) = TowerWithFire();
            var closed = Run(tower, new[] { Answer(id, "burn") }, 0).State;
            var results = Run(closed, new[] { Answer("e999", "nope"), Answer(id, "nope", "c2") }, 0).Results;
            Assert.Equal(new[] { "UNKNOWN_ENTITY", "EVENT_EXPIRED" }, results.Select(result => result.Ok ? "ok" : result.Error).ToArray());
        }

        [Fact(DisplayName = "rejects a malformed command")]
        public void Malformed()
        {
            var command = new QueuedCommand { Id = "c1", Command = new AnswerEventCommand { EventId = null!, Choice = "pay" } };
            Assert.Equal("INVALID_COMMAND", Run(State.CreateTower(1), new[] { command }, 0).Results[0].Error);
        }

        [Theory(DisplayName = "lets the ransom be paid with a balance of")]
        [InlineData(0)]
        [InlineData(-50_000)]
        public void RansomWithLowBalance(double balance)
        {
            var (tower, id) = TowerWithBomb();
            tower.Money = balance;
            var result = Run(tower, new[] { Answer(id, "pay") }, 0);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(Ransom, result.Results[0].Cost);
            Assert.Equal(balance - Ransom, result.State.Money);
            Assert.Equal(-Ransom, result.State.Ledger.CurrentWeek["events"].Expense);
        }

        [Fact(DisplayName = "charges nothing for refuse")]
        public void RefuseIsFree()
        {
            var (tower, id) = TowerWithBomb();
            var money = tower.Money;
            var result = Run(tower, new[] { Answer(id, "refuse") }, 0);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(0, result.Results[0].Cost);
            Assert.Equal(money, result.State.Money);
        }

        [Fact(DisplayName = "closes with the default at the deadline and posts the default notice")]
        public void DefaultAtDeadline()
        {
            var (tower, id) = TowerWithFire();
            var money = tower.Money;
            var result = Run(tower, DeadlineSteps);
            Assert.Equal(
                Json(new object[]
                {
                    new { type = "decisionClosed", step = FireDeadlineStep, eventId = id, choice = "burn" },
                    new { type = "news", step = FireDeadlineStep, key = "news.decisionDefault", unitId = (string?)null, @params = new { option = "burn" } },
                }),
                Json(result.Events));
            Assert.Equal("burn", result.State.ActiveEvents[0].Decision.Choice);
            Assert.Equal(new List<string> { id }, result.State.ClosedDecisions);
            Assert.Equal(money, result.State.Money);
        }

        [Fact(DisplayName = "does nothing one step before the deadline")]
        public void NothingBeforeDeadline()
        {
            var (tower, _) = TowerWithFire();
            var result = Run(tower, DeadlineSteps - 1);
            Assert.Empty(result.Events);
            Assert.Null(result.State.ActiveEvents[0].Decision.Choice);
        }

        [Fact(DisplayName = "leaves an answered decision alone")]
        public void AnsweredLeftAlone()
        {
            var (tower, id) = TowerWithFire();
            var result = Run(tower, new[] { Answer(id, "helicopter") }, DeadlineSteps);
            Assert.Equal(2, result.Events.Count);
            var closed = Assert.IsType<DecisionClosedEvent>(result.Events[0]);
            Assert.Equal("c1", closed.CommandId);
            Assert.Equal("helicopter", closed.Choice);
            Assert.Equal("news.fireHelicopter", Assert.IsType<NewsEvent>(result.Events[1]).Key);
            Assert.Equal(new List<string> { id }, result.State.ClosedDecisions);
        }

        [Fact(DisplayName = "does not move while the tower is paused")]
        public void PausedTower()
        {
            var (tower, id) = TowerWithFire();
            var paused = tower;
            for (var poll = 0; poll < 5; poll++) paused = Run(paused, 0).State;
            Assert.Equal(FireOpenStep, paused.Step);
            Assert.Equal(FireDeadlineStep, paused.ActiveEvents[0].Decision.DeadlineStep);
            var resumed = Run(paused, DeadlineSteps - 1).State;
            Assert.True(Run(resumed, new[] { Answer(id, "burn") }, 0).Results[0].Ok);
        }

        [Fact(DisplayName = "closes the open decision with its default, at no cost and without the default notice")]
        public void DisasterEndsFirst()
        {
            var (tower, id) = TowerWithFire();
            var money = tower.Money;
            var context = WithContext(tower);
            Decisions.EndDisaster(context, id);
            Assert.Equal(
                Json(new[] { new { type = "decisionClosed", step = FireOpenStep, eventId = id, choice = "burn" } }),
                Json(context.Events));
            Assert.Empty(tower.ActiveEvents);
            Assert.Equal(new List<string> { id }, tower.ClosedDecisions);
            Assert.Equal(money, tower.Money);
        }

        [Fact(DisplayName = "only removes the event when its decision was already answered")]
        public void AnsweredThenEnded()
        {
            var (tower, id) = TowerWithFire();
            var answered = Run(tower, new[] { Answer(id, "burn") }, 0).State;
            var context = WithContext(answered);
            Decisions.EndDisaster(context, id);
            Assert.Empty(context.Events);
            Assert.Empty(answered.ActiveEvents);
            Assert.Equal(new List<string> { id }, answered.ClosedDecisions);
        }

        [Fact(DisplayName = "frees the slot for the next disaster")]
        public void FreesTheSlot()
        {
            var (tower, id) = TowerWithFire();
            Decisions.EndDisaster(WithContext(tower), id);
            Assert.NotNull(Decisions.OpenBombThreat(WithContext(tower), Ransom, new BombCell { X = 0, Level = 2 }));
        }

        private static (TowerState State, List<string> Ids) CloseDecisions(int count)
        {
            var tower = State.CreateTower(1);
            var ids = new List<string>();
            for (var index = 0; index < count; index++)
            {
                var fire = Decisions.OpenFire(WithContext(tower), 5)!;
                ids.Add(fire.Id);
                tower = Run(tower, new[] { Answer(fire.Id, "burn") }, 0).State;
                Decisions.EndDisaster(WithContext(tower), fire.Id);
            }
            return (tower, ids);
        }

        [Fact(DisplayName = "keeps the last ones, newest last, and an answer to them has expired")]
        public void KeepsTheLast()
        {
            var (state, ids) = CloseDecisions((int)Balance.ClosedDecisionsKept);
            Assert.Equal(ids, state.ClosedDecisions);
            Assert.Equal("EVENT_EXPIRED", Run(state, new[] { Answer(state.ClosedDecisions[0], "burn") }, 0).Results[0].Error);
        }

        [Fact(DisplayName = "drops the oldest when one more closes, and that id is then unknown")]
        public void DropsTheOldest()
        {
            var (state, ids) = CloseDecisions((int)Balance.ClosedDecisionsKept + 1);
            var oldest = ids[0];
            Assert.Equal(ids.Skip(1).ToList(), state.ClosedDecisions);
            Assert.Equal("UNKNOWN_ENTITY", Run(state, new[] { Answer(oldest, "burn") }, 0).Results[0].Error);
        }

        [Fact(DisplayName = "gives the same ids, events and state for the same seed and commands")]
        public void Deterministic()
        {
            (List<string> Ids, string Events, string Hash) Play()
            {
                var tower = State.CreateTower(42);
                var fire = Decisions.OpenFire(WithContext(tower), 5)!;
                var answered = Run(tower, new[] { Answer(fire.Id, "helicopter") }, 10);
                Decisions.EndDisaster(WithContext(answered.State), fire.Id);
                var bomb = Decisions.OpenBombThreat(WithContext(answered.State), Ransom, new BombCell { X = 0, Level = 2 })!;
                var run = Run(answered.State, DeadlineSteps);
                return (new List<string> { fire.Id, bomb.Id }, JsonConvert.SerializeObject(run.Events, Serialization.Settings), Hash.HashState(run.State));
            }
            var first = Play();
            var second = Play();
            Assert.Equal(first.Ids, second.Ids);
            Assert.Equal(first.Events, second.Events);
            Assert.Equal(first.Hash, second.Hash);
            Assert.Equal(new List<string> { "e1", "e2" }, Play().Ids);
        }
    }
}
