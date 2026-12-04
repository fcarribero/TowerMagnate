using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>What an inspection window looks at. Units and construction sites share Unit.</summary>
    public enum InspectKind
    {
        Unit,
        Person,
        Shaft,
        Lobby,
    }

    /// <summary>
    /// One watched thing: a unit or site id ("u12"), a person id ("p34"), a shaft id ("s5") or a lobby
    /// id as the web names it ("l1x40").
    /// </summary>
    public readonly struct InspectTarget : IEquatable<InspectTarget>
    {
        public readonly InspectKind Kind;
        public readonly string Id;

        public InspectTarget(InspectKind kind, string id)
        {
            Kind = kind;
            Id = id ?? throw new ArgumentNullException(nameof(id));
        }

        public static InspectTarget Unit(string id) => new InspectTarget(InspectKind.Unit, id);

        public static InspectTarget Person(string id) => new InspectTarget(InspectKind.Person, id);

        public static InspectTarget Shaft(string id) => new InspectTarget(InspectKind.Shaft, id);

        public static InspectTarget Lobby(string id) => new InspectTarget(InspectKind.Lobby, id);

        /// <summary>False for the default value, which no slot watches.</summary>
        public bool IsSet => Id != null;

        public bool Equals(InspectTarget other) => Kind == other.Kind && string.Equals(Id, other.Id, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is InspectTarget other && Equals(other);

        public override int GetHashCode() => ((int)Kind * 397) ^ (Id == null ? 0 : StringComparer.Ordinal.GetHashCode(Id));

        public static bool operator ==(InspectTarget left, InspectTarget right) => left.Equals(right);

        public static bool operator !=(InspectTarget left, InspectTarget right) => !left.Equals(right);

        public override string ToString() => Kind + " " + (Id ?? "(none)");
    }

    /// <summary>
    /// What a slot holds: nothing (or a target just watched and not built yet), a view of a target
    /// that exists, or a target that is not in the tower. A window shows its view only while Live and
    /// sends no command for a Gone target.
    /// </summary>
    public enum SlotStatus
    {
        Empty,
        Live,
        Gone,
    }

    /// <summary>A view that a frame copies from the refresher's master copy, reusing its own objects.</summary>
    public interface IInspectionView<in T>
    {
        void CopyFrom(T source);
    }

    /// <summary>
    /// One watched target and its view. Version moves on every refresh and every change of target or
    /// status, so a frame copies the slot only when its own Version differs. View is made once per slot
    /// and filled again in place.
    /// </summary>
    public sealed class InspectionSlot<T> where T : class, IInspectionView<T>, new()
    {
        public InspectTarget Target;
        public SlotStatus Status;
        public int Version;
        /// <summary>Meaningful only while Status is Live.</summary>
        public readonly T View = new T();

        public void CopyFrom(InspectionSlot<T> source)
        {
            Target = source.Target;
            Status = source.Status;
            Version = source.Version;
            if (source.Status == SlotStatus.Live) View.CopyFrom(source.View);
        }
    }

    static class InspectCopy
    {
        public static void List<T>(List<T> source, List<T> target)
        {
            target.Clear();
            for (var index = 0; index < source.Count; index++) target.Add(source[index]);
        }

        public static void Dictionary<TValue>(Dictionary<string, TValue> source, Dictionary<string, TValue> target)
        {
            target.Clear();
            foreach (var pair in source) target[pair.Key] = pair.Value;
        }
    }
}
