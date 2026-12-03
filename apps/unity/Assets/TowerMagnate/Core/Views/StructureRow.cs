namespace TowerMagnate.Client.Core
{
    /// <summary>One built level: a mark per column. '.' is empty, 'f' floor, 'l' lobby and 'r' ruins.</summary>
    public sealed class StructureRow
    {
        public readonly string Cells;

        public StructureRow(string cells)
        {
            Cells = cells;
        }
    }
}
