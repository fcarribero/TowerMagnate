using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The atlas catalog of StreamingAssets/Art, parsed once without loading any texture.</summary>
    internal static class TestCatalog
    {
        static AtlasCatalog? catalog;

        public static AtlasCatalog Instance => catalog ??= Load();

        static AtlasCatalog Load()
        {
            var sources = new List<(string name, string json, int width, int height)>();
            var directory = Path.GetFullPath("Assets/StreamingAssets/Art");
            foreach (var png in Directory.GetFiles(directory, "*.png").OrderBy(p => p, StringComparer.Ordinal))
            {
                var jsonPath = Path.ChangeExtension(png, ".json");
                if (!File.Exists(jsonPath)) continue;
                // A PNG stores its width and height as big-endian ints at byte 16 and 20.
                var header = new byte[24];
                using (var stream = File.OpenRead(png)) stream.Read(header, 0, header.Length);
                var width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                var height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                sources.Add((Path.GetFileNameWithoutExtension(png), File.ReadAllText(jsonPath), width, height));
            }
            return AtlasCatalog.Parse(sources);
        }
    }
}
