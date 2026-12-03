using System.Collections.Concurrent;
using System.Linq;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Keeps every line the host writes, from any thread.</summary>
    public sealed class TestLog : ILog
    {
        readonly ConcurrentQueue<string> lines = new ConcurrentQueue<string>();

        public void Info(string message) => lines.Enqueue("info: " + message);

        public void Warning(string message) => lines.Enqueue("warning: " + message);

        public void Error(string message) => lines.Enqueue("error: " + message);

        public string[] Lines => lines.ToArray();

        public string[] Errors => lines.Where(line => line.StartsWith("error: ")).ToArray();
    }
}
