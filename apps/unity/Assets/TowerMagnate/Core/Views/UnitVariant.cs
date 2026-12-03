namespace TowerMagnate.Client.Core
{
    /// <summary>The variant of a unit view: how the room looks, in the order of UnitViewSchema.</summary>
    public enum UnitVariant : byte
    {
        Empty,
        Occupied,
        Sleeping,
        Dirty,
        Infested,
        Disconnected,
    }
}
