using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What a structure plan reads. Row and Covered take the dense level index (0 to 113), as
    /// LayoutSnapshot.Rows is stored, and return null where there is no row.
    /// </summary>
    public sealed class StructureSource
    {
        public Func<int, string?> Row = _ => null;
        /// <summary>1 to 3, or null while there is no main lobby.</summary>
        public int? MainLobbyHeight;
        /// <summary>Cells under a placed unit: 'u' under a unit, 'o' under a rooftop unit. Floor and basement are not drawn under 'u'.</summary>
        public Func<int, string?>? Covered;
    }
}
