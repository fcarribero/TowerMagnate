using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Dev
{
    /// <summary>
    /// The client's own enabled components in the scene (every MonoBehaviour in a TowerMagnate
    /// namespace) except PerfRecorder and SaveProbe, and every enabled UIDocument, so the baseline
    /// has no UI panel work either. Turning them off for a few seconds leaves only Unity's own
    /// main-thread work, which gives the baseline that main-thread allocations are compared against
    /// (PerfRecorder and AllocationTests). The simulation thread keeps running.
    /// </summary>
    public sealed class ClientComponents
    {
        readonly List<MonoBehaviour> found = new List<MonoBehaviour>();
        readonly List<UIDocument> documents = new List<UIDocument>();

        /// <summary>Finds the enabled client components and disables them. Allocates.</summary>
        public void Disable()
        {
            found.Clear();
            documents.Clear();
            foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (!document.enabled) continue;
                documents.Add(document);
                document.enabled = false;
            }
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
            foreach (var document in documents)
            {
                if (document != null) document.enabled = true;
            }
            documents.Clear();
        }

        /// <summary>How many components the last Disable turned off, UIDocuments included.</summary>
        public int Count => found.Count + documents.Count;
    }
}
