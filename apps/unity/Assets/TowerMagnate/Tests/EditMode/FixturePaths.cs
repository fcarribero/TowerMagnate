using System.IO;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>The engine fixtures, found from the editor's working directory (apps/unity).</summary>
    internal static class FixturePaths
    {
        public static readonly string Root = Path.GetFullPath("../../packages/engine-cs/fixtures");

        /// <summary>The fixtures written by scripts/engine-cs/client-fixtures.ts.</summary>
        public static readonly string Client = Path.Combine(Root, "client");
    }
}
