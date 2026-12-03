using System.Collections.Generic;
using UnityEngine;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The client's own enabled components in the scene (every MonoBehaviour in a TowerMagnate
    /// namespace) except PerfRecorder and SaveProbe. Turning them off for a few seconds leaves only
    /// Unity's own main-thread work, which gives the baseline that main-thread allocations are
    /// compared against (PerfRecorder and AllocationTests). The simulation thread keeps running.
    /// </summary>
    public sealed class ClientComponents
    {
        readonly List<MonoBehaviour> found = new List<MonoBehaviour>();

        /// <summary>Finds the enabled client components and disables them. Allocates.</summary>
        public void Disable()
        {
            found.Clear();
            foreach (var component in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!component.enabled || component is PerfRecorder || component is SaveProbe) continue;
                var space = component.GetType().Namespace;
                if (space == null || !space.StartsWith("TowerMagnate", System.StringComparison.Ordinal)) continue;
                found.Add(component);
                component.enabled = false;
            }
        }

        /// <summary>Enables what Disable turned off.</summary>
        public void Enable()
        {
            foreach (var component in found)
            {
                if (component != null) component.enabled = true;
            }
            found.Clear();
        }

        /// <summary>How many components the last Disable turned off.</summary>
        public int Count => found.Count;
    }
}
