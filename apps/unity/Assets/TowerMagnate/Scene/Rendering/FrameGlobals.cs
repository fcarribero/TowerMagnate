using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The shader globals that change every rendered frame: _LerpT (RenderClock.T), _AnimMs
    /// (AnimationClock.WrappedMs), _RevealMs (the clock a construction site's stage rises on,
    /// ConstructionReveal.WrapClock of AnimationClock.NowMs, as SiteReveal.StartMs is stamped),
    /// _NightWeight (how much of the night look the sky shows at the render step) and _GameSpeed (the speed multiplier). Set once per rendered frame by
    /// TowerBootstrap. This is the only writer of _NightWeight.
    /// </summary>
    public static class FrameGlobals
    {
        static readonly int LerpTId = Shader.PropertyToID("_LerpT");
        static readonly int AnimMsId = Shader.PropertyToID("_AnimMs");
        static readonly int RevealMsId = Shader.PropertyToID("_RevealMs");
        static readonly int NightWeightId = Shader.PropertyToID("_NightWeight");
        static readonly int GameSpeedId = Shader.PropertyToID("_GameSpeed");

        /// <summary>Test hook: the _NightWeight last set.</summary>
        public static float NightWeight { get; private set; }

        public static void Apply(RenderClock render, AnimationClock animation, int speedMultiplier)
        {
            NightWeight = (float)TimeOfDay.PhaseWeight(TimeOfDay.PhaseAt(render.RenderStep), SkyTime.Night);
            Shader.SetGlobalFloat(LerpTId, render.T);
            Shader.SetGlobalFloat(AnimMsId, animation.WrappedMs);
            Shader.SetGlobalFloat(RevealMsId, ConstructionReveal.WrapClock(animation.NowMs));
            Shader.SetGlobalFloat(NightWeightId, NightWeight);
            Shader.SetGlobalFloat(GameSpeedId, speedMultiplier);
        }
    }
}
