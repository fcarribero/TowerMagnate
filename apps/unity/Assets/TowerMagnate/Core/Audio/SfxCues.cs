using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>Where the cues end up: the audio sources of the AudioDirector.</summary>
    public interface SfxSink
    {
        void PlayOnce(SfxEffect e);
        void StartLoop(SfxEffect e);
        void StopLoop(SfxEffect e);
    }

    /// <summary>
    /// The cue rules of apps/web/src/audio/sfxCues.ts and sfxTriggers.ts: each trigger sounds once per
    /// batch, an alarm replaces the notice sound, one-shots keep their minimum interval, loops start once
    /// and stop on their stop trigger. Nothing is allocated for empty batches or known triggers.
    /// </summary>
    public sealed class SfxCues
    {
        readonly Dictionary<string, SfxEffect> byTrigger = new Dictionary<string, SfxEffect>();
        readonly Dictionary<string, SfxEffect> byStopTrigger = new Dictionary<string, SfxEffect>();
        readonly Dictionary<string, double> lastStartedAt = new Dictionary<string, double>();
        readonly HashSet<string> running = new HashSet<string>();
        readonly List<SfxEffect> runningEffects = new List<SfxEffect>();
        readonly List<string> batch = new List<string>();

        public SfxCues(IReadOnlyList<SfxEffect> effects)
        {
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            foreach (var effect in effects)
            {
                byTrigger[effect.Trigger] = effect;
                if (effect.Loop && effect.StopTrigger != null) byStopTrigger[effect.StopTrigger] = effect;
            }
        }

        public void Add(string trigger) => batch.Add(trigger);

        public void Flush(double nowMs, SfxSink sink)
        {
            if (batch.Count == 0) return;
            var alarm = batch.Contains(SfxTriggers.EventBomb) || batch.Contains(SfxTriggers.EventFire);
            for (var i = 0; i < batch.Count; i++)
            {
                var trigger = batch[i];
                if (batch.IndexOf(trigger) != i) continue;
                if (alarm && trigger == SfxTriggers.NoticeShow) continue;
                if (byStopTrigger.TryGetValue(trigger, out var loop))
                {
                    if (running.Remove(loop.Id))
                    {
                        runningEffects.Remove(loop);
                        sink.StopLoop(loop);
                    }
                    continue;
                }
                if (!byTrigger.TryGetValue(trigger, out var effect)) continue;
                if (effect.Loop)
                {
                    if (running.Add(effect.Id))
                    {
                        runningEffects.Add(effect);
                        sink.StartLoop(effect);
                    }
                    continue;
                }
                if (lastStartedAt.TryGetValue(effect.Id, out var last) && nowMs - last < effect.MinIntervalMs) continue;
                lastStartedAt[effect.Id] = nowMs;
                sink.PlayOnce(effect);
            }
            batch.Clear();
        }

        /// <summary>Stops every running loop and drops the batch; the tower was replaced.</summary>
        public void ClearLoops(SfxSink sink)
        {
            batch.Clear();
            foreach (var effect in runningEffects) sink.StopLoop(effect);
            runningEffects.Clear();
            running.Clear();
        }
    }

    /// <summary>The gain rules of sfxPlayer.ts.</summary>
    public static class SfxGain
    {
        /// <summary>The Efectos volume (0 to 100) as a gain; 0 when sound is off.</summary>
        public static float Master(bool muted, int volume) => muted ? 0f : Math.Max(0, Math.Min(100, volume)) / 100f;

        /// <summary>The lowest duck level of the playing alarms; 1 when none duck.</summary>
        public static float Duck(IEnumerable<float> activeDuckLevels)
        {
            var level = 1f;
            foreach (var l in activeDuckLevels) if (l < level) level = l;
            return level;
        }
    }
}
