using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// Port of outfit.ts. What the person wears: "uniform" for a police officer, maid, builder, cleaner
    /// or doctor in work clothes, otherwise null for civilian clothes.
    /// </summary>
    public static class Outfit
    {
        public static string? OutfitOf(PersonPool pool, int slot)
        {
            if (PolicePhase.IsPolice(pool, slot))
                return PolicePhase.IsPhaseUniform(PolicePhase.PolicePhaseAt(pool, slot)) ? "uniform" : null;
            if (Housekeeping.IsMaid(pool, slot))
                return Housekeeping.MaidWearsUniform(Housekeeping.MaidTaskAt(pool, slot)) ? "uniform" : null;
            if (Construction.IsBuilder(pool, slot)) return Construction.BuilderWearsUniform(pool, slot) ? "uniform" : null;
            if (Cleaning.IsCleaner(pool, slot)) return Cleaning.CleanerWearsUniform(pool, slot) ? "uniform" : null;
            if (Doctors.IsDoctor(pool, slot)) return Doctors.DoctorWearsUniform(pool, slot) ? "uniform" : null;
            return null;
        }
    }
}
