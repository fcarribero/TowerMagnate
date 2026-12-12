using NUnit.Framework;
using UnityEngine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// Mutes every sound while the EditMode tests run (the listener's master volume, so the sources
    /// still play and report as playing) and gives the volume back when they end.
    /// </summary>
    [SetUpFixture]
    public sealed class MuteDuringTests
    {
        float volume = 1f;

        [OneTimeSetUp]
        public void Mute()
        {
            volume = AudioListener.volume;
            AudioListener.volume = 0f;
        }

        [OneTimeTearDown]
        public void Restore() => AudioListener.volume = volume;
    }
}
