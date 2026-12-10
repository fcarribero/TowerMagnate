using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>How one person looks. Subjects name the people atlas sprites of each layer.</summary>
    public struct LookData
    {
        public string Model;
        public uint Skin, Hair, Shirt, Pants;
        public float ScaleX, ScaleY;
        public string PantsSubject, ShirtSubject, SkinSubject, HairSubject, FixedSubject;
    }

    /// <summary>
    /// Port of apps/web/src/render/personLook.ts: a person's look from the id string, kind and outfit.
    /// The id string is "p" followed by the engine's numeric person id, as the web builds it.
    /// The draws are taken in the same order as the TypeScript, so the results are the same.
    /// </summary>
    public static class PersonLook
    {
        public const int FrameWidth = 12;
        public const int FrameHeight = 24;

        public static readonly uint[] SkinTones =
        {
            0xf6d3b8, 0xedbf9a, 0xe0a97f, 0xcf9265, 0xb97a52, 0xa0643f, 0x84492d, 0x663622, 0x4d2918,
        };

        /// <summary>Dark hair is common, so it is repeated.</summary>
        public static readonly uint[] HairColors =
        {
            0x141218, 0x2a2430, 0x3a2a1c, 0x4a3422, 0x5a3c26, 0x6b4a2b, 0x7e5a32, 0x8a6a3c, 0xa87a3e,
            0xc9983e, 0xe6c26a, 0xb4542c, 0xcf6a3a, 0x8a8a98, 0xc4c3cc, 0xeeebe4,
        };

        public static readonly uint[] ShirtColors =
        {
            0xf4f1e8, 0xd6d4d0, 0x8fc8e0, 0x6fa8f0, 0x4f86d8, 0x5a6fd8, 0x7a8fe8, 0xe0454f, 0xf06a5f,
            0xf2894f, 0xf7b24f, 0xf7dc5b, 0xf0cf3a, 0xa8e070, 0x62b84a, 0x4fa86a, 0x3fbfae, 0x7fe0d4,
            0xf58ab4, 0xee6fa0, 0xb060c8, 0xc89ae8, 0xc08a54, 0xd8a468, 0xa0a0b0, 0x7a86a8, 0xe0e0ee,
            0xd8587a, 0xf0d9a8, 0x7ac27a,
        };

        public static readonly uint[] TrouserColors =
        {
            0x4f7fd0, 0x6a9ae0, 0x3f5fb0, 0x5a6aa8, 0x7a7a98, 0x9a9aa8, 0xb9b8c0, 0xc8b88c, 0x948576,
            0xd9c7a0, 0xb07a4a, 0x8a5a3a, 0x4f9a5a, 0x8a7f72, 0xc0506a,
        };

        /// <summary>Skirts take the trouser colors and brighter ones.</summary>
        public static readonly uint[] SkirtColors =
        {
            0x4f7fd0, 0x6a9ae0, 0x3f5fb0, 0x5a6aa8, 0x7a7a98, 0x9a9aa8, 0xb9b8c0, 0xc8b88c, 0x948576,
            0xd9c7a0, 0xb07a4a, 0x8a5a3a, 0x4f9a5a, 0x8a7f72, 0xc0506a,
            0xe0454f, 0xf2894f, 0x62b84a, 0xb060c8, 0xf58ab4, 0x3fbfae, 0xe0e0ee,
        };

        public const uint MaidColor = 0xd6d4d0;
        public const uint DoctorCoat = 0xf6f6f2;
        public const uint DoctorScrubs = 0x8cc0d6;
        public const uint GuardShirt = 0x4f86d8;
        public const uint GuardPants = 0x2f3a6a;
        public const uint BuilderShirt = 0xe0875a;
        public static readonly uint[] BuilderPants = { 0x6b5f55, 0x5a3a26 };
        public static readonly uint[] StaffShirt = { 0x7a86a8, 0x4f86d8 };
        public const uint StaffPants = 0x4f5a8a;
        public static readonly uint[] VipSuits = { 0x2f3a6a, 0x4a2f6a, 0x3a3a48 };

        static readonly int[] WidthSteps = { 11, 12, 12, 12, 14, 14, 15 };
        static readonly int[] ChildHeights = { 14, 15, 15, 17 };
        static readonly int[] ChildWidths = { 8, 9 };

        /// <summary>FNV-1a over the id's UTF-16 units, then a final mix.</summary>
        public static uint HashId(string id)
        {
            unchecked
            {
                var hash = 0x811c9dc5u;
                for (var index = 0; index < id.Length; index++)
                {
                    hash ^= id[index];
                    hash *= 0x01000193u;
                }
                return Mix(hash);
            }
        }

        static uint Mix(uint value)
        {
            unchecked
            {
                var hash = value;
                hash ^= hash >> 16;
                hash *= 0x85ebca6bu;
                hash ^= hash >> 13;
                hash *= 0xc2b2ae35u;
                hash ^= hash >> 16;
                return hash;
            }
        }

        /// <summary>An independent number in 0 to 1 for each trait.</summary>
        internal static double Unit(uint hash, int trait)
        {
            unchecked
            {
                return Mix(hash ^ ((uint)(trait + 1) * 0x9e3779b1u)) / 4294967296.0;
            }
        }

        static T Pick<T>(T[] list, double value) => list[Math.Min(list.Length - 1, (int)Math.Floor(value * list.Length))];

        /// <summary>JavaScript Math.round for the positive values used here.</summary>
        static double JsRound(double value) => Math.Floor(value + 0.5);

        /// <summary>
        /// A grown-up's height in art pixels: the old 8 pixel height (14 to 18, a woman 0.4 shorter,
        /// rounded) times 1.5, so a person keeps the same size on screen. It can end in a half pixel.
        /// </summary>
        internal static double HeightPixels(double value, bool woman)
        {
            var centred = 14 + value * 4;
            return JsRound(woman ? centred - 0.4 : centred) * 1.5;
        }

        /// <summary>The hair styles of each model, as the people atlas names them.</summary>
        public static readonly string[] ManHairStyles = { "short", "curly", "bald" };
        public static readonly string[] WomanHairStyles = { "bob", "long", "bun" };
        public static readonly string[] ShirtStyles = { "tee", "jacket", "sweater" };
        static readonly string[] ManLowers = { "trousers", "shorts" };
        static readonly string[] WomanLowers = { "skirt", "trousers" };

        /// <summary>The shirt style of a uniform, or null for a free pick.</summary>
        static string? UniformShirt(string name)
        {
            switch (name)
            {
                case "maid":
                case "staff":
                case "staffbag":
                case "builder":
                case "bride":
                    return "tee";
                case "security":
                case "groom":
                    return "jacket";
                default:
                    return null;
            }
        }

        /// <summary>
        /// The lower body: a uniform's own, a free pick for residents and guests, otherwise trousers
        /// for a man and a skirt for a woman.
        /// </summary>
        static string LowerOf(string name, bool woman, uint hash)
        {
            switch (name)
            {
                case "maid":
                    return "skirt";
                case "security":
                case "staff":
                case "staffbag":
                case "builder":
                case "groom":
                    return "trousers";
                case "bride":
                    return "gown";
                case "resident":
                case "guest":
                    return Pick(woman ? WomanLowers : ManLowers, Unit(hash, 10));
                default:
                    return woman ? "skirt" : "trousers";
            }
        }

        static void ClothesOf(string name, bool man, uint hash, out uint shirt, out uint pants)
        {
            switch (name)
            {
                case "maid":
                    shirt = MaidColor;
                    pants = MaidColor;
                    return;
                case "security":
                    shirt = GuardShirt;
                    pants = GuardPants;
                    return;
                case "builder":
                    shirt = BuilderShirt;
                    pants = Pick(BuilderPants, Unit(hash, 5));
                    return;
                case "staff":
                case "staffbag":
                    shirt = Pick(StaffShirt, Unit(hash, 4));
                    pants = StaffPants;
                    return;
                case "vip":
                    shirt = Pick(VipSuits, Unit(hash, 4));
                    pants = shirt;
                    return;
                default:
                    shirt = Pick(ShirtColors, Unit(hash, 4));
                    pants = Pick(man ? TrouserColors : SkirtColors, Unit(hash, 5));
                    return;
            }
        }

        /// <summary>The person kinds, in PERSON_KINDS order. Any other kind is drawn as a customer.</summary>
        public static readonly string[] Kinds =
        {
            "officeWorker", "resident", "hotelGuest", "customer", "audience", "partyGuest", "maid", "police", "vip",
            "weddingGuest", "prospect", "builder", "staff", "courier", "child", "cleaner", "doctor",
        };

        /// <summary>The index of a kind in Kinds, or -1 for an unknown kind.</summary>
        public static int KindIndex(string kind) => Array.IndexOf(Kinds, kind);

        static string SpriteNameOfKind(string kind)
        {
            switch (kind)
            {
                case "officeWorker": return "worker";
                case "resident": return "resident";
                case "hotelGuest": return "guest";
                case "customer": return "customer";
                case "audience": return "guest";
                case "partyGuest": return "guest";
                case "maid": return "maid";
                case "police": return "security";
                case "vip": return "vip";
                case "weddingGuest": return "guest";
                case "prospect": return "customer";
                case "builder": return "builder";
                case "staff": return "staff";
                case "courier": return "customer";
                case "child": return "customer";
                case "cleaner": return "maid";
                case "doctor": return "worker";
                default: return "customer";
            }
        }

        static string SpriteNameOf(string kind, bool carrying, bool uniform)
        {
            if (carrying) return "staffbag";
            if ((kind == "police" || kind == "maid" || kind == "builder" || kind == "cleaner" || kind == "doctor") && !uniform) return "customer";
            return SpriteNameOfKind(kind);
        }

        /// <summary>
        /// The look of a person from the id string, kind name and outfit. A maid or cleaner keeps the
        /// woman model in civilian clothes.
        /// </summary>
        public static LookData Compute(string id, string kind, bool carrying, bool uniform)
        {
            var hash = HashId(id);
            var name = SpriteNameOf(kind, carrying, uniform);
            var woman = kind == "maid" || kind == "cleaner" || Unit(hash, 0) < 0.5;
            var model = woman ? "woman" : "man";
            uint shirt;
            uint pants;
            if (kind == "doctor" && name == "worker")
            {
                shirt = DoctorCoat;
                pants = DoctorScrubs;
            }
            else
            {
                ClothesOf(name, !woman, hash, out shirt, out pants);
            }
            var child = kind == "child";
            double height = child ? Pick(ChildHeights, Unit(hash, 6)) : HeightPixels(Unit(hash, 6), woman);
            var width = child ? Pick(ChildWidths, Unit(hash, 7)) : Pick(WidthSteps, Unit(hash, 7));
            return new LookData
            {
                Model = model,
                Skin = Pick(SkinTones, Unit(hash, 1)),
                Hair = Pick(HairColors, Unit(hash, 2)),
                Shirt = shirt,
                Pants = pants,
                ScaleY = (float)(height / FrameHeight),
                ScaleX = width / (float)FrameWidth,
                PantsSubject = "people/pants-" + LowerOf(name, woman, hash),
                ShirtSubject = "people/shirt-" + model + "-" + (UniformShirt(name) ?? Pick(ShirtStyles, Unit(hash, 9))),
                SkinSubject = "people/skin-" + model,
                HairSubject = "people/hair-" + model + "-" + Pick(woman ? WomanHairStyles : ManHairStyles, Unit(hash, 8)),
                FixedSubject = "people/fixed-" + name + "-" + model,
            };
        }

        /// <summary>Multiplies two 0xRRGGBB colors channel by channel, the way a sprite tint does.</summary>
        public static uint MultiplyColors(uint a, uint b)
        {
            var red = Channel((a >> 16) & 0xff, (b >> 16) & 0xff);
            var green = Channel((a >> 8) & 0xff, (b >> 8) & 0xff);
            var blue = Channel(a & 0xff, b & 0xff);
            return (red << 16) | (green << 8) | blue;
        }

        static uint Channel(uint x, uint y) => (uint)JsRound(x * y / 255.0);
    }
}
