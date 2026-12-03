using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>Floor props rest on the floor; wall props hang at eye height.</summary>
    public enum InteriorMount : byte
    {
        Floor,
        Wall,
    }

    /// <summary>A prop a room can hold (InteriorKind of render/interior/types.ts). Pixels match the art.</summary>
    public sealed class InteriorKind
    {
        public string Kind = "";
        /// <summary>0 stands against the back wall (on the back floor row or hung on it); 1 stands in the middle of the room, in front.</summary>
        public int Layer;
        public InteriorMount Mount;
        /// <summary>Decor is there for looks; the rest is what the people inside use.</summary>
        public bool Decor;
        public int Width;
        public int Height;
        /// <summary>Relative chance of being picked among the kinds of a roll.</summary>
        public double Weight;
        /// <summary>Most copies one room can hold.</summary>
        public int Max;
        /// <summary>Looks drawn besides idle.</summary>
        public string[] Looks = Array.Empty<string>();
        /// <summary>Can be mirrored.</summary>
        public bool Flip;
        /// <summary>Zones the prop may go in; every zone when null.</summary>
        public string[]? Zones;
        /// <summary>States the prop is not drawn in, such as luggage while no guest is staying.</summary>
        public string[]? HiddenIn;
    }

    /// <summary>Window glass in room pixels from the top-left corner.</summary>
    public readonly struct InteriorRect
    {
        public readonly int Left, Top, Width, Height;

        public InteriorRect(int left, int top, int width, int height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }
    }

    /// <summary>A stretch of the room, columns Left to Right included, that props may not cross out of.</summary>
    public readonly struct InteriorZone
    {
        public readonly string Id;
        public readonly int Left, Right;

        public InteriorZone(string id, int left, int right)
        {
            Id = id;
            Left = left;
            Right = right;
        }
    }

    /// <summary>How many props of some kinds a template rolls, both ends included.</summary>
    public sealed class InteriorRoll
    {
        public string[] Kinds = Array.Empty<string>();
        public int Min;
        public int Max;
        /// <summary>Only in this zone.</summary>
        public string? Zone;
        /// <summary>Chance that every prop of the roll is the same kind.</summary>
        public double? Matching;
    }

    /// <summary>A prop a template always places at x.</summary>
    public readonly struct FixedProp
    {
        public readonly string Kind;
        public readonly int X;
        public readonly bool Flip;

        public FixedProp(string kind, int x, bool flip = false)
        {
            Kind = kind;
            X = x;
            Flip = flip;
        }
    }

    public sealed class InteriorTemplate
    {
        public string Id = "";
        public string Name = "";
        /// <summary>Placed where the template says, before anything is rolled.</summary>
        public FixedProp[] Fixed = Array.Empty<FixedProp>();
        /// <summary>Rolled in order, so a seed always gives the same room.</summary>
        public InteriorRoll[] Rolls = Array.Empty<InteriorRoll>();
    }

    /// <summary>The rows of a room, in pixels from its top.</summary>
    public readonly struct InteriorRoom
    {
        public readonly int Width, Height;
        /// <summary>Bottom row of a layer 0 floor prop.</summary>
        public readonly int BackFloorRow;
        /// <summary>Bottom row of a layer 1 prop.</summary>
        public readonly int FrontFloorRow;
        /// <summary>Wall props are centered on this row.</summary>
        public readonly int EyeLine;
        /// <summary>Highest row a wall prop may reach.</summary>
        public readonly int WallTop;

        public InteriorRoom(int width, int height, int backFloorRow, int frontFloorRow, int eyeLine, int wallTop)
        {
            Width = width;
            Height = height;
            BackFloorRow = backFloorRow;
            FrontFloorRow = frontFloorRow;
            EyeLine = eyeLine;
            WallTop = wallTop;
        }
    }

    /// <summary>
    /// How a room looks in one state: the look of its props (null shows the bare room), its curtains
    /// ("open", "closed" or null for bare glass), its shade by day and by night (0 none to 1 black)
    /// and the whole-room sprites drawn over the props. The propLook, curtains, shade and overlays
    /// tables of the TypeScript spec, by state.
    /// </summary>
    public sealed class InteriorState
    {
        public string State = "";
        public string? PropLook;
        public string? Curtains;
        public double ShadeDay;
        public double ShadeNight;
        public string[] Overlays = Array.Empty<string>();
    }

    /// <summary>
    /// A unit type whose furniture is built from a seed (InteriorSpec of render/interior/types.ts):
    /// the bare room, its windows and zones, the props it can hold and the templates that roll them.
    /// </summary>
    public sealed class InteriorSpec
    {
        public string UnitType = "";
        /// <summary>Atlas group of the props: sprites are group/kind/look.</summary>
        public string Group = "";
        /// <summary>The bare room the props go on.</summary>
        public string BaseSprite = "";
        public InteriorRoom Room;
        /// <summary>Window glass; frames are one pixel around it and block layer 0.</summary>
        public InteriorRect[] Windows = Array.Empty<InteriorRect>();
        public InteriorZone[] Zones = Array.Empty<InteriorZone>();
        public InteriorKind[] Catalog = Array.Empty<InteriorKind>();
        /// <summary>The first one is the default.</summary>
        public InteriorTemplate[] Templates = Array.Empty<InteriorTemplate>();
        public InteriorState[] States = Array.Empty<InteriorState>();
        /// <summary>The seed every unit of this type uses, for types whose rooms all look alike.</summary>
        public uint? FixedSeed;

        /// <summary>The catalog entry of a kind; throws for an unknown one, as interiorKind does.</summary>
        public InteriorKind KindOf(string kind)
        {
            foreach (var entry in Catalog)
            {
                if (entry.Kind == kind) return entry;
            }
            throw new ArgumentException("Unknown " + UnitType + " prop: " + kind);
        }

        /// <summary>The look of a state, or null for a state the spec does not list.</summary>
        public InteriorState? StateOf(string state)
        {
            foreach (var entry in States)
            {
                if (entry.State == state) return entry;
            }
            return null;
        }

        public override string ToString() => UnitType;

        /// <summary>A copy with other windows and base sprite; everything else is shared.</summary>
        internal InteriorSpec WithWindows(InteriorRect[] windows, string baseSprite) => new InteriorSpec
        {
            UnitType = UnitType,
            Group = Group,
            BaseSprite = baseSprite,
            Room = Room,
            Windows = windows,
            Zones = Zones,
            Catalog = Catalog,
            Templates = Templates,
            States = States,
            FixedSeed = FixedSeed,
        };
    }

    /// <summary>One prop of a layout, in room pixels: left and top of the sprite, before any flip.</summary>
    public readonly struct InteriorProp
    {
        public readonly string Kind;
        public readonly int Layer;
        public readonly InteriorMount Mount;
        public readonly int X, Y, Width, Height;
        public readonly bool Flip;
        /// <summary>Set by the template rather than rolled.</summary>
        public readonly bool Fixed;

        public InteriorProp(string kind, int layer, InteriorMount mount, int x, int y, int width, int height, bool flip, bool @fixed)
        {
            Kind = kind;
            Layer = layer;
            Mount = mount;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Flip = flip;
            Fixed = @fixed;
        }
    }

    /// <summary>The furniture of one room: its seed, template and props in drawing order (wall, back floor, middle).</summary>
    public sealed class InteriorLayout
    {
        public readonly uint Seed;
        public readonly string Template;
        public readonly InteriorProp[] Props;

        public InteriorLayout(uint seed, string template, InteriorProp[] props)
        {
            Seed = seed;
            Template = template;
            Props = props;
        }
    }

    /// <summary>
    /// How far back a prop quad stands. Wall props and curtains hang just in front of the back wall;
    /// low floor furniture stands against it; tall furniture (bookshelves, wardrobes, lockers, vending
    /// machines, tall plants) stands a little in front of it; front furniture (counters, beds, desks
    /// and tables) stands in the middle of the room. Overlays (shutters, grime) cover the whole room
    /// from the front.
    /// </summary>
    public enum PropDepth : byte
    {
        FloorFurniture,
        TallFurniture,
        FrontFurniture,
        WallProp,
        Curtain,
        Overlay,
    }

    /// <summary>One sprite of a furnished room, in art pixels from the room's bottom-left corner.</summary>
    public struct PropPlacement
    {
        public SpriteRef Sprite;
        public float X, Y;
        public float Width, Height;
        public PropDepth DepthClass;
        public bool FlipX;
    }
}
