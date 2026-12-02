using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class CommandRun
    {
        public CommandRun(TowerState state, CommandResult result)
        {
            State = state;
            Result = result;
        }

        public TowerState State { get; }
        public CommandResult Result { get; }
    }

    internal sealed class Accepted
    {
        public Accepted(TowerState state, double spent)
        {
            State = state;
            Spent = spent;
        }

        public TowerState State { get; }
        public double Spent { get; }
    }

    /// <summary>
    /// Port of testing/finish-sites.ts and commands/shaft-test-helpers.ts. The C# step changes the state
    /// it is given, so every helper works on a clone and the tower passed in stays as it was, as in TS.
    /// </summary>
    internal static class CommandTestKit
    {
        /// <summary>A copy of the tower where every construction site is finished, for tests that need the units.</summary>
        public static TowerState FinishSites(TowerState tower)
        {
            var ids = tower.Sites.Keys.ToList();
            if (ids.Count == 0) return tower;
            var copy = tower.Clone();
            foreach (var id in ids) Construction.CompleteSite(copy, id);
            return copy;
        }

        /// <summary>Lobby across the whole site, floors 2 to 101 and basements S1 to S9 under it.</summary>
        public static TowerState FullSiteTower(params PlannedShaft[] shafts) => RoutingTowers.FullSiteTower(shafts);

        /// <summary>Steps a copy of the tower with one command and leaves construction sites unfinished.</summary>
        public static CommandRun RunWithSites(TowerState tower, Command command, string id = "c1")
        {
            var stepped = Step.Run(tower.Clone(), new[] { new QueuedCommand { Id = id, Command = command } }, 0);
            if (stepped.Results.Count != 1) throw new InvalidOperationException("Expected one command result");
            return new CommandRun(stepped.State, stepped.Results[0]);
        }

        /// <summary>Like `Rejection`, for the tests whose TS file does not finish sites.</summary>
        public static string? RejectionWithSites(TowerState tower, Command command)
        {
            var before = Hash.HashState(tower);
            var run = RunWithSites(tower, command);
            Assert.Equal(before, Hash.HashState(run.State));
            return run.Result.Ok ? null : run.Result.Error;
        }

        public static CommandRun Run(TowerState tower, Command command)
        {
            var stepped = Step.Run(tower.Clone(), new[] { new QueuedCommand { Id = "c1", Command = command } }, 0);
            if (stepped.Results.Count != 1) throw new InvalidOperationException("Expected one command result");
            return new CommandRun(FinishSites(stepped.State), stepped.Results[0]);
        }

        /// <summary>Runs a command that must succeed and returns the new state and the money it took.</summary>
        public static Accepted Accept(TowerState tower, Command command)
        {
            var run = Run(tower, command);
            if (!run.Result.Ok) throw new InvalidOperationException("Expected success, got " + run.Result.Error);
            return new Accepted(run.State, tower.Money - run.State.Money);
        }

        /// <summary>Runs a command that must fail without touching the tower, and returns its error code.</summary>
        public static string? Rejection(TowerState tower, Command command)
        {
            var before = Hash.HashState(tower);
            var run = Run(tower, command);
            if (Hash.HashState(run.State) != before) throw new InvalidOperationException("A rejected command changed the tower");
            return run.Result.Ok ? null : run.Result.Error;
        }
    }
}
