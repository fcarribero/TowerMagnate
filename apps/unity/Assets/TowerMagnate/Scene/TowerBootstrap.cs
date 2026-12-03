using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The one object in Tower.unity. Starts the simulation host, takes its frames and runs its
    /// results on the main thread, and shuts it down on quit. Without a StartSource from the
    /// startup hook it starts through StartFlow: the server tower, the local copy offline, or a
    /// message that a login is needed. Dev code attaches itself through StartupHook; this class
    /// never names a Dev type.
    /// </summary>
    public sealed class TowerBootstrap : MonoBehaviour
    {
        static readonly TimeSpan QuitSaveLimit = TimeSpan.FromSeconds(5);
        const float NoticeSeconds = 10f;

        public const string LoadingMessage = "Loading tower...";
        public const string LoginNeededMessage = "A login is needed.";
        public const string StaleMessage = "This tower was opened on another computer. Restart to play here.";
        public const string SessionEndedMessage = "Session ended: type login <user> <password>";
        public const string OfflineMessage = "The server cannot be reached. Playing the local copy; it is uploaded once the server answers.";

        /// <summary>
        /// Runs at the start of Start, before the host exists. It may set StartSource and
        /// InitialSpeed and add components. Set by the Dev assembly before the scene loads.
        /// </summary>
        public static Action<TowerBootstrap>? StartupHook;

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
        GroundRenderer? ground;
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
        string dataPath = "";
        string? message;
        /// <summary>When the message goes away, in realtimeSinceStartup; 0 keeps it until the next start.</summary>
        float messageUntil;

        /// <summary>The structure renderer, made in Awake.</summary>
        public ChunkRenderer ChunkRenderer => chunkRenderer ?? throw new InvalidOperationException("The chunk renderer is made in TowerBootstrap.Awake");

        /// <summary>The ground, made in Awake.</summary>
        public GroundRenderer Ground => ground ?? throw new InvalidOperationException("The ground is made in TowerBootstrap.Awake");

        /// <summary>The newest frame taken from the host, null until the first one.</summary>
        public RenderFrame? Frame { get; private set; }

        /// <summary>Raised on the main thread each time Update takes a new frame.</summary>
        public event Action<RenderFrame>? FrameTaken;

        /// <summary>
        /// Raised on the main thread with a message when the player has to log in: at start without
        /// a session, or when the server ended the session. The dev console shows it.
        /// </summary>
        public event Action<string>? LoginNeeded;

        /// <summary>The tower to start with. Null means the default start, through StartFlow.</summary>
        public TowerSource? StartSource { get; set; }

        /// <summary>The speed index the host starts at.</summary>
        public int InitialSpeed { get; set; } = 1;

        /// <summary>True while StartFlow runs.</summary>
        public bool Starting { get; private set; }

        /// <summary>True when the last start gave no tower (a login is needed, or nothing to play) and none runs.</summary>
        public bool Blocked { get; private set; }

        /// <summary>The account routes and saves, or null when no server is configured.</summary>
        public TowerApi? Api => api;

        /// <summary>The stored session. Exists from Start on.</summary>
        public SessionStore Sessions => sessions ?? throw new InvalidOperationException("The session store is made in TowerBootstrap.Start");

        /// <summary>The user of the last start that found a session, or 0.</summary>
        public long UserId => startFlow?.UserId ?? 0;

        /// <summary>The message on screen now, or null.</summary>
        public string? Message => message;

        void Awake()
        {
            atlases = AtlasLibrary.LoadFromStreamingAssets();
            towerCamera = CreateCamera();
            lighting = SceneLighting.Create(towerCamera.GetComponent<Camera>());
            chunkRenderer = gameObject.AddComponent<ChunkRenderer>();
            chunkRenderer.Init(atlases, towerCamera.GetComponent<Camera>());
            ground = GroundRenderer.Create();
            label = gameObject.AddComponent<StatusLabel>();
            FrameTaken += ApplyFrame;
        }

        /// <summary>Hands a new frame to the renderers. Subscribed first, so FrameTaken handlers see the scene already updated.</summary>
        void ApplyFrame(RenderFrame frame)
        {
            ChunkRenderer.Apply(frame.Chunks);
            Ground.Apply(frame.Layout);
        }

        static TowerCamera CreateCamera()
        {
            // Tower.unity has no camera of its own; the one made here is the only one.
            var cameraObject = new GameObject("TowerCamera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            var tower = cameraObject.AddComponent<TowerCamera>();
            cameraObject.AddComponent<CameraInput>();
            return tower;
        }

        void Start()
        {
            StartupHook?.Invoke(this);
            host = new SimHost(new SimHostOptions { Log = log, InitialSpeed = InitialSpeed, Catalog = Atlases.Catalog });
            Application.quitting += ShutDownHost;
            dataPath = Application.persistentDataPath;
            var server = ServerAddress.Resolve(Environment.GetEnvironmentVariable, Application.streamingAssetsPath, Debug.isDebugBuild);
            if (server != null)
            {
                http = new HttpClient();
                api = new TowerApi(http, server);
            }
            sessions = new SessionStore(dataPath, Environment.GetEnvironmentVariable);
            startFlow = new StartFlow(api, sessions, LocalFor, new TickMillisClock(host.Ticks), log);

            if (StartSource != null)
            {
                Launch(StartSource, null);
                return;
            }
            _ = PlayAsync();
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
            StartOutcome outcome;
            try
            {
                outcome = await startFlow.StartAsync(quitting.Token);
            }
            catch (OperationCanceledException)
            {
                return (new StartOutcome.CannotPlay("The game is quitting."), -1);
            }
            catch (Exception error)
            {
                Debug.LogError("TowerBootstrap: the start failed: " + error);
                outcome = new StartOutcome.CannotPlay("The start failed: " + error.Message);
            }
            finally
            {
                Starting = false;
            }
            return (outcome, Apply(outcome));
        }

        /// <summary>Main thread: ends the server session after a logout. The tower plays on unsaved.</summary>
        public void EndSession()
        {
            Host.StopSaving();
            if (api != null) api.Token = null;
        }

        int Apply(StartOutcome outcome)
        {
            switch (outcome)
            {
                case StartOutcome.Online online:
                {
                    Show(null, 0);
                    var saves = MakeSaves(online.PlayToken, online.ServerSavedAt);
                    var epoch = Launch(online.Source, saves);
                    if (online.FromLocalCopy) Host.SaveNow();
                    return epoch;
                }
                case StartOutcome.Offline offline:
                {
                    var saves = MakeSaves(null, offline.Meta.BasedOnServerSavedAt);
                    saves.GoOffline(offline.Meta);
                    Show(OfflineMessage, NoticeSeconds);
                    return Launch(offline.FromLocal, saves);
                }
                case StartOutcome.CannotPlay cannot:
                    Show(cannot.Reason, 0);
                    Blocked = !hostStarted;
                    return -1;
                default:
                    Show(LoginNeededMessage, 0);
                    Blocked = !hostStarted;
                    LoginNeeded?.Invoke(LoginNeededMessage);
                    return -1;
            }
        }

        /// <summary>Starts the host with the tower, or replaces the running one. Returns the tower's TowerEpoch.</summary>
        int Launch(TowerSource source, SaveCoordinator? saves)
        {
            Blocked = false;
            if (!hostStarted)
            {
                hostStarted = true;
                Host.Start(source, saves);
                return 0;
            }
            return Host.Replace(source, saves);
        }

        /// <summary>
        /// A coordinator for the current user's server session, seeded with the play token and the
        /// savedAt the tower comes from. Its events run on the simulation thread.
        /// </summary>
        SaveCoordinator MakeSaves(string? playToken, DateTimeOffset? serverSavedAt)
        {
            var flow = startFlow!;
            var simulation = Host;
            var saves = new SaveCoordinator(new SaveScheduler(new TickMillisClock(simulation.Ticks)), api!, LocalFor(flow.UserId), true, log)
            {
                PlayToken = playToken,
                ServerSavedAt = serverSavedAt,
                Reconnect = flow.ReconnectAsync,
            };
            saves.ServerWon += (source, path) =>
            {
                // The coordinator takes the new play token once this tower is loaded.
                simulation.Replace(source);
                fromSimulation.Enqueue(() => Show("The server had a newer save. Your local copy was kept as " + path + ".", NoticeSeconds));
            };
            saves.Stale += () =>
            {
                simulation.SetSpeed(0);
                simulation.Freeze();
                fromSimulation.Enqueue(() => Show(StaleMessage, 0));
            };
            saves.Unauthenticated += () => fromSimulation.Enqueue(() => LoginNeeded?.Invoke(SessionEndedMessage));
            return saves;
        }

        /// <summary>Shows a message, for some seconds or (0) until the next start; null clears it.</summary>
        void Show(string? text, float seconds)
        {
            message = text;
            messageUntil = text != null && seconds > 0 ? Time.realtimeSinceStartup + seconds : 0;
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
            host.DrainResults();
            UpdateLabel();
        }

        void UpdateLabel()
        {
            if (label == null) return;
            if (message != null && messageUntil > 0 && Time.realtimeSinceStartup > messageUntil) message = null;
            var loading = Starting || (hostStarted && (Frame == null || Frame.Phase == HostPhase.Loading));
            var text = loading ? LoadingMessage : message;
            if (!ReferenceEquals(text, label.Text)) label.Text = text;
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
            host?.Dispose();
            http?.Dispose();
            quitting.Dispose();
            atlases?.Dispose();
            atlases = null;
            if (towerCamera != null) Destroy(towerCamera.gameObject);
            if (lighting != null) Destroy(lighting.gameObject);
            if (ground != null) Destroy(ground.gameObject);
            FrameTaken -= ApplyFrame;
        }
    }
}
