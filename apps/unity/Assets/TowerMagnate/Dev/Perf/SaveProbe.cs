using TowerMagnate.Client.Core;
using TowerMagnate.Client.Scene;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// Times one save during a measured run (DevRequest.ProbeSave) and the worst main-thread frame
    /// while it runs. Only for a local-only tower: nothing is uploaded or written either way.
    /// PerfRecorder starts it.
    /// </summary>
    [RequireComponent(typeof(TowerBootstrap))]
    public sealed class SaveProbe : MonoBehaviour
    {
        TowerBootstrap bootstrap = null!;
        float worstFrameMs;

        /// <summary>True from Begin until the answer or the failure.</summary>
        public bool Running { get; private set; }

        /// <summary>True once the answer came.</summary>
        public bool Done { get; private set; }

        /// <summary>The frame Begin ran in; its request allocates on the main thread.</summary>
        public int RequestFrame { get; private set; } = -1;

        public SaveTimings Timings { get; private set; }

        /// <summary>The frame the answer came in.</summary>
        public int AnswerFrame { get; private set; } = -1;

        /// <summary>The longest frame (Time.unscaledDeltaTime) from the request to the answer, in milliseconds.</summary>
        public float MaxFrameMsDuringSave => worstFrameMs;

        void Awake()
        {
            bootstrap = GetComponent<TowerBootstrap>();
            enabled = false;
        }

        /// <summary>Sends the request when the running tower is local-only; returns false and does nothing otherwise.</summary>
        public bool Begin()
        {
            var frame = bootstrap.Frame;
            if (Running || Done || frame == null || frame.Phase != HostPhase.Running || frame.Save != SaveStatus.LocalOnly) return false;
            Running = true;
            RequestFrame = Time.frameCount;
            worstFrameMs = 0;
            enabled = true;
            bootstrap.Host.Dev(DevRequest.ProbeSave(Answered), Failed);
            return true;
        }

        void Answered(SaveTimings timings)
        {
            Timings = timings;
            AnswerFrame = Time.frameCount;
            // This frame's delta is the last frame of the save; LateUpdate will not see it.
            var ms = Time.unscaledDeltaTime * 1000f;
            if (ms > worstFrameMs) worstFrameMs = ms;
            Running = false;
            Done = true;
            enabled = false;
        }

        void Failed(string error)
        {
            Debug.LogError("SaveProbe: the save probe failed: " + error);
            Running = false;
            enabled = false;
        }

        void LateUpdate()
        {
            // The request frame's own time is the frame before the request was sent.
            if (!Running || Time.frameCount == RequestFrame) return;
            var ms = Time.unscaledDeltaTime * 1000f;
            if (ms > worstFrameMs) worstFrameMs = ms;
        }
    }
}
