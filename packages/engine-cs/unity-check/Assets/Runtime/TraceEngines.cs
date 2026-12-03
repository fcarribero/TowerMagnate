// The Unity client's EditMode tests compile a copy of this file with nullable checks on; this file is written without them.
#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

/// <summary>
/// The engine variants the trace fixtures name (`engine` in each trace file) and the forced events
/// some of them replay. The one home of these; the Unity client test copies this file.
/// </summary>
public static class TraceEngines
{
    // The scenario's bomb roll (same as VerticalSlice.ForcedBombRoll in the test project).
    private static readonly BombRoll ForcedBombRoll = context =>
    {
        var day = Math.Floor(context.State.Step / Clock.StepsPerDay);
        if (day != 13 || !Bomb.CanOpenBombThreat(context.State)) return;
        Bomb.OpenRandomBombThreat(context);
    };

    public struct ForcedEvent
    {
        public double Step;
        public string Kind;
        public string UnitId;
        public double X;
        public double Level;
    }

    /// <summary>Runs one forced event, as `runForcedEvent` in scripts/engine-cs/traces.ts.</summary>
    private static void RunForcedEvent(StepContext context, ForcedEvent forced)
    {
        var state = context.State;
        switch (forced.Kind)
        {
            case "fire":
                TowerMagnate.Engine.Fire.OpenRandomFire(context);
                return;
            case "bomb":
                if (Decisions.HasActiveDisaster(state)) return;
                var threat = Decisions.OpenBombThreat(context, Balance.BombRansom(state.Stars), new BombCell { X = forced.X, Level = forced.Level });
                if (threat != null) context.Events.AddRange(News.EmitNews(state, "news.bombThreat", new NewsTarget { EventId = threat.Id }));
                return;
            case "wedding":
                Wedding.StartWeddingNow(state);
                return;
            case "infestation":
                Infestation.InfestDirtyRoomNow(context, state.Units[forced.UnitId]);
                return;
            case "sellCondo":
                Condos.SellCondo(context, forced.UnitId);
                return;
            default:
                throw new InvalidOperationException("Unknown forced event " + forced.Kind);
        }
    }

    public static List<ForcedEvent> ForcedEventsOf(JObject root)
    {
        var forced = new List<ForcedEvent>();
        if (!(root["forcedEvents"] is JArray entries)) return forced;
        foreach (var entry in entries)
        {
            var forcedEvent = entry["event"];
            forced.Add(new ForcedEvent
            {
                Step = (double)entry["step"],
                Kind = (string)forcedEvent["kind"],
                UnitId = (string)forcedEvent["unitId"],
                X = (double?)forcedEvent["x"] ?? 0,
                Level = (double?)forcedEvent["level"] ?? 0,
            });
        }
        return forced;
    }

    public static TowerMagnate.Engine.Engine For(string variant, List<ForcedEvent> forced)
    {
        if (variant == "forced-events")
        {
            SimulationSystem forcedSystem = context =>
            {
                foreach (var entry in forced)
                {
                    if (entry.Step == context.State.Step) RunForcedEvent(context, entry);
                }
            };
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Concat(new[] { forcedSystem }).ToList()));
        }
        if (variant == "no-events")
        {
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Where(system => !ReferenceEquals(system, Events.EventsPhase)).ToArray()));
        }
        if (variant == "vertical-slice")
        {
            var sliceEvents = Events.CreateEventsPhase(ForcedBombRoll);
            return EngineApi.CreateEngine(new EngineRules(
                EngineApi.TowerCommandHandlers,
                EngineApi.TowerSystems.Select(system => ReferenceEquals(system, Events.EventsPhase) ? sliceEvents : system).ToList()));
        }
        throw new InvalidOperationException("Unsupported engine variant " + variant);
    }
}
