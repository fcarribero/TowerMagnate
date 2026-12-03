using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>Writes the host's lines to the Unity log. Debug.Log is safe to call from the simulation thread.</summary>
    public sealed class UnityLog : ILog
    {
        const string Prefix = "sim: ";

        public void Info(string message) => Debug.Log(Prefix + message);

        public void Warning(string message) => Debug.LogWarning(Prefix + message);

        public void Error(string message) => Debug.LogError(Prefix + message);
    }
}
