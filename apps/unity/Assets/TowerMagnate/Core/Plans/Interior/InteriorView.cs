using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The placement logic of render/interior/view.ts and the spec lookup of render/interior/index.ts,
    /// without Pixi: which sprites go where in a furnished room, in each state. Any thread.
    /// </summary>
    public static class Interior
    {
        /// <summary>INTERIOR_SHADE_COLOR: night-deep from the palette, as 0xRRGGBB.</summary>
        public const uint ShadeColor = 0x10183a;

        /// <summary>A layer 1 prop at least this many pixels tall stands in the room as tall furniture; a lower one is front furniture.</summary>
        public const int TallFurnitureHeight = 16;

        const string DaySuffix = "_day";

        /// <summary>The underground copy of every spec with windows, made once.</summary>
        static readonly Dictionary<InteriorSpec, InteriorSpec> Buried = BuryAll();

        [ThreadStatic] static Dictionary<(InteriorSpec spec, uint seed), InteriorLayout>? layouts;

        /// <summary>Layouts kept per thread before the cache starts over; far more than the rooms a tower can hold.</summary>
        const int CacheLimit = 8192;

        static Dictionary<InteriorSpec, InteriorSpec> BuryAll()
        {
            var buried = new Dictionary<InteriorSpec, InteriorSpec>();
            foreach (var spec in InteriorSpecs.ByType.Values) buried[spec] = Bury(spec);
            return buried;
        }

        static InteriorSpec Bury(InteriorSpec spec)
        {
            if (spec.Windows.Length == 0) return spec;
            var baseSprite = spec.BaseSprite.EndsWith(DaySuffix, StringComparison.Ordinal)
                ? spec.BaseSprite.Substring(0, spec.BaseSprite.Length - DaySuffix.Length) + "-underground" + DaySuffix
                : spec.BaseSprite;
            return spec.WithWindows(Array.Empty<InteriorRect>(), baseSprite);
        }

        /// <summary>
        /// The interior spec of a unit type, or null when it is drawn from fixed sprites. A retail
        /// shop's seed picks the line it sells from its top two bits (interiorSpecOf).
        /// </summary>
        public static InteriorSpec? SpecOf(string unitType, int seed)
        {
            if (unitType == "retail-shop") return InteriorSpecs.RetailLines[((uint)seed >> 30) & 3];
            return InteriorSpecs.ByType.TryGetValue(unitType, out var spec) ? spec : null;
        }

        /// <summary>
        /// undergroundSpec: the spec of a room built underground, with no windows, so its bare room is
        /// the -underground sprite and props may stand where the windows were. A spec without
        /// windows is the same above and below ground.
        /// </summary>
        public static InteriorSpec Underground(InteriorSpec spec) => Buried.TryGetValue(spec, out var buried) ? buried : Bury(spec);

        /// <summary>interiorLayoutFor: the default template's layout for a seed, remembered per thread.</summary>
        public static InteriorLayout LayoutFor(InteriorSpec spec, int seed)
        {
            var cache = layouts ??= new Dictionary<(InteriorSpec, uint), InteriorLayout>();
            var key = (spec, (uint)seed);
            if (cache.TryGetValue(key, out var layout)) return layout;
            if (cache.Count >= CacheLimit) cache.Clear();
            layout = InteriorLayouts.Generate(spec, (uint)seed);
            cache.Add(key, layout);
            return layout;
        }

        /// <summary>The props, overlays and curtains of a unit's room in the state the unit is in (UnitPlan.InteriorState).</summary>
        public static List<PropPlacement> Place(InteriorSpec spec, InteriorLayout layout, UnitVisual unit, AtlasCatalog catalog) =>
            PlaceInState(spec, layout, UnitPlan.InteriorState(unit), catalog);

        /// <summary>
        /// What buildInterior draws in a state, in its order: the props in the state's look (none when
        /// the look is null, and not the ones hidden in the state), the state's overlays, then the
        /// curtains over every window. A sprite missing from the catalog is left out.
        /// </summary>
        public static List<PropPlacement> PlaceInState(InteriorSpec spec, InteriorLayout layout, string state, AtlasCatalog catalog)
        {
            var placements = new List<PropPlacement>();
            var looks = spec.StateOf(state);
            if (looks == null) return placements;
            var roomHeight = spec.Room.Height;
            if (looks.PropLook != null)
            {
                foreach (var prop in layout.Props)
                {
                    var entry = spec.KindOf(prop.Kind);
                    if (entry.HiddenIn != null && Array.IndexOf(entry.HiddenIn, state) >= 0) continue;
                    var sprite = catalog.Find(PropSpriteId(spec, entry, looks.PropLook));
                    if (sprite.IsNone) continue;
                    placements.Add(new PropPlacement
                    {
                        Sprite = sprite,
                        X = prop.X,
                        Y = roomHeight - prop.Y - prop.Height,
                        Width = prop.Width,
                        Height = prop.Height,
                        DepthClass = DepthClassOf(entry),
                        FlipX = prop.Flip,
                    });
                }
            }
            foreach (var overlay in looks.Overlays)
            {
                var sprite = catalog.Find(overlay);
                if (sprite.IsNone) continue;
                var size = catalog.PixelsOf(sprite);
                placements.Add(new PropPlacement { Sprite = sprite, X = 0, Y = roomHeight - size.H, Width = size.W, Height = size.H, DepthClass = PropDepth.Overlay });
            }
            if (looks.Curtains != null)
            {
                foreach (var window in spec.Windows)
                {
                    var sprite = catalog.Find(CurtainSpriteId(spec, looks.Curtains, window));
                    if (sprite.IsNone) continue;
                    var size = catalog.PixelsOf(sprite);
                    placements.Add(new PropPlacement
                    {
                        Sprite = sprite,
                        X = window.Left,
                        Y = roomHeight - window.Top - size.H,
                        Width = size.W,
                        Height = size.H,
                        DepthClass = PropDepth.Curtain,
                    });
                }
            }
            return placements;
        }

        /// <summary>
        /// propSpriteId: the sprite of a prop in a look; a prop without that look shows idle, and so
        /// does a look whose sprite shows a person (PersonArt), such as a bed with a sleeper.
        /// </summary>
        public static string PropSpriteId(InteriorSpec spec, InteriorKind entry, string look)
        {
            var drawn = look == "idle" || Array.IndexOf(entry.Looks, look) >= 0 ? look : "idle";
            var id = spec.Group + "/" + entry.Kind + "/" + drawn;
            return drawn != "idle" && PersonArt.ShowsAPerson(id) ? spec.Group + "/" + entry.Kind + "/idle" : id;
        }

        /// <summary>curtainSpriteId: curtains come in the size of the window they hang over.</summary>
        public static string CurtainSpriteId(InteriorSpec spec, string curtains, InteriorRect window) =>
            spec.Group + "/curtains/" + curtains + "_" + window.Width + "x" + window.Height;

        /// <summary>
        /// How far back a prop stands: wall props on the wall; layer 0 floor props against the back
        /// wall; layer 1 props in the middle of the room, the tall ones behind the low ones (counters,
        /// beds, desks, tables). Layer 1 always stands in front of layer 0, as the TypeScript draws it.
        /// </summary>
        public static PropDepth DepthClassOf(InteriorKind entry)
        {
            if (entry.Mount == InteriorMount.Wall) return PropDepth.WallProp;
            if (entry.Layer == 0) return PropDepth.FloorFurniture;
            return entry.Height >= TallFurnitureHeight ? PropDepth.TallFurniture : PropDepth.FrontFurniture;
        }

        /// <summary>
        /// The shade over a room in a state, packed as BoxInstance.Shade: the alpha of ShadeColor by
        /// day in the low byte and by night in the next, each 0 to 255. 0 for no shade or an unknown state.
        /// </summary>
        public static uint ShadeOf(InteriorSpec spec, string state)
        {
            var looks = spec.StateOf(state);
            if (looks == null) return 0;
            return Alpha(looks.ShadeDay) | (Alpha(looks.ShadeNight) << 8);
        }

        static uint Alpha(double share) => (uint)Math.Round(Math.Min(Math.Max(share, 0), 1) * 255, MidpointRounding.AwayFromZero);
    }
}
