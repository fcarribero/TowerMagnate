using System;
using System.Collections.Generic;
using System.IO;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Streams one track at a time through its own AudioSource, in the shuffled order of
    /// MusicPlaylist (port of apps/web/src/audio/musicPlayer.ts). Stop pauses and rewinds; Play
    /// starts the current track from its start; Next and Previous change the track and play only if
    /// music was playing. A track whose clip is missing is skipped. The AudioDirector makes it.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        const string Folder = "Music/";

        IReadOnlyList<MusicTrack> tracks = Array.Empty<MusicTrack>();
        MusicPlaylist playlist = new MusicPlaylist(0, new System.Random());
        Func<string, AudioClip?> load = _ => null;
        AudioSource source = null!;
        /// <summary>True once the source was seen playing since the last Play; only then does a stop mean the track ended.</summary>
        bool sawPlaying;

        /// <summary>The tracks of the manifest; empty when there is none ("Sin música").</summary>
        public IReadOnlyList<MusicTrack> Tracks => tracks;

        /// <summary>The index in Tracks of the current track, -1 with no tracks.</summary>
        public int Current => playlist.Current;

        /// <summary>True between Play and Stop; what settings.json keeps as music.playing.</summary>
        public bool Playing { get; private set; }

        /// <summary>Raised when the track or Playing changes.</summary>
        public event Action? Changed;

        /// <param name="load">Loads a Resources path; returns null (after its own warning) for a missing clip.</param>
        internal void Init(IReadOnlyList<MusicTrack> manifest, System.Random random, Func<string, AudioClip?> load)
        {
            tracks = manifest ?? throw new ArgumentNullException(nameof(manifest));
            this.load = load ?? throw new ArgumentNullException(nameof(load));
            playlist = new MusicPlaylist(tracks.Count, random);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            Cue();
        }

        public void Play()
        {
            if (tracks.Count == 0 || Playing) return;
            Playing = true;
            StartSource();
            Changed?.Invoke();
        }

        public void Stop()
        {
            if (!Playing) return;
            Playing = false;
            sawPlaying = false;
            source.Pause();
            source.time = 0f;
            Changed?.Invoke();
        }

        public void Next()
        {
            if (tracks.Count == 0) return;
            playlist.Next();
            Cue();
            if (Playing) StartSource();
            Changed?.Invoke();
        }

        public void Previous()
        {
            if (tracks.Count == 0) return;
            playlist.Previous();
            Cue();
            if (Playing) StartSource();
            Changed?.Invoke();
        }

        /// <summary>The music volume as a gain from 0 to 1; never ducked.</summary>
        public void SetVolume(float gain) => source.volume = Mathf.Clamp01(gain);

        /// <summary>Fills 256 bins with the spectrum of the music (Blackman-Harris); false when it is not playing.</summary>
        public bool SpectrumInto(float[] bins256)
        {
            if (!Playing || source == null || source.clip == null) return false;
            source.GetSpectrumData(bins256, 0, FFTWindow.BlackmanHarris);
            return true;
        }

        /// <summary>
        /// A track that ends goes to the next one. The end is the source no longer playing after it
        /// was seen playing since the last Play, so a run with no audio device (where isPlaying stays
        /// false) never advances, and neither does a track whose clip is missing.
        /// </summary>
        void Update()
        {
            if (!Playing || source.clip == null) return;
            if (source.isPlaying)
            {
                sawPlaying = true;
                return;
            }
            if (sawPlaying) Next();
        }

        void StartSource()
        {
            sawPlaying = false;
            if (source.clip == null) return;
            source.time = 0f;
            source.Play();
        }

        /// <summary>Puts the clip of the current track on the source, stopped at its start; a missing clip skips to the next track, once round the list at most.</summary>
        void Cue()
        {
            source.Stop();
            source.clip = null;
            for (var tried = 0; tried < tracks.Count; tried++)
            {
                var clip = load(Folder + Path.GetFileNameWithoutExtension(tracks[playlist.Current].File));
                if (clip != null)
                {
                    source.clip = clip;
                    return;
                }
                if (tried + 1 < tracks.Count) playlist.Next();
            }
        }
    }
}
