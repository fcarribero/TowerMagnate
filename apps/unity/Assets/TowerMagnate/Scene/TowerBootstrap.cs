using System;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The one object in Tower.unity. Starts the simulation host, takes its frames and runs its
    /// results on the main thread, and shuts it down on quit. Dev code attaches itself through
    /// StartupHook; this class never names a Dev type.
    /// </summary>
    public sealed class TowerBootstrap : MonoBehaviour
    {
        static readonly TimeSpan QuitSaveLimit = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Runs at the start of Start, before the host exists. It may set StartSource and
        /// InitialSpeed and add components. Set by the Dev assembly before the scene loads.
        /// </summary>
        public static Action<TowerBootstrap>? StartupHook;

        SimHost? host;

        /// <summary>The art atlases. Loaded in Awake, so they exist before the host starts.</summary>
        public AtlasLibrary Atlases => atlases ?? throw new InvalidOperationException("The atlases are loaded in TowerBootstrap.Awake");

        AtlasLibrary? atlases;

        /// <summary>The host. It exists from Start on; reading it earlier throws.</summary>
        public SimHost Host => host ?? throw new InvalidOperationException("The host is created in TowerBootstrap.Start");

        /// <summary>The tower camera, made in Awake.</summary>
        public TowerCamera TowerCamera => towerCamera ?? throw new InvalidOperationException("The camera is made in TowerBootstrap.Awake");

        TowerCamera? towerCamera;
        SceneLighting? lighting;
        ChunkRenderer? chunkRenderer;
        GroundRenderer? ground;

        /// <summary>The structure renderer, made in Awake.</summary>
        public ChunkRenderer ChunkRenderer => chunkRenderer ?? throw new InvalidOperationException("The chunk renderer is made in TowerBootstrap.Awake");

        /// <summary>The ground, made in Awake.</summary>
        public GroundRenderer Ground => ground ?? throw new InvalidOperationException("The ground is made in TowerBootstrap.Awake");

        /// <summary>The newest frame taken from the host, null until the first one.</summary>
        public RenderFrame? Frame { get; private set; }

        /// <summary>Raised on the main thread each time Update takes a new frame.</summary>
        public event Action<RenderFrame>? FrameTaken;

        /// <summary>The tower to start with. Null means the default start.</summary>
        public TowerSource? StartSource { get; set; }

        /// <summary>The speed index the host starts at.</summary>
        public int InitialSpeed { get; set; } = 1;

        void Awake()
        {
            atlases = AtlasLibrary.LoadFromStreamingAssets();
            towerCamera = CreateCamera();
            lighting = SceneLighting.Create(towerCamera.GetComponent<Camera>());
            chunkRenderer = gameObject.AddComponent<ChunkRenderer>();
            chunkRenderer.Init(atlases, towerCamera.GetComponent<Camera>());
            ground = GroundRenderer.Create();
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
            host = new SimHost(new SimHostOptions { Log = new UnityLog(), InitialSpeed = InitialSpeed, Catalog = Atlases.Catalog });
            Application.quitting += ShutDownHost;
            host.Start(StartSource ?? DefaultStart());
        }

        /// <summary>TODO(Task 19): StartFlow decides the start. Until then a new local-only tower.</summary>
        static TowerSource DefaultStart()
        {
            var source = TowerSource.New(1);
            source.LocalOnly = true;
            return source;
        }

        void Update()
        {
            if (host == null) return;
            if (host.TryTakeFrame(out var frame))
            {
                Frame = frame;
                FrameTaken?.Invoke(frame);
            }
            host.DrainResults();
        }

        void ShutDownHost() => host?.Shutdown(QuitSaveLimit);

        void OnDestroy()
        {
            Application.quitting -= ShutDownHost;
            ShutDownHost();
            host?.Dispose();
            atlases?.Dispose();
            atlases = null;
            if (towerCamera != null) Destroy(towerCamera.gameObject);
            if (lighting != null) Destroy(lighting.gameObject);
            if (ground != null) Destroy(ground.gameObject);
            FrameTaken -= ApplyFrame;
        }
    }
}
