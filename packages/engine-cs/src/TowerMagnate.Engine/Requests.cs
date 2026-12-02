using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of requests.ts.</summary>
    public static class Requests
    {
        private const double RequestSalt = 0x72657175;

        private static double CountUnits(TowerState state, string type)
        {
            double count = 0;
            foreach (var unit in state.Units.Values) if (unit.Type == type) count += 1;
            return count;
        }

        /// <summary>Whether the tower is in the shape a rule asks about and lacks what it wants.</summary>
        private static bool RuleApplies(TowerState state, RequestRule rule) =>
            state.Stars >= rule.MinStars &&
            CountUnits(state, rule.Wants) == 0 &&
            CountUnits(state, rule.When.Type) >= rule.When.AtLeast;

        /// <summary>Someone of the asking kind who is in the tower now, picked by a hash; null when nobody is.</summary>
        private static double? AskerOf(TowerState state, RequestRule rule, double salt)
        {
            double kind = Array.IndexOf(Shared.People.PersonKinds, rule.Asker);
            var pool = state.People;
            var candidates = new List<double>();
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (pool.Kind[slot] == kind) candidates.Add(pool.Id[slot]);
            }
            if (candidates.Count == 0) return null;
            return candidates[(int)(salt % candidates.Count)];
        }

        /// <summary>
        /// Every day at 08:00 requests past their deadline are dropped, then, while fewer than
        /// REQUESTS_OPEN are open, one person asks for a unit the tower lacks. The pick uses a hash of the
        /// day, never the simulation's random stream.
        /// </summary>
        public static readonly ScheduledHook RequestsHook = new ScheduledHook(
            "requests",
            HookSchedule.EveryDay(8, 0),
            (context, occurrence) =>
            {
                var state = context.State;
                var progress = Milestones.ProgressOf(state);
                var open = (progress.Requests ?? new List<PersonRequest>()).Where(request => request.DeadlineStep > state.Step).ToList();
                progress.Requests = open;
                if (open.Count >= Shared.Progress.RequestsOpen) return;
                var wanted = new HashSet<string>(open.Select(request => request.Wants), StringComparer.Ordinal);
                var rules = Shared.Progress.RequestRules.Where(rule => !wanted.Contains(rule.Wants) && RuleApplies(state, rule)).ToList();
                if (rules.Count == 0) return;
                var roll = Couriers.KeyedHash(RequestSalt, occurrence.DayNumber);
                var rule = rules[(int)(roll % rules.Count)];
                var id = progress.NextRequestId ?? 1;
                var request = new PersonRequest
                {
                    Id = id,
                    Wants = rule.Wants,
                    Asker = AskerOf(state, rule, Couriers.KeyedHash(RequestSalt, occurrence.DayNumber, 1)),
                    Segment = rule.Segment,
                    DeadlineStep = state.Step + Shared.Progress.RequestDays * Clock.StepsPerDay,
                };
                progress.NextRequestId = id + 1;
                progress.Requests = new List<PersonRequest>(open) { request };
                context.Events.AddRange(News.EmitNews(state, "news.requestNew"));
            });

        private static bool IsInTower(TowerState state, double person) => state.People.Id.Contains(person);

        /// <summary>
        /// A request whose asker is not in the tower now gets someone else of the same kind who is, so a
        /// balloon stays on screen while people come and go.
        /// </summary>
        private static void RefreshAskers(TowerState state, List<PersonRequest> requests)
        {
            var hour = Math.Floor(state.Step / Calendar.StepsPerHour);
            var changed = false;
            var next = requests.Select(request =>
            {
                if (request.Asker != null && IsInTower(state, request.Asker.Value)) return request;
                var rule = Shared.Progress.RequestRules.FirstOrDefault(candidate => candidate.Wants == request.Wants);
                if (rule == null) return request;
                var asker = AskerOf(state, rule, Couriers.KeyedHash(RequestSalt, request.Id, hour));
                if (asker == request.Asker) return request;
                changed = true;
                return new PersonRequest
                {
                    Id = request.Id,
                    Wants = request.Wants,
                    Asker = asker,
                    Segment = request.Segment,
                    DeadlineStep = request.DeadlineStep,
                };
            }).ToList();
            if (changed) Milestones.ProgressOf(state).Requests = next;
        }

        /// <summary>
        /// Once a game hour, a request whose unit now stands in the tower is met and adds reputation; the
        /// others find an asker in the tower if theirs left.
        /// </summary>
        public static void RequestSystem(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerHour != 0) return;
            var requests = state.Progress?.Requests;
            if (requests == null || requests.Count == 0) return;
            RefreshAskers(state, requests);
            var current = state.Progress?.Requests ?? requests;
            var met = current.Where(request => CountUnits(state, request.Wants) > 0).ToList();
            if (met.Count == 0) return;
            var progress = Milestones.ProgressOf(state);
            progress.Requests = current.Where(request => !met.Contains(request)).ToList();
            progress.RequestsDone = (progress.RequestsDone ?? 0) + met.Count;
            foreach (var request in met) Reputation.AddReputation(state, request.Segment, Shared.Progress.RequestReputation);
            context.Events.AddRange(News.EmitNews(state, "news.requestDone", new NewsTarget { Params = new NoticeParams { N = met.Count } }));
        }
    }
}
