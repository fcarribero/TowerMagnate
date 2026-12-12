using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Commands sent together as one gesture (a build zone, a Topadora sweep) play their sound once:
    /// the first accepted command of a group plays its trigger, the rest of the group plays nothing.
    /// Commands are told apart by reference. A command never joined plays as usual.
    /// </summary>
    public sealed class SfxGroups
    {
        /// <summary>Groups remembered as already sounded; older ones are forgotten past this.</summary>
        const int Remembered = 32;

        /// <summary>Commands waiting for their result past this are dropped, as their tower is likely gone.</summary>
        const int MaxWaiting = 4096;

        readonly Dictionary<Command, string> waiting = new Dictionary<Command, string>(ByReference.Instance);
        readonly HashSet<string> sounded = new HashSet<string>();
        readonly Queue<string> soundedOrder = new Queue<string>();

        /// <summary>Puts the command in the group; its result's sound plays only if the group has not sounded yet.</summary>
        public void Join(Command command, string group)
        {
            if (waiting.Count >= MaxWaiting) waiting.Clear();
            waiting[command] = group;
        }

        /// <summary>
        /// The command's trigger to play, or null: a grouped command plays its trigger only when it is
        /// the group's first one with a sound. Called once per result.
        /// </summary>
        public string? Admit(Command command, string? trigger)
        {
            if (!waiting.TryGetValue(command, out var group)) return trigger;
            waiting.Remove(command);
            if (trigger == null || sounded.Contains(group)) return null;
            sounded.Add(group);
            soundedOrder.Enqueue(group);
            if (soundedOrder.Count > Remembered) sounded.Remove(soundedOrder.Dequeue());
            return trigger;
        }

        sealed class ByReference : IEqualityComparer<Command>
        {
            public static readonly ByReference Instance = new ByReference();

            public bool Equals(Command? x, Command? y) => ReferenceEquals(x, y);

            public int GetHashCode(Command obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
