using System;
using System.Collections.Generic;
using System.Globalization;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The looks drawn so far, one entry per person id and carrying and uniform pair, each computed
    /// once. Simulation thread only. The main thread reads the Entries array, Count and Version from
    /// the render frame and uploads the appended range when the version changed.
    /// </summary>
    public sealed class LookTable
    {
        readonly AtlasCatalog catalog;
        readonly Dictionary<long, int> indexOfKey = new Dictionary<long, int>();

        public PersonLookGpu[] Entries { get; private set; } = new PersonLookGpu[256];
        public int Count { get; private set; }
        /// <summary>Bumps on every append.</summary>
        public int Version { get; private set; }

        public LookTable(AtlasCatalog catalog)
        {
            this.catalog = catalog;
        }

        /// <summary>The entry of a person, appended on first use. The look hashes the id string "p" + personId, as the web does.</summary>
        public int IndexOf(double personId, string kind, bool carrying, bool uniform)
        {
            var key = (long)personId * 4 + (carrying ? 2 : 0) + (uniform ? 1 : 0);
            if (indexOfKey.TryGetValue(key, out var index)) return index;

            var look = PersonLook.Compute("p" + ((long)personId).ToString(CultureInfo.InvariantCulture), kind, carrying, uniform);
            if (Count == Entries.Length)
            {
                var grown = new PersonLookGpu[Entries.Length * 2];
                Array.Copy(Entries, grown, Count);
                Entries = grown;
            }
            Entries[Count] = new PersonLookGpu
            {
                skin = look.Skin,
                hair = look.Hair,
                shirt = look.Shirt,
                pants = look.Pants,
                scaleX = look.ScaleX,
                scaleY = look.ScaleY,
                pantsFrame = StandFrame(look.PantsSubject),
                shirtFrame = StandFrame(look.ShirtSubject),
                skinFrame = StandFrame(look.SkinSubject),
                hairFrame = StandFrame(look.HairSubject),
                fixedFrame = StandFrame(look.FixedSubject),
            };
            index = Count++;
            indexOfKey.Add(key, index);
            Version++;
            return index;
        }

        uint StandFrame(string subject)
        {
            var sprite = catalog.PeopleFrames(subject);
            if (sprite.IsNone) throw new InvalidOperationException("The people atlas has no " + subject);
            return sprite.Index;
        }
    }
}
