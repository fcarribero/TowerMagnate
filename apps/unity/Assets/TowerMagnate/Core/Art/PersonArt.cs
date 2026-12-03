using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Which sprites show people, from their ids. The client never draws a person baked into a prop
    /// or unit sprite: people are drawn by the people renderer only. A prop sprite whose subject or
    /// look names a person or a person's state is drawn in its idle look instead; a unit state that
    /// shows people is drawn from a people-free state of the same unit.
    /// </summary>
    public static class PersonArt
    {
        /// <summary>Words that, in a sprite's subject or state, mean the sprite shows a person.</summary>
        public static readonly string[] Words = { "occupied", "sleep", "maid", "guest", "worker", "person", "people" };

        /// <summary>
        /// Unit states whose art shows people besides Words: shop and food customers (busy), a cinema
        /// audience (show) and party guests (party). Found by looking at the units atlas.
        /// </summary>
        public static readonly string[] UnitStateWords = { "busy", "show", "party" };

        const string UndergroundSuffix = "-underground";

        /// <summary>Whether a prop, lobby or rooftop sprite id names a person past its atlas name, such as "condo/bed/sleep".</summary>
        public static bool ShowsAPerson(string spriteId)
        {
            var slash = spriteId.IndexOf('/');
            return ContainsAny(spriteId, slash + 1, Words);
        }

        /// <summary>Whether a unit sprite id such as "units/security/occupied_day" shows people, from its state.</summary>
        public static bool UnitSpriteShowsAPerson(string spriteId)
        {
            var slash = spriteId.LastIndexOf('/');
            return ContainsAny(spriteId, slash + 1, Words) || ContainsAny(spriteId, slash + 1, UnitStateWords);
        }

        /// <summary>Whether a unit state such as "occupied-underground" shows people.</summary>
        public static bool UnitStateShowsAPerson(string state) => ContainsAny(state, 0, Words) || ContainsAny(state, 0, UnitStateWords);

        /// <summary>
        /// The state a unit is drawn in instead of one that shows people: the room with nobody in
        /// (closed for staffed and slept-in rooms, open for a shop without customers, empty for a
        /// hall). The -underground suffix is kept. Any other state is returned as it is.
        /// </summary>
        public static string PeopleFreeState(string state)
        {
            var buried = state.EndsWith(UndergroundSuffix, StringComparison.Ordinal);
            var bare = buried ? state.Substring(0, state.Length - UndergroundSuffix.Length) : state;
            string free;
            switch (bare)
            {
                case "occupied":
                case "sleeping":
                    free = "closed";
                    break;
                case "busy":
                    free = "open";
                    break;
                case "show":
                case "party":
                    free = "empty";
                    break;
                default:
                    if (!UnitStateShowsAPerson(bare)) return state;
                    free = "empty";
                    break;
            }
            return buried ? free + UndergroundSuffix : free;
        }

        static bool ContainsAny(string text, int from, string[] words)
        {
            foreach (var word in words)
            {
                if (text.IndexOf(word, from, StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }
    }
}
