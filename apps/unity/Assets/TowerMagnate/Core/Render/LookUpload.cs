using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>Which looks PeopleRenderer sends to the GPU for a taken frame.</summary>
    public static class LookUpload
    {
        /// <summary>
        /// The first look index to upload; the frame's looks from it up to lookCount go up. A new
        /// table generation (LookTable.Reset) or a new GPU buffer takes every entry again. Within a
        /// generation the table only appends and never rewrites an entry below its count, so the
        /// new entries are found by count alone: LookVersion is not needed.
        /// </summary>
        public static int FirstToUpload(int uploadedGeneration, int uploadedCount, int generation, int lookCount, bool newBuffer)
        {
            if (newBuffer || generation != uploadedGeneration) return 0;
            return Math.Min(uploadedCount, lookCount);
        }
    }
}
