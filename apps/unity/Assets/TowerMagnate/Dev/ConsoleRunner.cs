using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using TowerMagnate.Client.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Runs console lines through the host, one at a time: each line waits for its result (a command
    /// result, a query answer, a loaded tower or the steps it asked for) before the next one starts.
    /// A line that has not finished after <see cref="LineTimeoutSeconds"/> fails, and a late answer is dropped.
    /// The -tmConsole lines wait for the first tower, or for the start to end without one (a login is needed).
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class ConsoleRunner : MonoBehaviour
    {
        const double StepsPerDay = 8640;

        readonly Queue<string> queue = new Queue<string>();
        TowerBootstrap bootstrap = null!;
        bool busy;
        int lineNumber;
        bool holdUntilRunning;
        float lineStarted;
        /// <summary>The bootstrap's phase before its last change: a login prompt follows a start, not a logout.</summary>
        ClientPhase lastPhase;
        /// <summary>Checked on every new frame while a line waits on the tower; it finishes the line itself.</summary>
        Action<RenderFrame>? waiting;

        /// <summary>Every line the runner prints, on the main thread.</summary>
        public event Action<string>? Printed;

        /// <summary>The result of each command the runner submitted, on the main thread.</summary>
        public event Action<CommandResult>? CommandFinished;

        /// <summary>Raised once per line when it finishes: the printed message and false when the line failed.</summary>
        public event Action<string, bool>? LineFinished;

        /// <summary>Real seconds a line may run before it fails. Long enough for a 15k load and a run to an hour.</summary>
        public float LineTimeoutSeconds { get; set; } = 600f;

        /// <summary>True while a line runs or lines are queued.</summary>
        public bool Busy => busy || queue.Count > 0;

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
            lastPhase = bootstrap.State.Phase;
            // Subscribed here: a start without a session can end inside TowerBootstrap.Start.
            bootstrap.StateChanged += OnStateChanged;
        }

        void OnDestroy() => bootstrap.StateChanged -= OnStateChanged;

        /// <summary>Asks for a login when a start found no session, or when the server ended the session.</summary>
        void OnStateChanged(ClientState state)
        {
            var previous = lastPhase;
            lastPhase = state.Phase;
            string text;
            if (state.Phase == ClientPhase.NeedsLogin && previous == ClientPhase.Connecting) text = TowerBootstrap.LoginNeededMessage + " Type login <user> <password>";
            else if (state.Phase == ClientPhase.SessionLost) text = TowerBootstrap.SessionEndedMessage;
            else return;
            Print(text);
            // With the game UI the login window asks instead; the console would cover it.
            if (bootstrap.UiAttached) return;
            var console = GetComponent<DevConsole>();
            if (console != null && !console.HasFocus) console.Toggle();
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
            if (busy && waiting != null && frame != null) waiting(frame);
            if (busy && Time.realtimeSinceStartup - lineStarted > LineTimeoutSeconds)
            {
                Fail("timed out after " + LineTimeoutSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s");
            }
            if (holdUntilRunning)
            {
                var running = frame != null && frame.Phase == HostPhase.Running;
                if (!running && !(bootstrap.Blocked && !bootstrap.Starting)) return;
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
                Fail(error.GetType().Name + ": " + error.Message);
            }
        }

        void Execute(string line)
        {
            Print("> " + line);
            busy = true;
            lineNumber++;
            lineStarted = Time.realtimeSinceStartup;
            var host = bootstrap.Host;
            var done = Completion(true);
            var failed = Completion(false);
            switch (ConsoleParser.Parse(line))
            {
                case ConsoleAction.Error error:
                    Done("error: " + error.Message, false);
                    return;
                case ConsoleAction.Load load:
                    Replace(DevTowers.Load(load.Tower), load.Tower);
                    return;
                case ConsoleAction.NewTower newTower:
                    var seed = newTower.Seed ?? (uint)UnityEngine.Random.Range(1, int.MaxValue);
                    var source = TowerSource.New(seed);
                    // A local-only tower: the server session, if any, stops saving.
                    source.LocalOnly = true;
                    Replace(source, "new local tower " + seed.ToString(CultureInfo.InvariantCulture), stopServerSaves: true);
                    return;
                case ConsoleAction.Play _:
                    Run(PlayAsync("play"));
                    return;
                case ConsoleAction.Login login:
                    Run(LoginAsync(login.User, login.Password));
                    return;
                case ConsoleAction.Logout _:
                    Run(LogoutAsync());
                    return;
                case ConsoleAction.Save _:
                    host.SaveNow(status =>
                    {
                        if (status == SaveStatus.Saved || status == SaveStatus.Offline) done("save " + status);
                        else if (status == SaveStatus.LocalOnly) done("nothing to save: the tower is local-only");
                        else failed("save " + status);
                    });
                    return;
                case ConsoleAction.ResetLocal _:
                    ResetLocal();
                    return;
                case ConsoleAction.Speed speed:
                    if (host.Frozen)
                    {
                        Fail("the tower is frozen: it was opened on another computer");
                        return;
                    }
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
                case ConsoleAction.Event openEvent:
                    host.Dev(DevRequest.OpenEvent(openEvent.Kind, opened =>
                    {
                        if (opened) done("event " + openEvent.Kind + " opened");
                        else failed("no " + openEvent.Kind + " opened: not a dev tower, or no unit can take it");
                    }), failed);
                    return;
                case ConsoleAction.Money money:
                    host.Dev(DevRequest.InfiniteMoney(money.Infinite), failed);
                    // Requests run in order, so the answer comes after the switch.
                    host.Ask(new PopulationAndMoneyQuery(),
                        answer => done("money " + (money.Infinite ? "inf" : "off") + ", now " + answer.Money.ToString("0", CultureInfo.InvariantCulture)),
                        failed);
                    return;
                case ConsoleAction.Cmd cmd:
                    Action<CommandResult> finished = result =>
                    {
                        CommandFinished?.Invoke(result);
                        if (cmd.ExpectRefusal)
                        {
                            if (result.Ok) failed(result.Id + " was accepted, a refusal was expected");
                            else done(result.Id + " refused as expected: " + result.Error);
                        }
                        else if (result.Ok) done(result.Id + " ok");
                        else failed(result.Id + " rejected: " + result.Error);
                    };
                    // With the game UI on this tower, a refusal shows its toast as a player's command does.
                    var ui = UiRoot.Current;
                    if (ui != null && ui.Bootstrap == bootstrap) ui.Commands.SubmitJson(cmd.Json, finished);
                    else host.SubmitJson(cmd.Json, finished);
                    return;
                case ConsoleAction.Hash _:
                    host.Ask(new HashQuery(), hash => done("hash " + hash), failed);
                    return;
                case ConsoleAction.Overlay overlay:
                    // One overlay at a time, through the host's overlay kind as the selector sets it: heat and
                    // dirt are the Ruido and Suciedad heat maps, checker the Hotel checker over the units.
                    if (overlay.Kind == "heat") host.SetOverlay(OverlayKind.Noise);
                    else if (overlay.Kind == "dirt") host.SetOverlay(OverlayKind.Dirt);
                    else
                    {
                        host.Dev(DevRequest.UnitChecker(overlay.Kind == "checker"), failed);
                        host.Dev(DevRequest.HeatOverlay(HeatOverlay.Off), failed);
                    }
                    // Requests run in order, so the answer comes after both switches.
                    host.Ask(new PopulationAndMoneyQuery(), _ => done("overlay " + overlay.Kind), failed);
                    return;
                case ConsoleAction.Effect effect:
                    var cells = effect.Kind == TransientKind.Blast
                        ? new List<CellRange> { new CellRange { Level = effect.Level, X0 = effect.X0, X1 = effect.X1 } }
                        : null;
                    bootstrap.Effects.Play(effect.Kind, bootstrap.Animation.NowMs, effect.ElapsedMs, cells);
                    Done("effect " + effect.Kind.ToString().ToLowerInvariant());
                    return;
                case ConsoleAction.Light light:
                    bootstrap.Lighting.IntensityOverride = light.Intensity;
                    Done("light " + light.Intensity.ToString(CultureInfo.InvariantCulture));
                    return;
                case ConsoleAction.Weather weather:
                    // The look only: the engine's weather and state stay as they are. Auto follows the frame's weather again.
                    if (weather.Kind == "auto")
                    {
                        bootstrap.ForceWeather(null);
                        Done("weather auto (follows the tower)");
                        return;
                    }
                    bootstrap.ForceWeather(weather.Kind == "rain" ? WeatherLook.Rainy : weather.Kind == "cloudy" ? WeatherLook.Cloudy : WeatherLook.Sunny);
                    Done("weather " + weather.Kind + " (look only)");
                    return;
                case ConsoleAction.Dof dof:
                    bootstrap.Post.Mode = dof.Mode == "bokeh" ? PostDofMode.Bokeh : dof.Mode == "off" ? PostDofMode.Off : PostDofMode.Gaussian;
                    Done("dof " + dof.Mode);
                    return;
                case ConsoleAction.Post post:
                    bootstrap.Post.PostProcessing = post.On;
                    Done("post " + (post.On ? "on" : "off"));
                    return;
                case ConsoleAction.Marks marks:
                    bootstrap.PersonMarks.enabled = marks.On;
                    Done("marks " + (marks.On ? "on" : "off"));
                    return;
                case ConsoleAction.Goto go:
                {
                    // The middle of the level at the middle of the view; without a column the view keeps its x.
                    var camera = bootstrap.TowerCamera;
                    var x = go.Column.HasValue ? go.Column.Value + 0.5f : camera.Center.X;
                    camera.CenterOn(x, WorldMap.FloorY(go.Level) + WorldMap.FloorHeight / 2f);
                    Done(string.Format(CultureInfo.InvariantCulture, "goto level {0}, view center x {1:0.#} y {2:0.#}", go.Level, camera.Center.X, camera.Center.Y));
                    return;
                }
                case ConsoleAction.Orbit orbit:
                {
                    var camera = bootstrap.TowerCamera;
                    camera.ResetOrbit();
                    camera.Orbit(orbit.Yaw, orbit.Pitch);
                    Done(string.Format(CultureInfo.InvariantCulture, "orbit {0:0.#} {1:0.#}", camera.OrbitAngles.x, camera.OrbitAngles.y));
                    return;
                }
                case ConsoleAction.Fov fov:
                    bootstrap.TowerCamera.FovDegrees = fov.Degrees;
                    Done("fov " + bootstrap.TowerCamera.FovDegrees.ToString("0.#", CultureInfo.InvariantCulture));
                    return;
                case ConsoleAction.Zoom zoom:
                    // Eases over 150 ms around the middle of the view, as keyboard zoom does.
                    bootstrap.TowerCamera.SetZoom(zoom.Value, null);
                    Done("zoom " + zoom.Value.ToString(CultureInfo.InvariantCulture));
                    return;
                case ConsoleAction.Shot shot:
                    var name = shot.Name ?? DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    var path = Path.Combine(ShotRunner.OutputDirectory, name + ".png");
                    ShotRunner.Capture(bootstrap.TowerCamera.GetComponent<Camera>(), Screen.width, Screen.height, path);
                    Done("wrote " + path);
                    return;
                default:
                    Done(FirstWord(line) + " is not available yet");
                    return;
            }
        }

        void Replace(TowerSource source, string label, bool stopServerSaves = false)
        {
            var epoch = stopServerSaves ? bootstrap.Host.Replace(source, null) : bootstrap.Host.Replace(source);
            WaitForTower(epoch, label);
        }

        /// <summary>Finishes the line once the tower of this epoch (or a later one) runs or failed to load.</summary>
        void WaitForTower(int epoch, string label)
        {
            // A frame of the new tower may be skipped, or the tower replaced again, so any later epoch counts.
            waiting = frame =>
            {
                if (frame.TowerEpoch < epoch) return;
                if (frame.Phase == HostPhase.Running) Done("loaded " + label + " at step " + frame.Step.ToString("0", CultureInfo.InvariantCulture));
                else if (frame.Phase == HostPhase.Failed) Fail("could not load " + label);
            };
        }

        /// <summary>Runs an async line; its continuations run on the main thread. A throw fails the line.</summary>
        void Run(Task line)
        {
            var number = lineNumber;
            line.ContinueWith(task =>
            {
                if (task.Exception != null && busy && number == lineNumber) Fail(task.Exception.GetBaseException().Message);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Logs in through the shared account flow, which saves the session and runs the start.</summary>
        async Task LoginAsync(string user, string password)
        {
            var number = lineNumber;
            var result = await bootstrap.Account.LoginAsync(user, password);
            if (LineEnded(number)) return;
            if (!result.Ok)
            {
                if (result.ErrorKey == null) Fail(AccountBusy);
                else if (result.ErrorKey == StringKeys.AuthNoServer) Fail("no server is configured");
                else if (result.SessionNotStored) Fail("logged in, but the session could not be stored");
                else Fail("login failed: " + result.Status + (result.Code == null ? "" : " (" + result.Code + ")"));
                return;
            }
            Print("logged in as " + (bootstrap.Sessions.Load()?.Username ?? user));
            WaitForStart("login", result.Outcome!, result.Epoch);
        }

        async Task LogoutAsync()
        {
            var number = lineNumber;
            var result = await bootstrap.Account.LogoutAsync();
            if (LineEnded(number)) return;
            if (result.Ignored)
            {
                Fail(AccountBusy);
                return;
            }
            var status = result.NoServer ? "no server is configured"
                : result.ServerStatus == null ? "no session"
                : "server answered " + result.ServerStatus;
            if (result.Cleared) Done("logged out (" + status + "); saving stopped");
            else Fail("logged out (" + status + "), but session.json could not be deleted");
        }

        /// <summary>Runs the start flow again through the shared account flow and waits for the tower it gives.</summary>
        async Task PlayAsync(string what)
        {
            var number = lineNumber;
            var result = await bootstrap.Account.PlayAsync();
            if (LineEnded(number)) return;
            if (!result.Ok)
            {
                Fail(AccountBusy);
                return;
            }
            WaitForStart(what, result.Outcome!, result.Epoch);
        }

        const string AccountBusy = "another login, logout, play or new tower is running";

        /// <summary>Finishes the line with what a start gave: the tower once it runs, or why there is none.</summary>
        void WaitForStart(string what, StartOutcome outcome, int epoch)
        {
            switch (outcome)
            {
                case StartOutcome.Online online:
                    WaitForTower(epoch, online.Source.Label + (online.FromLocalCopy ? " from the local copy" : "") + " online");
                    return;
                case StartOutcome.Offline offline:
                    WaitForTower(epoch, offline.FromLocal.Label + " offline");
                    return;
                case StartOutcome.CannotPlay cannot:
                    Fail(what + ": " + TowerBootstrap.CannotPlayText(cannot.Reason, cannot.Status));
                    return;
                default:
                    Fail(what + ": a login is needed");
                    return;
            }
        }

        /// <summary>True when the line that started an async step has already finished (timed out) or another runs.</summary>
        bool LineEnded(int number) => !busy || number != lineNumber;

        void ResetLocal()
        {
            var user = bootstrap.UserId;
            if (user == 0)
            {
                Fail("no user: log in first");
                return;
            }
            var store = bootstrap.LocalFor(user);
            store.Delete();
            Done("deleted the local copy in " + store.Directory);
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
                Fail("hour is for dev towers only");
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
            Fail("no tower is running");
            return null;
        }

        void WaitForStep(RenderFrame start, double target, string message)
        {
            var epoch = start.TowerEpoch;
            waiting = frame =>
            {
                if (frame.TowerEpoch != epoch) Fail("stopped waiting: the tower was replaced");
                else if (frame.Phase == HostPhase.Failed) Fail("stopped waiting: the host failed");
                else if (frame.Step >= target) Done(message + ", now at step " + frame.Step.ToString("0", CultureInfo.InvariantCulture));
            };
        }

        /// <summary>Finishes the running line once; a late callback for a line already done is dropped.</summary>
        Action<string> Completion(bool ok)
        {
            var number = lineNumber;
            return message =>
            {
                if (!busy || number != lineNumber) return;
                if (ok) Done(message);
                else Fail(message);
            };
        }

        void Fail(string reason) => Done("failed: " + reason, false);

        void Done(string message, bool ok = true)
        {
            waiting = null;
            busy = false;
            Print(message);
            LineFinished?.Invoke(message, ok);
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
