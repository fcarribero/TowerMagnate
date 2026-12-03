using System;
using System.IO;
using TowerMagnate.Client.Core;
using UnityEngine;

namespace TowerMagnate.Client.Scene
{
    /// <summary>
    /// The dev towers in StreamingAssets/DevTowers. Load reads the file on the calling thread; the
    /// host parses it on the simulation thread. Dev towers are local-only sessions.
    /// </summary>
    public static class DevTowers
    {
        public static readonly string[] Names =
        {
            "hundred-floor", "vertical-slice", "ten-floor-office", "every-unit",
            "event-showcase", "vip-wedding", "bomb-search", "full-15k",
        };

        const string SaveTower = "full-15k";

        public static TowerSource Load(string name)
        {
            if (Array.IndexOf(Names, name) < 0) throw new ArgumentException("Unknown dev tower: " + name, nameof(name));
            var folder = Path.Combine(Application.streamingAssetsPath, "DevTowers");
            var source = name == SaveTower
                ? TowerSource.FromGzip(File.ReadAllBytes(Path.Combine(folder, SaveTower + ".tmsave")))
                : TowerSource.FromJson(File.ReadAllText(Path.Combine(folder, "state-" + name + ".json")));
            source.LocalOnly = true;
            source.Label = "dev tower " + name;
            return source;
        }
    }
}
