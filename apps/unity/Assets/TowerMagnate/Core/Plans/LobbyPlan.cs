using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>A planned lobby prop or picture: its kind, the first tile column it covers and its width.</summary>
    public readonly struct LobbyProp
    {
        public readonly string Kind;
        public readonly int Column;
        public readonly int WidthTiles;

        public LobbyProp(string kind, int column, int widthTiles)
        {
            Kind = kind;
            Column = column;
            WidthTiles = widthTiles;
        }
    }

    /// <summary>Port of lobbyPlan.ts: furniture and pictures for a lobby run.</summary>
    public static class LobbyPlan
    {
        public static readonly PropKind[] Kinds =
        {
            new PropKind("side-table", 1, 2),
            new PropKind("armchair", 1, 2),
            new PropKind("plant-small", 1, 3, sky: true),
            new PropKind("plant-tall", 1, 3, sky: true),
            new PropKind("flower-vase", 1, 2),
            new PropKind("flower-pot", 1, 2),
            new PropKind("floor-lamp", 1, 2),
            new PropKind("notice-board", 1, 1),
            new PropKind("umbrella-stand", 1, 1),
            new PropKind("coffee-table", 2, 2),
            new PropKind("loveseat", 2, 2),
            new PropKind("bench", 2, 2, sky: true),
            new PropKind("sofa", 3, 2),
            new PropKind("reception-desk", 3, 1),
        };

        /// <summary>The kinds a sky lobby allows.</summary>
        public static readonly PropKind[] SkyKinds = FilterSky();

        /// <summary>Pictures hung on the lobby wall, above the furniture.</summary>
        public static readonly PropKind[] PictureKinds =
        {
            new PropKind("picture-hills", 2, 2),
            new PropKind("picture-sea", 2, 2),
            new PropKind("picture-portrait", 1, 3),
            new PropKind("picture-abstract", 1, 2),
            new PropKind("picture-vase", 1, 2),
            new PropKind("picture-mountains", 3, 1),
            new PropKind("picture-pair", 2, 1),
        };

        /// <summary>Tiles left empty at both ends of a lobby run next to its walls or neighbors.</summary>
        public const int DefaultEndMarginTiles = 1;
        /// <summary>Tiles kept clear at each end of a main lobby run, where the glass doors are.</summary>
        public const int MainLobbyEndMarginTiles = 3;

        const int GapTiles = 1;
        const double BareChance = 0.65;
        /// <summary>Salt offset that keeps lobby choices apart from rooftop choices.</summary>
        const int Salt = 40;
        const int PictureSalt = 60;
        const double PictureBareChance = 0.55;
        const int PictureGapTiles = 2;

        static PropKind[] FilterSky()
        {
            var sky = new List<PropKind>();
            foreach (var kind in Kinds)
            {
                if (kind.Sky) sky.Add(kind);
            }
            return sky.ToArray();
        }

        /// <summary>
        /// Props for one lobby run, from to to in tile columns, both included. A prop never repeats
        /// the kind right before it when another kind fits. A sky lobby passes SkyKinds.
        /// </summary>
        public static List<LobbyProp> Props(int level, int from, int to, int endMargin = DefaultEndMarginTiles, PropKind[]? kinds = null) =>
            Plan(level, from, to, endMargin, kinds ?? Kinds, Salt, BareChance, GapTiles);

        /// <summary>Pictures for one lobby run, planned like the furniture but on their own noise.</summary>
        public static List<LobbyProp> Pictures(int level, int from, int to, int endMargin = DefaultEndMarginTiles) =>
            Plan(level, from, to, endMargin, PictureKinds, PictureSalt, PictureBareChance, PictureGapTiles);

        static List<LobbyProp> Plan(int level, int from, int to, int margin, PropKind[] kinds, int salt, double bareChance, int gap)
        {
            var props = new List<LobbyProp>();
            var last = to - margin;
            var column = from + margin;
            var previous = "";
            var fitting = new List<PropKind>();
            var others = new List<PropKind>();
            while (column <= last)
            {
                var room = last - column + 1;
                fitting.Clear();
                foreach (var kind in kinds)
                {
                    if (kind.WidthTiles <= room) fitting.Add(kind);
                }
                if (fitting.Count == 0 || RooftopPlan.Noise(level, column, salt) < bareChance)
                {
                    column += 1;
                    continue;
                }
                others.Clear();
                foreach (var kind in fitting)
                {
                    if (kind.Kind != previous) others.Add(kind);
                }
                var choice = RooftopPlan.Pick(others.Count > 0 ? others : fitting, RooftopPlan.Noise(level, column, salt + 1));
                props.Add(new LobbyProp(choice.Kind, column, choice.WidthTiles));
                previous = choice.Kind;
                column += choice.WidthTiles + gap;
            }
            return props;
        }
    }
}
