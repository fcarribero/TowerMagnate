using System;
using System.Collections.Generic;
using System.Globalization;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The looks drawn so far, one entry per person id and carrying and uniform pair, each computed
    /// once. Simulation thread only. The main thread reads the Entries array, Count, Version and
    /// Generation from the render frame. It uploads only the appended range when the version changed,
    /// and uploads everything when the generation changed.
    /// A person's kind can change (a prospect becomes a resident), so the key holds the kind too.
    /// Nothing here throws: an unknown kind is drawn as a customer and a subject missing from the
    /// atlas uses frame 0; each distinct case is counted and listed in Problems once.
    /// The table only grows, so the people builder calls ShouldReset with the live people count and
    /// Reset when it says so, then rebuilds every index it holds. A look is a pure function of its
    /// key, so a reset loses nothing.
    /// </summary>
    public sealed class LookTable
    {
        readonly AtlasCatalog catalog;
        readonly Dictionary<long, int> indexOfKey = new Dictionary<long, int>();

        public PersonLookGpu[] Entries { get; private set; } = new PersonLookGpu[256];
        public int Count { get; private set; }
        /// <summary>Bumps on every append.</summary>
        public int Version { get; private set; }
        /// <summary>Bumps on Reset. The uploader re-uploads everything when it changes.</summary>
        public int Generation { get; private set; }
        /// <summary>
        /// How many IndexOf calls used a fallback (unknown kind or missing subject), counting each
        /// call once. The people builder calls IndexOf only when a slot's person, kind, carrying or
        /// uniform changed, so under the host this counts look changes, not people per frame.
        /// </summary>
        public int FallbackCount { get; private set; }
        /// <summary>One line per distinct unknown kind or missing subject.</summary>
        public IReadOnlyCollection<string> Problems => problems;

        readonly HashSet<string> problems = new HashSet<string>();

        /// <summary>The entry count past which a reset is due: more than max(4096, 3 * live people).</summary>
        public bool ShouldReset(int livePeople) => Count > Math.Max(4096, 3L * livePeople);

        /// <summary>
        /// Drops every entry and keeps the array capacity. Existing indices become invalid. The
        /// entries go into a new array, because the main thread may still be reading the old one
        /// through a frame published before the reset.
        /// </summary>
        public void Reset()
        {
            Entries = new PersonLookGpu[Entries.Length];
            indexOfKey.Clear();
            Count = 0;
            Generation++;
        }

        public LookTable(AtlasCatalog catalog)
        {
            this.catalog = catalog;
            standFrame = StandFrame;
        }

        /// <summary>StandFrame as a delegate made once, so a new look allocates no delegate.</summary>
        readonly Func<string, uint> standFrame;

        /// <summary>The entry of a person, appended on first use. The look hashes the id string "p" + personId, as the web does.</summary>
        public int IndexOf(double personId, string kind, bool carrying, bool uniform)
        {
            var kindSlot = PersonLook.KindIndex(kind);
            if (kindSlot < 0) kindSlot = PersonLook.Kinds.Length;
            var key = ((long)personId * (PersonLook.Kinds.Length + 1) + kindSlot) * 4 + (carrying ? 2 : 0) + (uniform ? 1 : 0);
            if (indexOfKey.TryGetValue(key, out var index)) return index;

            if (kindSlot == PersonLook.Kinds.Length) Report("kind " + kind);
            var look = PersonLook.Compute("p" + ((long)personId).ToString(CultureInfo.InvariantCulture), kind, carrying, uniform);
            if (Count == Entries.Length)
            {
                var grown = new PersonLookGpu[Entries.Length * 2];
                Array.Copy(Entries, grown, Count);
                Entries = grown;
            }
            Entries[Count] = EntryOf(look, standFrame);
            index = Count++;
            indexOfKey.Add(key, index);
            Version++;
            return index;
        }

        /// <summary>
        /// The look as the people shaders read it, with each layer's stand frame from standFrame. The
        /// portraits (PersonWindowModel.PortraitLook) build theirs the same way.
        /// </summary>
        public static PersonLookGpu EntryOf(in LookData look, Func<string, uint> standFrame) => new PersonLookGpu
        {
            skin = look.Skin,
            hair = look.Hair,
            shirt = look.Shirt,
            pants = look.Pants,
            scaleX = look.ScaleX,
            scaleY = look.ScaleY,
            pantsFrame = standFrame(look.PantsSubject),
            shirtFrame = standFrame(look.ShirtSubject),
            skinFrame = standFrame(look.SkinSubject),
            hairFrame = standFrame(look.HairSubject),
            fixedFrame = standFrame(look.FixedSubject),
        };

        uint StandFrame(string subject)
        {
            var sprite = catalog.PeopleFrames(subject);
            if (sprite.IsNone)
            {
                Report("subject " + subject);
                return 0;
            }
            return sprite.Index;
        }

        void Report(string problem)
        {
            FallbackCount++;
            problems.Add(problem);
        }
    }
}
