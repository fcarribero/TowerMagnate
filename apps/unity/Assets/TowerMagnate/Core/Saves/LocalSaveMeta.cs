using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What latest.json says about latest.tmsave. Step is -1 when the meta was rebuilt because the
    /// file was missing or did not match the save.
    /// </summary>
    public sealed class LocalSaveMeta
    {
        public double Step;
        public DateTimeOffset SavedLocalAt;
        /// <summary>The server's savedAt of the save this one follows, or null when not known.</summary>
        public DateTimeOffset? BasedOnServerSavedAt;
        public bool Uploaded;
        /// <summary>The length of latest.tmsave. LocalSaveStore.Write sets it.</summary>
        public long Bytes;

        public LocalSaveMeta Copy() => (LocalSaveMeta)MemberwiseClone();
    }
}
