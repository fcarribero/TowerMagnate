namespace TowerMagnate.Client.Core
{
    /// <summary>One built level: a mark per column. '.' is empty, 'f' floor, 'l' lobby and 'r' ruins.</summary>
    public sealed class StructureRow
    {
        public readonly string Cells;

        /// <summary>
        /// The structure alone, '.', 'f' or 'l' per column, for a row that has ruins: the engine keeps the
        /// floor or lobby under a ruin, and Cells writes 'r' over it. Null when the row has no ruins, so
        /// Cells is the structure.
        /// </summary>
        public readonly string? Structure;

        public StructureRow(string cells, string? structure = null)
        {
            Cells = cells;
            Structure = structure;
        }

        /// <summary>The structure mark of a column, with ruins read as what they stand on.</summary>
        public char StructureAt(int column) => (Structure ?? Cells)[column];
    }
}
