using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Plays the sound effects and owns the MusicPlayer. Triggers come from the engine events, the
    /// command results and the UI clicks; SfxCues turns each frame's
    /// triggers into one batch, flushed once in LateUpdate. One-shots play on a pool of 8 sources
    /// (the oldest is stolen); each loop has a source of its own. An effect with a duck level (the
    /// alarms) lowers every other effect to it, 100 ms down and 300 ms up, linear; the music is not
    /// ducked. Gain is the manifest volume times the Efectos volume over 100, 0 when sound is off; a
    /// one-shot at gain 0 is skipped, a loop starts at gain 0 and is heard when the sound comes back.
    /// The rain (Ambience/rain, a 30-second loop outside the effects manifest) plays on a source of its own while the
    /// tower on screen has rain, fading in and out as RainFade says, at RainVolume times the Efectos
    /// volume and the duck. While it rains, ThunderTimer plays one of the thunder claps of
    /// Ambience/Thunder now and then, on a source of its own at ThunderVolume. The test hooks count what the director decided, not what the audio device did.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour, SfxSink
    {
        public const int OneShotSources = 8;
        public const double DuckDownMs = 100;
        public const double DuckUpMs = 300;

        const string SfxManifestPath = "Sfx/manifest";
        const string MusicManifestPath = "Music/manifest";
        const string SfxFolder = "Sfx/";
        const string RainClip = "Ambience/rain";
        const string ThunderFolder = "Ambience/Thunder";

        /// <summary>The gain of the rain at full level, before the Efectos volume.</summary>
        public const float RainVolume = 0.3f;

        /// <summary>The gain of a thunder clap, before the Efectos volume.</summary>
        public const float ThunderVolume = 0.5f;

        readonly Dictionary<string, SfxEffect> effects = new Dictionary<string, SfxEffect>(StringComparer.Ordinal);
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, int> played = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly AudioSource[] oneShots = new AudioSource[OneShotSources];
        readonly SfxEffect?[] oneShotEffects = new SfxEffect?[OneShotSources];
        readonly double[] oneShotStarted = new double[OneShotSources];
        readonly double[] oneShotEnds = new double[OneShotSources];
        readonly Dictionary<string, AudioSource> loopSources = new Dictionary<string, AudioSource>(StringComparer.Ordinal);
        readonly List<SfxEffect> loops = new List<SfxEffect>();
        readonly List<string> triggers = new List<string>(8);
        /// <summary>Decision event id to kind for the tower on screen; SfxTriggers stops only the alarm of a decision it knows.</summary>
        readonly Dictionary<string, string> openDecisions = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly DawnWatch dawn = new DawnWatch();
        readonly RainFade rain = new RainFade();
        AudioSource? rainSource;
        readonly ThunderTimer thunder = new ThunderTimer(new System.Random());
        AudioClip[] thunderClips = Array.Empty<AudioClip>();
        AudioSource? thunderSource;
        SfxCues cues = new SfxCues(Array.Empty<SfxEffect>());
        bool configured;
        float master = 1f;
        float duckFrom = 1f;
        float duckTarget = 1f;
        double duckStartMs;
        double duckLengthMs = DuckDownMs;
        float appliedDuck = 1f;
        bool gainsDirty;
        int epoch = UiEpoch.None;
        bool seedPending;

        /// <summary>The shuffle seed of a run that does not start the music.</summary>
        const int QuietRunSeed = 1;

        /// <summary>The music; set by Configure.</summary>
        public MusicPlayer Music { get; private set; } = null!;

        static double NowMs() => Time.realtimeSinceStartupAsDouble * 1000.0;

        /// <summary>Reads both manifests from Resources, loads the effects, applies the settings and starts the music when it was saved as playing.</summary>
        public void Configure(ClientSettings settings) => Configure(settings, true);

        /// <summary>
        /// As Configure; with startMusic false the music stays stopped whatever the settings say
        /// (shot, perf and test runs, which have no settings.json), and the shuffle has a fixed seed,
        /// so the Música window of a shot always shows the same first track.
        /// </summary>
        internal void Configure(ClientSettings settings, bool startMusic)
        {
            Configure(settings, ReadManifest(SfxManifestPath, SfxManifest.Parse), ReadManifest(MusicManifestPath, MusicManifest.Parse), startMusic);
        }

        /// <summary>As Configure, with the manifests given (tests).</summary>
        internal void Configure(ClientSettings settings, IReadOnlyList<SfxEffect> sfx, IReadOnlyList<MusicTrack> tracks, bool startMusic = true)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (configured) throw new InvalidOperationException("AudioDirector is configured once");
            configured = true;
            for (var index = 0; index < OneShotSources; index++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                oneShots[index] = source;
            }
            foreach (var effect in sfx)
            {
                effects[effect.Id] = effect;
                var clip = Load(SfxFolder + effect.Id);
                if (clip != null) clips[effect.Id] = clip;
            }
            cues = new SfxCues(sfx);
            var rainClip = Load(RainClip);
            if (rainClip != null)
            {
                rainSource = gameObject.AddComponent<AudioSource>();
                rainSource.playOnAwake = false;
                rainSource.loop = true;
                rainSource.clip = rainClip;
                rainSource.volume = 0f;
            }
            thunderClips = Resources.LoadAll<AudioClip>(ThunderFolder);
            Array.Sort(thunderClips, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (thunderClips.Length > 0)
            {
                thunderSource = gameObject.AddComponent<AudioSource>();
                thunderSource.playOnAwake = false;
                thunderSource.loop = false;
            }
            else
            {
                Debug.LogWarning("AudioDirector: Resources/" + ThunderFolder + " has no clips; it rains without thunder");
            }
            Music = gameObject.AddComponent<MusicPlayer>();
            Music.Init(tracks, startMusic ? new System.Random() : new System.Random(QuietRunSeed), Load);
            ApplySettings(settings);
            if (startMusic && settings.MusicPlaying) Music.Play();
        }

        /// <summary>Takes the Efectos and Música volumes and the sound switch; does not start or stop the music.</summary>
        public void ApplySettings(ClientSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            master = SfxGain.Master(settings.SoundMuted, settings.SoundVolume);
            if (Music != null) Music.SetVolume(SfxGain.Master(settings.SoundMuted, settings.MusicVolume));
            gainsDirty = true;
            ApplyGains(NowMs());
        }

        /// <summary>Adds a trigger to this frame's batch.</summary>
        public void Trigger(string trigger)
        {
            if (trigger == null) throw new ArgumentNullException(nameof(trigger));
            cues.Add(trigger);
        }

        /// <summary>Test hook: how many times the effect started (one-shot plays and loop starts).</summary>
        internal int PlayedCount(string id) => played.TryGetValue(id, out var count) ? count : 0;

        /// <summary>Test hook: true while the loop runs, also at gain 0.</summary>
        internal bool LoopRunning(string id)
        {
            foreach (var loop in loops)
            {
                if (loop.Id == id) return true;
            }
            return false;
        }

        /// <summary>Test hook: the gain the effect plays at now (manifest volume, Efectos volume, duck); 0 for an unknown effect.</summary>
        internal float GainOf(string id) => effects.TryGetValue(id, out var effect) ? Gain(effect, DuckAt(NowMs())) : 0f;

        /// <summary>Test hook: the fade level of the rain, 0 to 1.</summary>
        internal float RainLevel => rain.Level;

        /// <summary>Test hook: true while the rain source plays.</summary>
        internal bool RainPlaying => rainSource != null && rainSource.isPlaying;

        /// <summary>SimHost.EventRaised. Runs inside DrainResults, so it never throws.</summary>
        internal void OnEngineEvent(EngineEvent e, int towerEpoch)
        {
            try
            {
                if (!ObserveEpoch(towerEpoch)) return;
                triggers.Clear();
                SfxTriggers.ForEvent(e, triggers, openDecisions);
                for (var index = 0; index < triggers.Count; index++) cues.Add(triggers[index]);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>The commands sent as one gesture, which sound once between them (UiCommands.Sounds); null plays every command.</summary>
        public SfxGroups? Groups { get; set; }

        /// <summary>SimHost.CommandResolved. Runs inside DrainResults, so it never throws.</summary>
        internal void OnCommandResolved(Command command, CommandResult result)
        {
            try
            {
                var trigger = SfxTriggers.ForCommand(command, result);
                if (Groups != null) trigger = Groups.Admit(command, trigger);
                if (trigger != null) cues.Add(trigger);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>
        /// UiRoot.FrameUpdate: a newer tower stops every loop; its first running frame starts the
        /// alarms of the decisions it has open (a loaded tower); the
        /// clock passing 6:00 plays one of the dawn effects.
        /// </summary>
        internal void OnFrame(RenderFrame frame)
        {
            try
            {
                if (!ObserveEpoch(frame.TowerEpoch)) return;
                rain.Raining = RainFade.IsRaining(frame);
                if (seedPending && frame.Phase == HostPhase.Running)
                {
                    seedPending = false;
                    foreach (var decision in frame.Ui.Status.Decisions)
                    {
                        var start = decision.Kind == "bomb" ? SfxTriggers.EventBomb : decision.Kind == "fire" ? SfxTriggers.EventFire : null;
                        if (start == null) continue;
                        openDecisions[decision.Id] = decision.Kind;
                        cues.Add(start);
                    }
                }
                if (dawn.Passed(frame)) cues.Add(SfxTriggers.DayDawn);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>False for an older tower. A newer one stops the loops and forgets its decisions, as the web on a snapshot.</summary>
        bool ObserveEpoch(int towerEpoch)
        {
            if (towerEpoch == epoch) return true;
            if (epoch != UiEpoch.None && towerEpoch < epoch) return false;
            epoch = towerEpoch;
            cues.ClearLoops(this);
            openDecisions.Clear();
            seedPending = true;
            return true;
        }

        void Update()
        {
            var now = NowMs();
            UpdateDuckTarget(now);
            ApplyGains(now);
            UpdateRain(Time.unscaledDeltaTime, now);
            UpdateThunder(Time.unscaledDeltaTime, now);
        }

        /// <summary>Plays a thunder clap when the timer says so; the clap keeps ringing if the rain stops.</summary>
        void UpdateThunder(double seconds, double now)
        {
            if (thunderSource == null) return;
            thunderSource.volume = ThunderVolume * master * DuckAt(now);
            var clip = thunder.Advance(seconds, rain.Raining, thunderClips.Length);
            if (clip < 0 || thunderSource.volume <= 0f) return;
            thunderSource.PlayOneShot(thunderClips[clip]);
            Count(thunderClips[clip].name);
        }

        /// <summary>Moves the rain fade; starts the loop from its beginning when the rain comes and stops it once faded out.</summary>
        void UpdateRain(double seconds, double now)
        {
            if (rainSource == null) return;
            var audible = rain.Advance(seconds);
            rainSource.volume = RainVolume * master * DuckAt(now) * rain.Level;
            if (audible && !rainSource.isPlaying)
            {
                rainSource.time = 0f;
                rainSource.Play();
            }
            else if (!audible && rainSource.isPlaying)
            {
                rainSource.Stop();
            }
        }

        void LateUpdate()
        {
            cues.Flush(NowMs(), this);
        }

        void SfxSink.PlayOnce(SfxEffect effect)
        {
            if (!clips.TryGetValue(effect.Id, out var clip)) return;
            var now = NowMs();
            UpdateDuckTarget(now);
            var gain = Gain(effect, DuckAt(now));
            if (gain <= 0f) return;
            var slot = FreeSlot(now);
            var source = oneShots[slot];
            source.Stop();
            source.clip = clip;
            source.volume = gain;
            source.Play();
            oneShotEffects[slot] = effect;
            oneShotStarted[slot] = now;
            oneShotEnds[slot] = now + clip.length * 1000.0;
            Count(effect.Id);
            if (effect.DuckOthers.HasValue) UpdateDuckTarget(now);
        }

        void SfxSink.StartLoop(SfxEffect effect)
        {
            if (!clips.TryGetValue(effect.Id, out var clip) || loops.Contains(effect)) return;
            if (!loopSources.TryGetValue(effect.Id, out var source))
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                loopSources[effect.Id] = source;
            }
            loops.Add(effect);
            var now = NowMs();
            UpdateDuckTarget(now);
            source.clip = clip;
            source.loop = true;
            source.volume = Gain(effect, DuckAt(now));
            source.Play();
            Count(effect.Id);
        }

        void SfxSink.StopLoop(SfxEffect effect)
        {
            if (!loops.Remove(effect)) return;
            if (loopSources.TryGetValue(effect.Id, out var source)) source.Stop();
            UpdateDuckTarget(NowMs());
        }

        void Count(string id) => played[id] = PlayedCount(id) + 1;

        /// <summary>A source whose clip ended, else the one that started first.</summary>
        int FreeSlot(double now)
        {
            var oldest = 0;
            for (var index = 0; index < OneShotSources; index++)
            {
                if (oneShotEffects[index] == null || oneShotEnds[index] <= now) return index;
                if (oneShotStarted[index] < oneShotStarted[oldest]) oldest = index;
            }
            return oldest;
        }

        float Gain(SfxEffect effect, float duck) => effect.Volume * master * (effect.DuckOthers.HasValue ? 1f : duck);

        /// <summary>The lowest duck level of the ducking effects playing (loops, and one-shots until their clip ends); 1 when none. A change starts a ramp from where the duck is now.</summary>
        void UpdateDuckTarget(double now)
        {
            var target = 1f;
            for (var index = 0; index < loops.Count; index++)
            {
                var level = loops[index].DuckOthers;
                if (level.HasValue && level.Value < target) target = level.Value;
            }
            for (var index = 0; index < OneShotSources; index++)
            {
                var effect = oneShotEffects[index];
                if (effect == null || !effect.DuckOthers.HasValue || oneShotEnds[index] <= now) continue;
                if (effect.DuckOthers.Value < target) target = effect.DuckOthers.Value;
            }
            if (target == duckTarget) return;
            var current = DuckAt(now);
            duckFrom = current;
            duckTarget = target;
            duckStartMs = now;
            duckLengthMs = target < current ? DuckDownMs : DuckUpMs;
        }

        /// <summary>The duck level at the time given: a linear ramp from duckFrom to duckTarget.</summary>
        float DuckAt(double now)
        {
            var t = (now - duckStartMs) / duckLengthMs;
            if (t >= 1.0) return duckTarget;
            if (t <= 0.0) return duckFrom;
            return duckFrom + (duckTarget - duckFrom) * (float)t;
        }

        /// <summary>Sets the volume of every effect source while the duck moves or after a settings change; nothing otherwise.</summary>
        void ApplyGains(double now)
        {
            var duck = DuckAt(now);
            if (!gainsDirty && duck == appliedDuck) return;
            gainsDirty = false;
            appliedDuck = duck;
            for (var index = 0; index < OneShotSources; index++)
            {
                var effect = oneShotEffects[index];
                if (effect == null || oneShots[index] == null) continue;
                oneShots[index].volume = Gain(effect, duck);
            }
            for (var index = 0; index < loops.Count; index++)
            {
                if (loopSources.TryGetValue(loops[index].Id, out var source)) source.volume = Gain(loops[index], duck);
            }
        }

        /// <summary>Loads a clip from Resources; a missing one logs one warning per path and gives null.</summary>
        AudioClip? Load(string path)
        {
            var clip = Resources.Load<AudioClip>(path);
            if (clip == null && warned.Add(path)) Debug.LogWarning("AudioDirector: Resources/" + path + " is missing; it is skipped");
            return clip;
        }

        /// <summary>A manifest from Resources; a missing or broken one logs an error and gives an empty list, so the game runs without that sound.</summary>
        static IReadOnlyList<T> ReadManifest<T>(string path, Func<string, IReadOnlyList<T>> parse)
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogError("AudioDirector: Resources/" + path + " is missing");
                return Array.Empty<T>();
            }
            try
            {
                return parse(asset.text);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                Debug.LogError("AudioDirector: Resources/" + path + " does not parse: " + exception.Message);
                return Array.Empty<T>();
            }
        }
    }
}
