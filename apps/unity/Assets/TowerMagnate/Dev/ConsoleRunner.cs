using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using TowerMagnate.Engine.Shared;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Runs console lines through the host, one at a time: each line waits for its result (a command
    /// result, a query answer, a loaded tower or the steps it asked for) before the next one starts.
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class ConsoleRunner : MonoBehaviour
    {
        const double StepsPerDay = 8640;
        const string NotUntilSaves = " is not available until saves land";

        readonly Queue<string> queue = new Queue<string>();
        TowerBootstrap bootstrap = null!;
        bool busy;
        int lineNumber;
        bool holdUntilRunning;
        /// <summary>Checked on every new frame while a line waits on the tower; returns the line to print once done.</summary>
        Func<RenderFrame, string?>? waiting;

        /// <summary>Every line the runner prints, on the main thread.</summary>
        public event Action<string>? Printed;

        /// <summary>The result of each command the runner submitted, on the main thread.</summary>
        public event Action<CommandResult>? CommandFinished;

        /// <summary>True while a line runs or lines are queued.</summary>
        public bool Busy => busy || queue.Count > 0;

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
        }

        /// <summary>Queues a line. It runs once the lines before it finished.</summary>
        public void Enqueue(string line) => queue.Enqueue(line);

        /// <summary>Queues lines that wait until the first tower is running, such as the -tmConsole script.</summary>
        public void EnqueueAfterStart(IEnumerable<string> lines)
        {
            holdUntilRunning = true;
            foreach (var line in lines) queue.Enqueue(line);
        }

        void Update()
        {
            var frame = bootstrap.Frame;
            if (busy && waiting != null && frame != null)
            {
                var message = waiting(frame);
                if (message != null) Done(message);
            }
            if (holdUntilRunning)
            {
                if (frame == null || frame.Phase != HostPhase.Running) return;
                holdUntilRunning = false;
            }
            while (!busy && queue.Count > 0) Run(queue.Dequeue());
        }

        void Run(string line)
        {
            try
            {
                Execute(line);
            }
            catch (Exception error)
            {
                // A missing dev tower file, for one: the line fails and the next one runs.
                Done("failed: " + error.GetType().Name + ": " + error.Message);
            }
        }

        void Execute(string line)
        {
            Print("> " + line);
            busy = true;
            lineNumber++;
            var host = bootstrap.Host;
            var done = Completion();
            Action<string> failed = reason => done("failed: " + reason);
            switch (ConsoleParser.Parse(line))
            {
                case ConsoleAction.Error error:
                    Done("error: " + error.Message);
                    return;
                case ConsoleAction.Load load:
                    Replace(DevTowers.Load(load.Tower), load.Tower);
                    return;
                case ConsoleAction.NewTower newTower:
                    var seed = newTower.Seed ?? (uint)UnityEngine.Random.Range(1, int.MaxValue);
                    var source = TowerSource.New(seed);
                    // TODO(Task 19): a new tower becomes a server session once saves land.
                    source.LocalOnly = true;
                    Replace(source, "new tower " + seed.ToString(CultureInfo.InvariantCulture));
                    return;
                case ConsoleAction.Play _:
                case ConsoleAction.Login _:
                case ConsoleAction.Logout _:
                case ConsoleAction.Save _:
                case ConsoleAction.ResetLocal _:
                    // TODO(Task 19): StartFlow and the save coordinator take these.
                    Done(FirstWord(line) + NotUntilSaves);
                    return;
                case ConsoleAction.Speed speed:
                    host.SetSpeed(speed.Value);
                    Done("speed " + speed.Value.ToString(CultureInfo.InvariantCulture));
                    return;
                case ConsoleAction.Step step:
                    RunSteps(step.Steps, failed);
                    return;
                case ConsoleAction.Days days:
                    RunSteps((int)(days.Count * StepsPerDay), failed);
                    return;
                case ConsoleAction.Hour hour:
                    RunToHour(hour.Value, failed);
                    return;
                case ConsoleAction.Money money:
                    host.Dev(DevRequest.InfiniteMoney(money.Infinite), failed);
                    // Requests run in order, so the answer comes after the switch.
                    host.Ask(new PopulationAndMoneyQuery(),
                        answer => done("money " + (money.Infinite ? "inf" : "off") + ", now " + answer.Money.ToString("0", CultureInfo.InvariantCulture)),
                        failed);
                    return;
                case ConsoleAction.Cmd cmd:
                    host.SubmitJson(cmd.Json, result =>
                    {
                        CommandFinished?.Invoke(result);
                        done(result.Id + (result.Ok ? " ok" : " rejected: " + result.Error));
                    });
                    return;
                case ConsoleAction.Hash _:
                    host.Ask(new HashQuery(), hash => done("hash " + hash), failed);
                    return;
                case ConsoleAction.Goto _:
                case ConsoleAction.Zoom _:
                    // TODO(Task 12): the camera takes these.
                    Done(FirstWord(line) + " is not available until the camera lands");
                    return;
                default:
                    // Weather and shot have no runner yet.
                    Done(FirstWord(line) + " is not available yet");
                    return;
            }
        }

        void Replace(TowerSource source, string label)
        {
            var epoch = (bootstrap.Frame?.TowerEpoch ?? 0) + 1;
            bootstrap.Host.Replace(source);
            waiting = frame =>
            {
                if (frame.TowerEpoch != epoch) return null;
                if (frame.Phase == HostPhase.Running) return "loaded " + label + " at step " + frame.Step.ToString("0", CultureInfo.InvariantCulture);
                return frame.Phase == HostPhase.Failed ? "failed to load " + label : null;
            };
        }

        void RunSteps(int steps, Action<string> failed)
        {
            var frame = RunningFrame();
            if (frame == null) return;
            bootstrap.Host.Dev(DevRequest.RunSteps(steps), failed);
            // The tower is at least at the frame's step when the request runs, so the target is reached.
            WaitForStep(frame, frame.Step + steps, "ran " + steps.ToString(CultureInfo.InvariantCulture) + " steps");
        }

        void RunToHour(double hour, Action<string> failed)
        {
            var frame = RunningFrame();
            if (frame == null) return;
            if (frame.Save != SaveStatus.LocalOnly)
            {
                Done("hour is for dev towers only");
                return;
            }
            bootstrap.Host.Dev(DevRequest.RunToHour(hour), failed);
            // The same target as DevRequest.RunToHour, from the frame's step.
            var target = Math.Floor(frame.Step / StepsPerDay) * StepsPerDay + Math.Round(hour * StepsPerDay / 24);
            if (target <= frame.Step) target += StepsPerDay;
            WaitForStep(frame, target, "ran to hour " + hour.ToString("0.##", CultureInfo.InvariantCulture));
        }

        RenderFrame? RunningFrame()
        {
            var frame = bootstrap.Frame;
            if (frame != null && frame.Phase == HostPhase.Running) return frame;
            Done("no tower is running");
            return null;
        }

        void WaitForStep(RenderFrame start, double target, string message)
        {
            var epoch = start.TowerEpoch;
            waiting = frame =>
            {
                if (frame.TowerEpoch != epoch) return "stopped waiting: the tower was replaced";
                if (frame.Phase == HostPhase.Failed) return "stopped waiting: the host failed";
                return frame.Step >= target ? message + ", now at step " + frame.Step.ToString("0", CultureInfo.InvariantCulture) : null;
            };
        }

        /// <summary>Finishes the running line once; a late callback for a line already done is dropped.</summary>
        Action<string> Completion()
        {
            var number = lineNumber;
            return message =>
            {
                if (busy && number == lineNumber) Done(message);
            };
        }

        void Done(string message)
        {
            waiting = null;
            busy = false;
            Print(message);
        }

        void Print(string message)
        {
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "console: {0}", message);
            Printed?.Invoke(message);
        }

        static string FirstWord(string line)
        {
            var text = line.Trim();
            var split = text.IndexOfAny(new[] { ' ', '\t' });
            return (split < 0 ? text : text.Substring(0, split)).ToLowerInvariant();
        }
    }
}
