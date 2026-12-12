using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The one object in Tower.unity. Starts the simulation host, takes its frames and runs its
    /// results on the main thread, and shuts it down on quit. Without a StartSource from the
    /// startup hook it starts through StartFlow: the server tower, the local copy offline, or a
    /// login. What the player should see is the typed State and the Notice event; the English
    /// texts below are for the StatusLabel (only without the game UI) and the dev console. Dev
    /// code attaches itself through StartupHook; this class never names a Dev or Ui type.
    /// </summary>
    public sealed class TowerBootstrap : MonoBehaviour, IAccountHost
    {
        static readonly TimeSpan QuitSaveLimit = TimeSpan.FromSeconds(5);
        /// <summary>The longest a new start waits for the running session's reconnect, upload or conflict write.</summary>
        static readonly TimeSpan PauseWait = TimeSpan.FromSeconds(15);
        /// <summary>How much longer it waits once it cancelled that reconnect.</summary>
        static readonly TimeSpan CancelledReconnectWait = TimeSpan.FromSeconds(2);
        const float NoticeSeconds = 10f;

        public const string LoadingMessage = "Loading tower...";
        public const string FailedMessage = "The tower could not run. The log has the error.";
        public const string LoginNeededMessage = "A login is needed.";
        public const string StaleMessage = "This tower was opened on another computer. Restart to play here.";
        public const string SessionEndedMessage = "Session ended: type login <user> <password>";
        public const string OfflineMessage = "The server cannot be reached. Playing the local copy; it is uploaded once the server answers.";
        public const string NewTowerFailedMessage = "A new tower could not be started. The old one plays on.";

        /// <summary>The console's and the StatusLabel's English sentence for a start that gave nothing to play.</summary>
        public static string CannotPlayText(CannotPlayReason reason, ApiStatus? status)
        {
            var why = status?.ToString() ?? "unknown";
            switch (reason)
            {
                case CannotPlayReason.NoUserForLocalCopy:
                    return "The server cannot be reached to check the session (" + why + "), and no user is known for a local copy.";
                case CannotPlayReason.PlayRefused:
                    return "The server refused to start the tower (" + why + ").";
                case CannotPlayReason.DownloadFailed:
                    return "Could not download the tower (" + why + ").";
                case CannotPlayReason.NoServerNoLocalCopy:
                    return "The server cannot be reached (" + why + ") and there is no local copy of this tower.";
                case CannotPlayReason.ConflictNotKept:
                    return "The local copy was never uploaded and the server has another save, but the local copy could not be kept as a conflict file.";
                case CannotPlayReason.StartFailed:
                    return "The start failed. The log has the error.";
                case CannotPlayReason.Quitting:
                    return "The game is quitting.";
                default:
                    return "The tower cannot be played (" + reason + ").";
            }
        }

        /// <summary>The StatusLabel's English text for a notice.</summary>
        public static string NoticeText(ClientNotice notice)
        {
            switch (notice.Kind)
            {
                case ClientNoticeKind.Offline:
                    return OfflineMessage;
                case ClientNoticeKind.ConflictKept:
                    return "Your local copy was not uploaded and the server had another save. The local copy was kept as " + notice.Path + ".";
                case ClientNoticeKind.ServerWon:
                    return "The server had a newer save. This tower was kept as " + notice.Path + ".";
                default:
                    return NewTowerFailedMessage;
            }
        }

        /// <summary>
        /// Runs at the start of Start, before the host exists. It may set StartSource and
        /// InitialSpeed and add components. Set by the Dev assembly before the scene loads.
        /// </summary>
        public static Action<TowerBootstrap>? StartupHook;

        /// <summary>
        /// Runs in Start right after StartupHook, before the host exists, and attaches the game UI.
        /// Set by the Ui assembly before the scene loads; the Dev hook may clear it (-tmNoUi), and
        /// tests that measure the scene alone set it to null.
        /// </summary>
        public static Action<TowerBootstrap>? UiHook;

        /// <summary>True once the UI hook attached the game UI to this bootstrap.</summary>
        public bool UiAttached { get; set; }

        SimHost? host;
        bool hostStarted;

        /// <summary>The art atlases. Loaded in Awake, so they exist before the host starts.</summary>
        public AtlasLibrary Atlases => atlases ?? throw new InvalidOperationException("The atlases are loaded in TowerBootstrap.Awake");

        AtlasLibrary? atlases;

        /// <summary>The host. It exists from Start on; reading it earlier throws. It runs no tower until a start gave one.</summary>
        public SimHost Host => host ?? throw new InvalidOperationException("The host is created in TowerBootstrap.Start");

        /// <summary>The tower camera, made in Awake.</summary>
        public TowerCamera TowerCamera => towerCamera ?? throw new InvalidOperationException("The camera is made in TowerBootstrap.Awake");

        TowerCamera? towerCamera;
        SceneLighting? lighting;
        ChunkRenderer? chunkRenderer;
        PeopleRenderer? peopleRenderer;
        CarRenderer? carRenderer;
        GroundRenderer? ground;
        HeatOverlayRenderer? heatOverlay;
        EffectRenderer? effectRenderer;
        MarkerRenderer? markerRenderer;
        PersonMarkRenderer? personMarkRenderer;
        StressViewRenderer? stressViewRenderer;
        SelectionFocusRenderer? selectionFocusRenderer;
        PortraitBaker? portraitBaker;
        SkyRenderer? skyRenderer;
        CityRenderer? cityRenderer;
        RainRenderer? rainRenderer;
        PostSetup? post;
        readonly WeatherLook weather = new WeatherLook();
        readonly RenderClock renderClock = new RenderClock();
        AnimationClock? animationClock;
        StatusLabel? label;

        // Saves. Made in Start; the API is null when no server is configured.
        readonly UnityLog log = new UnityLog();
        readonly CancellationTokenSource quitting = new CancellationTokenSource();
        /// <summary>Work the simulation thread hands to the main thread (messages, events).</summary>
        readonly ConcurrentQueue<Action> fromSimulation = new ConcurrentQueue<Action>();
        HttpClient? http;
        TowerApi? api;
        SessionStore? sessions;
        StartFlow? startFlow;
        /// <summary>The save session of the tower that runs, or null (none, or after logout).</summary>
        SaveSession? session;
        /// <summary>
        /// The coordinator of the tower that runs, for main-thread decisions only: messages of any
        /// other coordinator are not shown. The simulation thread checks the host's own coordinator.
        /// </summary>
        SaveCoordinator? liveSaves;
        string dataPath = "";
        AccountFlow? account;
        /// <summary>
        /// The state set by the starts and the save session's events. State adds what the host shows on
        /// top of it: a start running, a tower loading or failed, the save going offline.
        /// </summary>
        ClientState settled = ClientState.Of(ClientPhase.Connecting);
        ClientState state = ClientState.Of(ClientPhase.Connecting);
        /// <summary>The TowerEpoch of the last tower launched: older frames show as loading.</summary>
        int launchedEpoch;
        /// <summary>The StatusLabel's notice text, shown for NoticeSeconds once on screen.</summary>
        string? noticeText;
        /// <summary>When the notice goes away, in realtimeSinceStartup; 0 until it was first on screen.</summary>
        float noticeUntil;
        /// <summary>The state the label text was made for, and that text.</summary>
        ClientState? labelState;
        string? labelStateText;

        /// <summary>The structure renderer, made in Awake.</summary>
        public ChunkRenderer ChunkRenderer => chunkRenderer ?? throw new InvalidOperationException("The chunk renderer is made in TowerBootstrap.Awake");

        /// <summary>The people renderer, made in Awake.</summary>
        public PeopleRenderer People => peopleRenderer ?? throw new InvalidOperationException("The people renderer is made in TowerBootstrap.Awake");

        /// <summary>The elevator car renderer, made in Awake.</summary>
        public CarRenderer Cars => carRenderer ?? throw new InvalidOperationException("The car renderer is made in TowerBootstrap.Awake");

        /// <summary>The step drawn and the lerp factor, updated every frame once a frame was taken.</summary>
        public RenderClock RenderClock => renderClock;

        /// <summary>The ground, made in Awake.</summary>
        public GroundRenderer Ground => ground ?? throw new InvalidOperationException("The ground is made in TowerBootstrap.Awake");

        public HeatOverlayRenderer HeatOverlay => heatOverlay ?? throw new InvalidOperationException("The heat overlay is made in TowerBootstrap.Awake");

        /// <summary>The light, made in Awake.</summary>
        public SceneLighting Lighting => lighting ?? throw new InvalidOperationException("The lighting is made in TowerBootstrap.Awake");

        /// <summary>The event effects renderer, made in Awake.</summary>
        public EffectRenderer Effects => effectRenderer ?? throw new InvalidOperationException("The effect renderer is made in TowerBootstrap.Awake");

        /// <summary>The world markers (ghost, Topadora and hover frames), made in Awake; the UI sets its quads.</summary>
        public MarkerRenderer Markers => markerRenderer ?? throw new InvalidOperationException("The marker renderer is made in TowerBootstrap.Awake");

        /// <summary>The marks over followed people and requesters, drawn over the people buffer.</summary>
        public PersonMarkRenderer PersonMarks => personMarkRenderer ?? throw new InvalidOperationException("The person mark renderer is made in TowerBootstrap.Awake");

        public StressViewRenderer StressView => stressViewRenderer ?? throw new InvalidOperationException("The stress view renderer is made in TowerBootstrap.Awake");

        /// <summary>The blur and dim around the selected person or unit; the UI sets its focus.</summary>
        public SelectionFocusRenderer SelectionFocus => selectionFocusRenderer ?? throw new InvalidOperationException("The selection focus renderer is made in TowerBootstrap.Awake");

        /// <summary>The person portraits and the parked vehicle the UI shows, baked on the GPU and cached; made in Awake.</summary>
        public PortraitBaker Portraits => portraitBaker ?? throw new InvalidOperationException("The portrait baker is made in TowerBootstrap.Awake");

        /// <summary>The sky gradient, stars, sun, moon and clouds, made in Awake.</summary>
        public SkyRenderer Sky => skyRenderer ?? throw new InvalidOperationException("The sky renderer is made in TowerBootstrap.Awake");

        /// <summary>The skyline planes and the hills, made in Awake.</summary>
        public CityRenderer City => cityRenderer ?? throw new InvalidOperationException("The city renderer is made in TowerBootstrap.Awake");

        /// <summary>The rain sheets, made in Awake.</summary>
        public RainRenderer Rain => rainRenderer ?? throw new InvalidOperationException("The rain renderer is made in TowerBootstrap.Awake");

        /// <summary>The post-processing volume, made in Awake.</summary>
        public PostSetup Post => post ?? throw new InvalidOperationException("The post setup is made in TowerBootstrap.Awake");

        /// <summary>The weather look: the frame's weather eased over game time, or the console's forced look.</summary>
        public WeatherLook Weather => weather;

        /// <summary>
        /// Forces the look to a weather (RenderFrame.Weather codes) at once, for the dev console and shots;
        /// the engine's weather is not touched. Null follows the frame's weather again.
        /// </summary>
        public void ForceWeather(byte? condition) => weather.Force(condition);

        /// <summary>The animation clock: the event effects and the people's frames run on it. Exists from Start on.</summary>
        public AnimationClock Animation => animationClock ?? throw new InvalidOperationException("The animation clock is made in TowerBootstrap.Start");

        /// <summary>The newest frame taken from the host, null until the first one.</summary>
        public RenderFrame? Frame { get; private set; }

        /// <summary>Raised on the main thread each time Update takes a new frame.</summary>
        public event Action<RenderFrame>? FrameTaken;

        /// <summary>What the client shows as a whole. Main thread; a new instance only when it changes.</summary>
        public ClientState State => state;

        /// <summary>Raised on the main thread when State changes, with the new state (also inside Start).</summary>
        public event Action<ClientState>? StateChanged;

        /// <summary>A one-time message for the player, raised on the main thread.</summary>
        public event Action<ClientNotice>? Notice;

        /// <summary>The one account flow, shared by the UI and the dev console. Exists from Start on.</summary>
        public AccountFlow Account => account ?? throw new InvalidOperationException("The account flow is made in TowerBootstrap.Start");

        /// <summary>The tower to start with. Null means the default start, through StartFlow.</summary>
        public TowerSource? StartSource { get; set; }

        /// <summary>
        /// The folder of session.json and the local copies instead of persistentDataPath, or null.
        /// Set by a test's startup hook, so a test never reads or deletes the player's own session.
        /// </summary>
        public string? DataPathOverride { get; set; }

        /// <summary>The speed index the host starts at.</summary>
        public int InitialSpeed { get; set; } = 1;

        /// <summary>SimHostOptions.MeasureAllocations for the host. Set by the Dev assembly for a measured run.</summary>
        public bool MeasureAllocations { get; set; }

        /// <summary>True while StartFlow runs.</summary>
        public bool Starting { get; private set; }

        /// <summary>True when the last start gave no tower (a login is needed, or nothing to play) and none runs.</summary>
        public bool Blocked { get; private set; }

        /// <summary>The account routes (login, register), or null when no server is configured. It never holds a session token.</summary>
        public TowerApi? Api => api;

        /// <summary>The API of the running save session, with its session token, or null.</summary>
        public TowerApi? SessionApi => session?.Api;

        /// <summary>The stored session. Exists from Start on.</summary>
        public SessionStore Sessions => sessions ?? throw new InvalidOperationException("The session store is made in TowerBootstrap.Start");

        /// <summary>
        /// The save session the last start resolved (user, developer flag), or null without one: no
        /// login yet, a local tower, or after EndSession.
        /// </summary>
        public SaveSession? CurrentSession => session;

        /// <summary>The user of the running save session, or 0.</summary>
        public long UserId => session?.UserId ?? 0;

        /// <summary>The StatusLabel's text now, or null (always null while the game UI is attached).</summary>
        public string? LabelText => label != null ? label.Text : null;

        void Awake()
        {
            atlases = AtlasLibrary.LoadFromStreamingAssets();
            towerCamera = CreateCamera();
            ground = GroundRenderer.Create();
            lighting = SceneLighting.Create(towerCamera.GetComponent<Camera>(), ground);
            skyRenderer = gameObject.AddComponent<SkyRenderer>();
            skyRenderer.Init(atlases, towerCamera);
            cityRenderer = gameObject.AddComponent<CityRenderer>();
            cityRenderer.Init(atlases, towerCamera);
            rainRenderer = gameObject.AddComponent<RainRenderer>();
            rainRenderer.Init(towerCamera);
            post = PostSetup.Create(towerCamera);
            chunkRenderer = gameObject.AddComponent<ChunkRenderer>();
            chunkRenderer.Init(atlases, towerCamera.GetComponent<Camera>());
            peopleRenderer = gameObject.AddComponent<PeopleRenderer>();
            peopleRenderer.Init(atlases, towerCamera.GetComponent<Camera>());
            carRenderer = gameObject.AddComponent<CarRenderer>();
            carRenderer.Init(atlases, towerCamera.GetComponent<Camera>());
            heatOverlay = HeatOverlayRenderer.Create();
            effectRenderer = gameObject.AddComponent<EffectRenderer>();
            effectRenderer.Init(atlases, towerCamera);
            markerRenderer = gameObject.AddComponent<MarkerRenderer>();
            markerRenderer.Init(towerCamera.GetComponent<Camera>());
            personMarkRenderer = gameObject.AddComponent<PersonMarkRenderer>();
            personMarkRenderer.Init(peopleRenderer, towerCamera.GetComponent<Camera>());
            stressViewRenderer = gameObject.AddComponent<StressViewRenderer>();
            stressViewRenderer.Init(peopleRenderer, towerCamera.GetComponent<Camera>());
            selectionFocusRenderer = gameObject.AddComponent<SelectionFocusRenderer>();
            selectionFocusRenderer.Init(peopleRenderer, towerCamera.GetComponent<Camera>());
            portraitBaker = gameObject.AddComponent<PortraitBaker>();
            portraitBaker.Init(atlases);
            label = gameObject.AddComponent<StatusLabel>();
            FrameTaken += ApplyFrame;
        }

        /// <summary>Hands a new frame to the renderers. Subscribed first, so FrameTaken handlers see the scene already updated.</summary>
        void ApplyFrame(RenderFrame frame)
        {
            ChunkRenderer.Apply(frame.Chunks);
            People.Apply(frame);
            Cars.Apply(frame);
            Ground.Apply(frame.Layout);
            HeatOverlay.Apply(frame);
            StressView.Active = frame.Layout != null && frame.Layout.Overlay == OverlayKind.Stress;
            Effects.Apply(frame);
        }

        static TowerCamera CreateCamera()
        {
            // Tower.unity has no camera of its own; the one made here is the only one.
            var cameraObject = new GameObject("TowerCamera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            // The music and the effects are 2D sounds; the one listener sits on the only camera.
            if (cameraObject.GetComponent<AudioListener>() == null) cameraObject.AddComponent<AudioListener>();
            var tower = cameraObject.AddComponent<TowerCamera>();
            cameraObject.AddComponent<CameraInput>();
            return tower;
        }

        void Start()
        {
            StartupHook?.Invoke(this);
            UiHook?.Invoke(this);
            host = new SimHost(new SimHostOptions { Log = log, InitialSpeed = InitialSpeed, Catalog = Atlases.Catalog, MeasureAllocations = MeasureAllocations });
            animationClock = new AnimationClock(host.Ticks);
            // Sites stamp their stage reveals with it on the simulation thread.
            host.Animation = animationClock;
            // Blasts, the helicopter and Santa start when their events are drained, on the animation clock.
            host.EventRaised += StartEffect;
            Application.quitting += ShutDownHost;
            dataPath = DataPathOverride ?? Application.persistentDataPath;
            var server = ServerAddress.Resolve(Environment.GetEnvironmentVariable, Application.streamingAssetsPath, Debug.isDebugBuild);
            if (server != null)
            {
                http = new HttpClient();
                api = new TowerApi(http, server);
            }
            sessions = new SessionStore(dataPath, Environment.GetEnvironmentVariable);
            startFlow = new StartFlow(api, sessions, LocalFor, new TickMillisClock(host.Ticks), log);
            account = new AccountFlow(this, token => api!.WithToken(token), log);
            account.Notice += RaiseNotice;

            if (StartSource != null)
            {
                Launch(StartSource, null);
                Settle(ClientState.Of(ClientPhase.Playing));
                return;
            }
            // Through the account flow, so a login or play asked for while it runs is ignored.
            _ = account.PlayAsync();
        }

        void StartEffect(TowerMagnate.Engine.Shared.EngineEvent engineEvent, int towerEpoch)
        {
            if (animationClock != null) Effects.Receive(engineEvent, towerEpoch, animationClock.NowMs);
        }

        /// <summary>The local copy of a user's tower: persistentDataPath/towers/&lt;userId&gt;.</summary>
        public LocalSaveStore LocalFor(long userId) =>
            new LocalSaveStore(Path.Combine(dataPath, "towers", userId.ToString(CultureInfo.InvariantCulture)));

        /// <summary>
        /// Main thread: runs StartFlow and plays what it gives. Returns the outcome and the
        /// TowerEpoch of the tower it started, or -1 when it started none.
        /// </summary>
        public async Task<(StartOutcome Outcome, int Epoch)> PlayAsync()
        {
            if (startFlow == null) throw new InvalidOperationException("StartFlow is made in TowerBootstrap.Start");
            Starting = true;
            RefreshState();
            StartOutcome outcome;
            try
            {
                // The running session must not rename or write files in a folder this start reads.
                if (hostStarted) await PauseSavesAsync();
                outcome = await startFlow.StartAsync(quitting.Token);
            }
            catch (OperationCanceledException)
            {
                Starting = false;
                return (new StartOutcome.CannotPlay(CannotPlayReason.Quitting, null), -1);
            }
            catch (Exception error)
            {
                Debug.LogError("TowerBootstrap: the start failed: " + error);
                outcome = new StartOutcome.CannotPlay(CannotPlayReason.StartFailed, null);
            }
            finally
            {
                Starting = false;
            }
            // The start commits: from here no message of the old session shows, and once the Replace is queued the host ignores its acts.
            if (outcome is StartOutcome.Online || outcome is StartOutcome.Offline) liveSaves = null;
            var runningUser = session?.UserId ?? 0;
            var epoch = Apply(outcome);
            RefreshState();
            if (epoch < 0 && hostStarted)
            {
                // A play for the same user made the running session's token stale: it goes offline
                // and reconnects for a token of its own. The simulation thread does that.
                if (outcome.TokenIssued && outcome.UserId != 0 && outcome.UserId == runningUser) Host.SendSavesOffline();
                else Host.ResumeSaves();
            }
            return (outcome, epoch);
        }

        /// <summary>
        /// Pauses the running session's saves and waits (at most PauseWait) until no reconnect,
        /// upload or conflict write of it runs. Then it cancels the reconnect and waits up to
        /// CancelledReconnectWait more; the host logs a warning when even that was not enough.
        /// </summary>
        Task PauseSavesAsync() => Host.PauseSavesAsync(PauseWait, CancelledReconnectWait, quitting.Token);

        /// <summary>
        /// Main thread: ends the server session after a logout. Nothing more uploads and the tower
        /// plays on; the quit save still writes the local copy for the user who was logged in.
        /// </summary>
        public void EndSession()
        {
            Host.StopSaving();
            session = null;
            Settle(ClientState.Of(ClientPhase.NeedsLogin));
        }

        void IAccountHost.SetSpeed(int speed) => Host.SetSpeed(speed);

        /// <summary>Before any tower was launched the host's thread does not run, so the answer comes at once.</summary>
        void IAccountHost.SaveNow(Action<SaveStatus> done)
        {
            if (hostStarted) Host.SaveNow(done);
            else done(SaveStatus.LocalOnly);
        }

        void IAccountHost.StopSaving() => Host.StopSaving();

        bool IAccountHost.TowerRunning => hostStarted;

        int IAccountHost.Speed => host?.Speed ?? InitialSpeed;

        /// <summary>Before any tower was launched there is no session to retire.</summary>
        Task IAccountHost.RetireSavesAsync() =>
            hostStarted ? Host.RetireSavesAsync(PauseWait, quitting.Token) : Task.CompletedTask;

        int Apply(StartOutcome outcome)
        {
            switch (outcome)
            {
                case StartOutcome.Online online:
                {
                    ShowNotice(null);
                    var saves = MakeSaves(online.Session!, online.PlayToken, online.ServerSavedAt);
                    var epoch = Launch(online.Source, saves);
                    if (online.FromLocalCopy) Host.SaveNow();
                    Settle(ClientState.Of(ClientPhase.Playing));
                    if (online.ConflictPath != null) RaiseNotice(new ClientNotice(ClientNoticeKind.ConflictKept, online.ConflictPath));
                    return epoch;
                }
                case StartOutcome.Offline offline:
                {
                    ShowNotice(null);
                    var saves = MakeSaves(offline.Session!, null, offline.Meta.BasedOnServerSavedAt);
                    saves.GoOffline(offline.Meta);
                    var epoch = Launch(offline.FromLocal, saves);
                    Settle(ClientState.Of(ClientPhase.Offline));
                    RaiseNotice(new ClientNotice(ClientNoticeKind.Offline));
                    return epoch;
                }
                case StartOutcome.CannotPlay cannot:
                    ShowNotice(null);
                    Blocked = !hostStarted;
                    Settle(ClientState.CannotPlay(cannot.Reason, cannot.Status));
                    return -1;
                default:
                    ShowNotice(null);
                    Blocked = !hostStarted;
                    Settle(ClientState.Of(ClientPhase.NeedsLogin));
                    return -1;
            }
        }

        /// <summary>Starts the host with the tower, or replaces the running one. Returns the tower's TowerEpoch.</summary>
        int Launch(TowerSource source, SaveCoordinator? saves)
        {
            Blocked = false;
            // Every game, new or resumed, starts from the default view.
            towerCamera?.ResetView();
            if (!hostStarted)
            {
                hostStarted = true;
                Host.Start(source, saves);
                launchedEpoch = 0;
                return 0;
            }
            launchedEpoch = Host.Replace(source, saves);
            return launchedEpoch;
        }

        /// <summary>
        /// A coordinator for one save session: its API, local copy and reconnect, seeded with the play
        /// token and the savedAt the tower comes from. It becomes the live coordinator here; its
        /// events run on the simulation thread and act only while the host has it installed.
        /// </summary>
        SaveCoordinator MakeSaves(SaveSession owner, string? playToken, DateTimeOffset? serverSavedAt)
        {
            var simulation = Host;
            var saves = new SaveCoordinator(new SaveScheduler(new TickMillisClock(simulation.Ticks)), owner.Api, owner.Local, SavePipeline.SerializeOnWorker, log)
            {
                PlayToken = playToken,
                ServerSavedAt = serverSavedAt,
                Reconnect = owner.ReconnectAsync,
            };
            // The handlers run on the simulation thread. The host acts only while this coordinator is
            // the installed one; the messages show only while it is still the live one here.
            saves.ServerWon += (source, path) =>
            {
                // The coordinator takes the new play token once this tower is loaded.
                simulation.ReplaceFor(saves, source);
                fromSimulation.Enqueue(() =>
                {
                    if (ReferenceEquals(liveSaves, saves)) RaiseNotice(new ClientNotice(ClientNoticeKind.ServerWon, path));
                });
            };
            saves.Stale += () =>
            {
                simulation.FreezeFor(saves);
                fromSimulation.Enqueue(() =>
                {
                    if (ReferenceEquals(liveSaves, saves)) Settle(ClientState.Of(ClientPhase.Stale));
                });
            };
            saves.Unauthenticated += () =>
            {
                fromSimulation.Enqueue(() =>
                {
                    if (ReferenceEquals(liveSaves, saves)) Settle(ClientState.Of(ClientPhase.SessionLost));
                });
            };
            session = owner;
            liveSaves = saves;
            return saves;
        }

        /// <summary>Sets the state the starts and the session's events decided, and refreshes State.</summary>
        void Settle(ClientState next)
        {
            settled = next;
            RefreshState();
        }

        /// <summary>
        /// State from the settled state and what the host shows now: a running start is Connecting;
        /// a blocker (login, stale, session lost, cannot play) wins over the tower; then a failed or
        /// loading tower; then Playing or Offline after the frame's save status. Allocates nothing
        /// when nothing changed.
        /// </summary>
        void RefreshState()
        {
            ClientState next;
            var frame = Frame;
            var phase = settled.Phase;
            if (Starting) next = ClientState.Of(ClientPhase.Connecting);
            else if (phase != ClientPhase.Playing && phase != ClientPhase.Offline) next = settled;
            else if (frame != null && frame.TowerEpoch >= launchedEpoch && frame.Phase == HostPhase.Failed) next = ClientState.Of(ClientPhase.Failed);
            else if (frame == null || frame.TowerEpoch < launchedEpoch || frame.Phase != HostPhase.Running) next = ClientState.Of(ClientPhase.Loading);
            else next = ClientState.Of(frame.Save == SaveStatus.Offline ? ClientPhase.Offline : ClientPhase.Playing);
            if (next.SameAs(state)) return;
            state = next;
            StateChanged?.Invoke(next);
        }

        void RaiseNotice(ClientNotice notice)
        {
            ShowNotice(NoticeText(notice));
            Notice?.Invoke(notice);
        }

        /// <summary>The StatusLabel's notice, for NoticeSeconds from when it is first on screen; null clears it.</summary>
        void ShowNotice(string? text)
        {
            noticeText = text;
            noticeUntil = 0;
        }

        void Update()
        {
            if (host == null) return;
            while (fromSimulation.TryDequeue(out var action)) action();
            if (host.TryTakeFrame(out var frame))
            {
                Frame = frame;
                FrameTaken?.Invoke(frame);
            }
            UpdateClocks();
            host.DrainResults();
            RefreshState();
            UpdateLabel();
        }

        /// <summary>
        /// The render step, the animation clock and the frame's shader globals, from the host's clock.
        /// The lerp runs over the people's span, which is the span of their last fill (PeopleRefill);
        /// the cars are filled with the people, so they share it. The car doors ease every frame.
        /// </summary>
        void UpdateClocks()
        {
            var frame = Frame;
            if (frame == null || host == null || animationClock == null) return;
            var clock = host.Clock;
            var stepsPerSecond = clock.StepsPerSecond;
            var multiplier = GameClock.Multipliers[host.Speed];
            renderClock.Update(frame.TowerEpoch, clock.NominalStep(host.Ticks.Now), frame.LagSteps, stepsPerSecond, frame.PeopleFromStep, frame.PeopleStep, Time.unscaledDeltaTime, multiplier);
            // Paused or held (stars pending): the animations stop with the game.
            animationClock.SetPaused(stepsPerSecond == 0);
            animationClock.SetSpeed(multiplier);
            FrameGlobals.Apply(renderClock, animationClock, multiplier);
            // The light, the sky and the city follow the sky phase of the drawn step, and the weather.
            var phase = TimeOfDay.PhaseAt(renderClock.RenderStep);
            var nowMs = animationClock.NowMs;
            weather.Follow(frame.Weather, frame.TowerEpoch, frame.Phase == HostPhase.Running, nowMs);
            Lighting.Apply(phase, weather.Overcast);
            Sky.Advance(phase, TimeOfDay.HourOf(renderClock.RenderStep), nowMs, weather);
            City.Advance(phase, weather.Overcast);
            Rain.Advance(weather.RainAlpha(TimeOfDay.PhaseWeight(phase, SkyTime.Night)), Time.unscaledDeltaTime, stepsPerSecond == 0 ? 0 : multiplier);
            Cars.Advance(renderClock.T, Time.unscaledDeltaTime);
            Effects.Advance(animationClock.NowMs);
        }

        /// <summary>The StatusLabel's English line from State and the last notice; off while the game UI is attached.</summary>
        void UpdateLabel()
        {
            if (label == null) return;
            string? text = null;
            if (!UiAttached)
            {
                var phase = state.Phase;
                var loading = phase == ClientPhase.Connecting || phase == ClientPhase.Loading;
                if (noticeText != null && !loading)
                {
                    if (noticeUntil == 0) noticeUntil = Time.realtimeSinceStartup + NoticeSeconds;
                    else if (Time.realtimeSinceStartup > noticeUntil) noticeText = null;
                }
                text = StateText(state) ?? noticeText;
            }
            if (!ReferenceEquals(text, label.Text)) label.Text = text;
        }

        /// <summary>The English line of a state, or null for a running tower. Made once per state, so a steady frame allocates nothing.</summary>
        string? StateText(ClientState shown)
        {
            if (ReferenceEquals(shown, labelState)) return labelStateText;
            labelState = shown;
            switch (shown.Phase)
            {
                case ClientPhase.Connecting:
                case ClientPhase.Loading:
                    labelStateText = LoadingMessage;
                    break;
                case ClientPhase.Failed:
                    labelStateText = FailedMessage;
                    break;
                case ClientPhase.NeedsLogin:
                    labelStateText = LoginNeededMessage;
                    break;
                case ClientPhase.SessionLost:
                    labelStateText = SessionEndedMessage;
                    break;
                case ClientPhase.Stale:
                    labelStateText = StaleMessage;
                    break;
                case ClientPhase.CannotPlay:
                    labelStateText = CannotPlayText(shown.Reason ?? CannotPlayReason.StartFailed, shown.Status);
                    break;
                default:
                    labelStateText = null;
                    break;
            }
            return labelStateText;
        }

        void ShutDownHost()
        {
            quitting.Cancel();
            host?.Shutdown(QuitSaveLimit);
        }

        void OnDestroy()
        {
            Application.quitting -= ShutDownHost;
            ShutDownHost();
            if (host != null) host.EventRaised -= StartEffect;
            host?.Dispose();
            http?.Dispose();
            quitting.Dispose();
            atlases?.Dispose();
            atlases = null;
            if (towerCamera != null) Destroy(towerCamera.gameObject);
            if (lighting != null) Destroy(lighting.gameObject);
            if (ground != null) Destroy(ground.gameObject);
            if (heatOverlay != null) Destroy(heatOverlay.gameObject);
            if (post != null) Destroy(post.gameObject);
            FrameTaken -= ApplyFrame;
        }
    }
}
