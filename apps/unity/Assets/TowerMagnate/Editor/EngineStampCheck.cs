using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TowerMagnate.Client.Editor
{
    /// <summary>
    /// Checks on every domain reload that the engine DLL was built from the engine sources in the repository, by
    /// comparing the sources= line that scripts/unity/sync.ps1 writes to engine.stamp with a fresh hash.
    /// </summary>
    [InitializeOnLoad]
    internal static class EngineStampCheck
    {
        static EngineStampCheck()
        {
            var stampPath = Path.Combine(Application.dataPath, "Plugins", "TowerMagnate.Engine", "engine.stamp");
            var sources = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "packages", "engine-cs", "src"));
            var recorded = ReadSourcesLine(stampPath);
            if (recorded == null || !Directory.Exists(sources) || recorded != SourcesHash(sources))
            {
                Debug.LogError("Engine DLL is stale: run scripts/unity/sync.ps1");
            }
        }

        private static string? ReadSourcesLine(string stampPath)
        {
            if (!File.Exists(stampPath)) return null;
            foreach (var line in File.ReadAllLines(stampPath))
            {
                if (line.StartsWith("sources=", StringComparison.Ordinal)) return line.Substring("sources=".Length).Trim();
            }
            return null;
        }

        /// <summary>
        /// The hash of scripts/unity/UnityCommon.ps1 Get-EngineSourcesHash: SHA-256 (lowercase hex) over every
        /// *.cs file outside bin/ and obj/, in ordinal order of the path relative to src with '/' separators,
        /// each adding its UTF-8 path, a 0 byte, its bytes and a 0 byte.
        /// </summary>
        internal static string SourcesHash(string sources)
        {
            var prefix = sources.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var files = Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories);
            var relative = new System.Collections.Generic.List<string>(files.Length);
            foreach (var file in files)
            {
                var path = file.Substring(prefix.Length).Replace('\\', '/');
                var segments = path.Split('/');
                if (Array.IndexOf(segments, "bin") >= 0 || Array.IndexOf(segments, "obj") >= 0) continue;
                relative.Add(path);
            }
            relative.Sort(StringComparer.Ordinal);

            using var buffer = new MemoryStream();
            foreach (var path in relative)
            {
                var name = Encoding.UTF8.GetBytes(path);
                buffer.Write(name, 0, name.Length);
                buffer.WriteByte(0);
                var content = File.ReadAllBytes(Path.Combine(sources, path));
                buffer.Write(content, 0, content.Length);
                buffer.WriteByte(0);
            }
            using var sha = SHA256.Create();
            var digest = sha.ComputeHash(buffer.ToArray());
            var hex = new StringBuilder(digest.Length * 2);
            foreach (var b in digest) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }
    }
}
