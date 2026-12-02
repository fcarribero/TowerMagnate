using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of people.ts. Only createPersonPool so far, which createTower needs; the rest of the
    /// module comes with Task 8. Inside this namespace `People` is this class, so the shared one is
    /// written `Shared.People`.
    /// </summary>
    public static class People
    {
        /// <summary>An empty pool; the next person gets id 1.</summary>
        public static PersonPool CreatePersonPool() => new PersonPool { NextId = 1 };
    }
}
