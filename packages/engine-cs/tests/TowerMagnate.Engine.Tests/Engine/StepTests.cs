using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>A command whose type no handler knows, as a malformed command from the network.</summary>
    internal sealed class UnknownCommand : Command
    {
        public UnknownCommand(string type) : base(type) { }
    }

    // Dropped from step.test.ts: "never mutates the input state". From step-isolation.test.ts: every
    // test, since each checks that the state given to step is left unchanged, or that a returned state
    // shares unchanged units with its input. The C# step mutates the state passed in (spec, "Calls
    // made during review"). The transport graph tests of step-graph.test.ts are in StepGraphTests.cs.
    public class StepTests
    {
        private static readonly EngineRules TestRules = new EngineRules(
            new Dictionary<string, CommandHandler>
            {
                ["buildFloor"] = (context, command) =>
                {
                    var floor = (BuildFloorCommand)command;
                    if (floor.X1 < floor.X0) return CommandOutcome.Rejected("OUT_OF_BOUNDS");
                    context.State.NextId += floor.X1 - floor.X0 + 1;
                    return CommandOutcome.Accepted(500 * (floor.X1 - floor.X0 + 1), 0, new List<EngineEvent>());
                },
            },
            new SimulationSystem[]
            {
                context =>
                {
                    if (Rng.Chance(context.State.Rng, 0.01)) context.State.NextId += 1;
                },
            });

        private static readonly Engine TestEngine = Step.CreateEngine(TestRules);

        private static QueuedCommand Floor(string id, double x0, double x1) =>
            new QueuedCommand { Id = id, Command = new BuildFloorCommand { Level = 2, X0 = x0, X1 = x1 } };

        private static QueuedCommand[] None => Array.Empty<QueuedCommand>();

        [Fact(DisplayName = "advances the step counter by the requested count")]
        public void AdvancesTheStepCounter()
        {
            Assert.Equal(0, Step.TowerEngine.Step(State.CreateTower(1), None, 0).State.Step);
            Assert.Equal(1, Step.TowerEngine.Step(State.CreateTower(1), None, 1).State.Step);
            Assert.Equal(250, Step.TowerEngine.Step(State.CreateTower(1), None, 250).State.Step);
        }

        [Fact(DisplayName = "gives the same result for the same state, commands and step count")]
        public void SameResultForSameInput()
        {
            var commands = new[] { Floor("c1", 0, 9), Floor("c2", 5, 1), Floor("c3", 10, 12) };
            var first = TestEngine.Step(State.CreateTower(2026), commands, (int)Clock.StepsPerDay);
            var second = TestEngine.Step(State.CreateTower(2026), commands, (int)Clock.StepsPerDay);
            Assert.Equal(Hash.HashState(first.State), Hash.HashState(second.State));
            TestJson.AssertEqual(first, second);
        }

        [Fact(DisplayName = "diverges for a different seed")]
        public void DivergesForADifferentSeed()
        {
            var first = TestEngine.RunDays(State.CreateTower(1), 1);
            var second = TestEngine.RunDays(State.CreateTower(2), 1);
            Assert.NotEqual(Hash.HashState(first.State), Hash.HashState(second.State));
        }

        [Fact(DisplayName = "gives the same state whether run in one call or many")]
        public void OneCallOrMany()
        {
            var inOneCall = TestEngine.Step(State.CreateTower(7), None, 1000).State;
            var inSmallCalls = State.CreateTower(7);
            for (var call = 0; call < 1000; call++) inSmallCalls = TestEngine.Step(inSmallCalls, None, 1).State;
            Assert.Equal(Hash.HashState(inOneCall), Hash.HashState(inSmallCalls));
        }

        [Fact(DisplayName = "survives a JSON round trip between calls")]
        public void SurvivesAJsonRoundTrip()
        {
            var halfway = TestEngine.Step(State.CreateTower(3), None, 500).State;
            var restored = Serialization.DeserializeState(Serialization.SerializeState(halfway));
            Assert.Equal(
                Hash.HashState(TestEngine.Step(State.CreateTower(3), None, 1000).State),
                Hash.HashState(TestEngine.Step(restored, None, 500).State));
        }

        [Fact(DisplayName = "returns one result per command, in order, stamped with the current step")]
        public void OneResultPerCommand()
        {
            var tower = TestEngine.Step(State.CreateTower(1), None, 30).State;
            var results = TestEngine.Step(tower, new[] { Floor("a", 0, 1), Floor("b", 3, 2) }, 5).Results;
            TestJson.AssertEqual(
                new[]
                {
                    CommandResult.Accepted("a", 30, 1000, 0),
                    CommandResult.Rejected("b", 30, "OUT_OF_BOUNDS"),
                },
                results);
            Assert.Equal(
                "[{\"id\":\"a\",\"ok\":true,\"step\":30,\"cost\":1000,\"refund\":0},{\"id\":\"b\",\"ok\":false,\"step\":30,\"error\":\"OUT_OF_BOUNDS\"}]",
                Newtonsoft.Json.JsonConvert.SerializeObject(results, Serialization.Settings));
        }

        [Fact(DisplayName = "applies commands in order before simulating, each seeing the previous one")]
        public void AppliesCommandsInOrder()
        {
            var tower = State.CreateTower(1);
            var nextIdBefore = tower.NextId;
            var state = TestEngine.Step(tower, new[] { Floor("a", 0, 1), Floor("b", 0, 2) }, 0).State;
            Assert.Equal(nextIdBefore + 2 + 3, state.NextId);
        }

        [Fact(DisplayName = "leaves the state untouched by a rejected command")]
        public void RejectedCommandLeavesStateUntouched()
        {
            var tower = State.CreateTower(1);
            var state = TestEngine.Step(tower, new[] { Floor("bad", 4, 0) }, 0).State;
            TestJson.AssertEqual(State.CreateTower(1), state);
        }

        [Fact(DisplayName = "rejects a command that has no handler")]
        public void RejectsACommandWithoutHandler()
        {
            var queued = new QueuedCommand { Id = "c1", Command = new UnknownCommand("danceOnRoof") };
            var result = Step.TowerEngine.Step(State.CreateTower(1), new[] { queued }, 0);
            TestJson.AssertEqual(new[] { CommandResult.Rejected("c1", 0, "INVALID_COMMAND") }, result.Results);
            TestJson.AssertEqual(State.CreateTower(1), result.State);
        }

        // The TS cases "a command without a type", "an inherited property as type" and "an array" have
        // no C# form: a Command always has a string type, a Dictionary has no inherited keys, and an
        // array is not a Command. A null type and a null command stand in for the first.
        private static void AssertRejectedAsInvalid(Command? command)
        {
            var tower = State.CreateTower(1);
            var before = Hash.HashState(tower);
            var malformed = new QueuedCommand { Id = "m1", Command = command! };
            var result = TestEngine.Step(tower, new[] { malformed }, 0);
            TestJson.AssertEqual(new[] { CommandResult.Rejected("m1", 0, "INVALID_COMMAND") }, result.Results);
            Assert.Equal(before, Hash.HashState(result.State));
            Assert.Empty(result.Events);
        }

        [Fact(DisplayName = "rejects a null command as INVALID_COMMAND without changing the state")]
        public void RejectsANullCommand() => AssertRejectedAsInvalid(null);

        [Fact(DisplayName = "rejects a command without a type as INVALID_COMMAND without changing the state")]
        public void RejectsACommandWithoutType() => AssertRejectedAsInvalid(new UnknownCommand(null!));

        [Fact(DisplayName = "rejects an unknown type as INVALID_COMMAND without changing the state")]
        public void RejectsAnUnknownType() => AssertRejectedAsInvalid(new UnknownCommand("launchRocket"));

        [Fact(DisplayName = "rejects an inherited property as type as INVALID_COMMAND without changing the state")]
        public void RejectsAnInheritedPropertyAsType() => AssertRejectedAsInvalid(new UnknownCommand("toString"));

        [Fact(DisplayName = "keeps going after a rejected command")]
        public void KeepsGoingAfterARejectedCommand()
        {
            var malformed = new QueuedCommand { Id = "m1", Command = new UnknownCommand("nope") };
            var results = TestEngine.Step(State.CreateTower(1), new[] { malformed, Floor("ok", 0, 1) }, 0).Results;
            Assert.Equal(new[] { false, true }, results.Select(result => result.Ok));
        }

        [Fact(DisplayName = "discards what a rejecting handler changed before it rejected")]
        public void DiscardsWhatARejectingHandlerChanged()
        {
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>
                {
                    ["buildFloor"] = (context, _) =>
                    {
                        context.State.NextId += 100;
                        return CommandOutcome.Rejected("NO_SUPPORT");
                    },
                },
                Array.Empty<SimulationSystem>()));
            var tower = State.CreateTower(1);
            var before = Hash.HashState(tower);
            var result = engine.Step(tower, new[] { Floor("c1", 0, 1) }, 0);
            Assert.False(result.Results[0].Ok);
            Assert.Equal("NO_SUPPORT", result.Results[0].Error);
            Assert.Equal(before, Hash.HashState(result.State));
        }

        private static readonly Engine RenameEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>
            {
                ["renameUnit"] = (_, command) =>
                {
                    var rename = (RenameUnitCommand)command;
                    return CommandOutcome.Accepted(0, 0, new List<EngineEvent>
                    {
                        new UnitRenamedEvent { UnitId = rename.UnitId, Name = rename.Name },
                    });
                },
            },
            Array.Empty<SimulationSystem>()));

        [Fact(DisplayName = "stamps command events with the step and the command id")]
        public void StampsCommandEvents()
        {
            var tower = Step.TowerEngine.Step(State.CreateTower(1), None, 12).State;
            var command = new QueuedCommand { Id = "r7", Command = new RenameUnitCommand { UnitId = "u1", Name = "A" } };
            var events = RenameEngine.Step(tower, new[] { command }, 3).Events;
            Assert.Equal(
                "[{\"commandId\":\"r7\",\"name\":\"A\",\"step\":12,\"type\":\"unitRenamed\",\"unitId\":\"u1\"}]",
                TestJson.Canonical(events));
        }

        [Fact(DisplayName = "rejects a negative or fractional step count")]
        public void RejectsANegativeStepCount()
        {
            // A fractional count cannot be passed: the C# step count is an int.
            Assert.Throws<ArgumentOutOfRangeException>(() => Step.TowerEngine.Step(State.CreateTower(1), None, -1));
        }

        // In-place checks, C# only: the step works on the state it is given, so these pin down where
        // the TS copy mattered.

        [Fact(DisplayName = "returns the state it was given, changed in place, even after a command succeeds")]
        public void ReturnsTheGivenState()
        {
            var tower = State.CreateTower(1);
            var result = TestEngine.Step(tower, new[] { Floor("a", 0, 1), Floor("bad", 4, 0) }, 10);
            Assert.Same(tower, result.State);
            Assert.Equal(10, tower.Step);
        }

        [Fact(DisplayName = "keeps the changes of a successful command when a later one is rejected")]
        public void KeepsEarlierCommandWhenLaterRejected()
        {
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>
                {
                    ["buildFloor"] = (context, command) =>
                    {
                        context.State.NextId += 10;
                        context.State.Grid.MainLobbyHeight = 2;
                        return ((BuildFloorCommand)command).X0 == 0
                            ? CommandOutcome.Accepted(0, 0, new List<EngineEvent>())
                            : CommandOutcome.Rejected("NO_SUPPORT");
                    },
                },
                Array.Empty<SimulationSystem>()));
            var tower = State.CreateTower(1);
            var expected = State.CreateTower(1);
            expected.NextId += 10;
            expected.Grid.MainLobbyHeight = 2;
            var result = engine.Step(tower, new[] { Floor("ok", 0, 1), Floor("bad", 1, 1) }, 0);
            Assert.Equal(new[] { true, false }, result.Results.Select(r => r.Ok));
            TestJson.AssertEqual(expected, result.State);
        }

        [Fact(DisplayName = "stamps each command's events with its own id")]
        public void StampsEventsPerCommand()
        {
            var tower = State.CreateTower(1);
            var commands = new[]
            {
                new QueuedCommand { Id = "r1", Command = new RenameUnitCommand { UnitId = "u1", Name = "A" } },
                new QueuedCommand { Id = "r2", Command = new RenameUnitCommand { UnitId = "u2", Name = "B" } },
            };
            var events = RenameEngine.Step(tower, commands, 0).Events.Cast<UnitRenamedEvent>().ToList();
            Assert.Equal(new[] { "r1", "r2" }, events.Select(e => e.CommandId));
            Assert.Equal(new[] { "u1", "u2" }, events.Select(e => e.UnitId));
        }

        [Fact(DisplayName = "reports a negative balance caused by a command once, against the balance before it")]
        public void BalanceNewsAfterCommand()
        {
            var engine = Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>
                {
                    ["takeLoan"] = (context, _) =>
                    {
                        context.State.Money -= 100;
                        return CommandOutcome.Accepted(0, 0, new List<EngineEvent>());
                    },
                },
                Array.Empty<SimulationSystem>()));
            var tower = State.CreateTower(1);
            tower.Money = 50;
            var take = new QueuedCommand { Id = "t1", Command = new TakeLoanCommand { Amount = 0 } };
            var result = engine.Step(tower, new[] { take }, 0);
            var news = Assert.IsType<NewsEvent>(Assert.Single(result.Events));
            Assert.Equal("news.balanceNegative", news.Key);
            Assert.Equal("t1", news.CommandId);
            Assert.Single(result.State.Notices);
        }

        [Fact(DisplayName = "holds the clock while a new rating waits for the player")]
        public void HoldsTheClockWhileStarsPending()
        {
            var tower = State.CreateTower(1);
            tower.StarsPending = true;
            Assert.Equal(0, TestEngine.Step(tower, None, 50).State.Step);
        }

        [Fact(DisplayName = "lists the tower systems by name, scheduler first")]
        public void NamedTowerSystems()
        {
            Assert.Equal(
                new[]
                {
                    "scheduler (plans, rolls, payouts)", "leases", "hotels", "condos", "daily grades", "trek", "prospects",
                    "couriers", "office routine", "venue staff", "resident routine", "hotel guests", "housekeeping", "police",
                    "construction", "cleaning", "doctors", "customers", "weddings", "elevators", "heat", "children",
                    "scheduler (star check)", "star promotion", "milestones", "contracts", "requests", "events",
                },
                Step.NamedTowerSystems.Select(named => named.Name));
            Assert.Equal(Step.NamedTowerSystems.Select(named => named.System), Step.TowerSystems);
        }

        // Supplementary: the names TS namedTowerSystems gives, written to fixtures/catalog.json by
        // scripts/engine-cs/state-fixtures.ts, so a change to step.ts shows up here.
        [Fact(DisplayName = "has every system of step.ts namedTowerSystems, in the same order")]
        public void SystemNamesMatchTypeScript()
        {
            var text = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures", "catalog.json"));
            var expected = Newtonsoft.Json.Linq.JObject.Parse(text)["towerSystemNames"]!.Select(name => (string)name!).ToList();
            Assert.Equal(28, expected.Count);
            Assert.Equal(expected, Step.NamedTowerSystems.Select(named => named.Name));
        }

        /// <summary>A hook name with its trailing hour, minute or unit type dropped, for the hook families.</summary>
        private static string FamilyOf(string name)
        {
            foreach (var prefix in new[] { "venue-payout-", "prospect-rolls-", "prospect-lease-rolls-", "courier-block-" })
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal)) return prefix + "*";
            }
            return name;
        }

        // Supplementary: the order of the hooks in the scheduler list of step.ts, with each family of
        // generated hooks (one per hour, minute or venue type) as one entry.
        [Fact(DisplayName = "schedules the hooks in the order of step.ts")]
        public void HookOrderMatchesTypeScript()
        {
            var families = new List<string>();
            foreach (var hook in Step.TowerHooks)
            {
                var family = FamilyOf(hook.Name);
                if (families.Count == 0 || families[families.Count - 1] != family) families.Add(family);
            }
            Assert.Equal(
                new[]
                {
                    "venue-switch", "infestation-check", "ledger-week-roll", "ledger-day-roll", "trip-night-reset",
                    "weekly-upkeep", "loan-interest", "venue-payout-*", "cinema-film-news", "office-worker-plans",
                    "venue-staff-plans", "resident-plans", "hotel-guest-plans", "hotel-guest-night", "prospect-rolls-*",
                    "prospect-lease-rolls-*", "prospect-night-leave", "courier-block-*", "vip-booking",
                    "hotel-booking-rolls", "hotel-party-give-up", "venue-customers", "customer-night-leave",
                    "wedding-attempt", "maid-arrival", "police-roster", "stress-causes-fade", "construction-end",
                    "morning-report", "reputation", "contracts", "awards", "data-centers", "rooftop", "requests",
                    "story-daily", "story-arrival",
                },
                families);
            Assert.Equal(
                new[] { "courier-block-630", "courier-block-660" },
                Step.TowerHooks.Select(hook => hook.Name).Where(name => name.StartsWith("courier-block-", StringComparison.Ordinal)).Take(2));
            Assert.Equal("courier-block-1140", Step.TowerHooks.Select(hook => hook.Name).Last(name => name.StartsWith("courier-block-", StringComparison.Ordinal)));
        }
    }

    public class RunDaysTests
    {
        [Fact(DisplayName = "advances exactly 8640 steps per day")]
        public void AdvancesOneDay() => Assert.Equal(8640, Step.RunDays(State.CreateTower(1), 1).State.Step);

        [Fact(DisplayName = "advances 60480 steps in seven days")]
        public void AdvancesSevenDays() => Assert.Equal(60_480, Step.RunDays(State.CreateTower(1), 7).State.Step);

        [Fact(DisplayName = "continues from the current step")]
        public void ContinuesFromTheCurrentStep()
        {
            var afterOneDay = Step.RunDays(State.CreateTower(1), 1).State;
            Assert.Equal(3 * Clock.StepsPerDay, Step.RunDays(afterOneDay, 2).State.Step);
        }

        [Fact(DisplayName = "rejects a negative or fractional day count")]
        public void RejectsANegativeDayCount()
        {
            // A fractional count cannot be passed: the C# day count is an int.
            Assert.Throws<ArgumentOutOfRangeException>(() => Step.RunDays(State.CreateTower(1), -1));
        }

        [Fact(DisplayName = "runs an empty-tower day in under 50 ms", Skip = "needs Task 17: timing is measured in the benchmark program, the only place Stopwatch is allowed")]
        public void RunsAnEmptyDayQuickly() { }
    }
}
