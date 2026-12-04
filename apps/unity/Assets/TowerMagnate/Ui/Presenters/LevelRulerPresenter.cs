using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The level ruler (the web's LevelRuler): the label of every level in the tower view on both
    /// edges, from the camera each frame. Each side has a pool of 70 paper tags (zoom 1 at 2160 lines
    /// shows 68 levels) that take labels made once ("1" to "100", "S1" to "S10", "Catedral") and move
    /// with style.translate. The level under the pointer is yellow. A tag is written only when its
    /// level, place, height or hover changed, so a frame with a still camera touches nothing.
    /// </summary>
    public sealed class LevelRulerPresenter
    {
        public enum Side
        {
            Left,
            Right,
        }

        public const int PoolSize = 70;
        public const string UssClassName = "tm-ruler";
        public const string LeftUssClassName = "tm-ruler--left";
        public const string RightUssClassName = "tm-ruler--right";
        public const string TagUssClassName = "tm-ruler__tag";
        public const string HoverUssClassName = "tm-ruler__tag--hover";
        public const string MarkUssClassName = "tm-ruler__tag--mark";

        /// <summary>Level 1 and every 15th level above it show their number in yellow.</summary>
        public static bool IsMarked(int level) => level == 1 || (level > 0 && level % 15 == 0);

        /// <summary>The tag's height in UI pixels, or the floor's when the floors are shorter.</summary>
        public const float TagHeight = 12f;

        const int LevelCount = WorldMap.HighestLevel - WorldMap.LowestLevel;

        readonly TowerCamera camera;
        readonly Func<Vector2> sizeUi;
        readonly Func<float> scale;
        readonly PointerGate pointer;
        readonly string[] labels = new string[LevelCount];
        readonly Pool left;
        readonly Pool right;
        float height = TagHeight;

        public LevelRulerPresenter(VisualElement layer, StringTable strings, TowerCamera camera, Func<Vector2> sizeUi, Func<float> scale, PointerGate pointer)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            this.camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            this.sizeUi = sizeUi ?? throw new ArgumentNullException(nameof(sizeUi));
            this.scale = scale ?? throw new ArgumentNullException(nameof(scale));
            this.pointer = pointer ?? throw new ArgumentNullException(nameof(pointer));
            for (var index = 0; index < LevelCount; index++) labels[index] = UiFormat.LevelLabel(strings, WorldMap.LevelOfIndex(index));

            Root = new VisualElement { name = "tm-ruler", pickingMode = PickingMode.Ignore };
            Root.AddToClassList("tm-layer");
            layer.Add(Root);
            left = new Pool(Root, LeftUssClassName, "tm-ruler-left");
            right = new Pool(Root, RightUssClassName, "tm-ruler-right");
        }

        /// <summary>Holds both sides; on the HUD layer behind the top bar and the soil strip.</summary>
        public VisualElement Root { get; }

        /// <summary>The level under the pointer, or null when the pointer is not over the tower view.</summary>
        public int? HoveredLevel { get; private set; }

        /// <summary>Moves the tags to the levels in view. UiRoot calls it once a frame.</summary>
        public void Refresh()
        {
            var pixels = scale();
            var unitsPerPixel = camera.UnitsPerPixel;
            if (pixels <= 0f || unitsPerPixel <= 0f) return;
            // World units per UI pixel; the top of the view (panel y 0) is the world y viewTop.
            var unitsPerUi = unitsPerPixel * pixels;
            var viewTop = camera.Center.Y + camera.Visible.Y / 2f;
            var viewBottom = viewTop - (sizeUi().y - UiScale.BottomChromeUi) * unitsPerUi;

            // Levels with any part between the top of the view and the soil strip.
            var highest = Mathf.Min(LevelCount - 1, Mathf.CeilToInt(viewTop / WorldMap.FloorHeight + 10f) - 1);
            var lowest = Mathf.Max(0, Mathf.FloorToInt(viewBottom / WorldMap.FloorHeight + 9f) + 1);
            var count = Mathf.Clamp(highest - lowest + 1, 0, PoolSize);

            var floorUi = WorldMap.FloorHeight / unitsPerUi;
            var tagHeight = Mathf.Min(TagHeight, Mathf.Floor(floorUi));
            if (tagHeight != height)
            {
                height = tagHeight;
                left.SetHeight(tagHeight);
                right.SetHeight(tagHeight);
            }

            var hovered = HoveredIndex(viewTop, unitsPerUi);
            HoveredLevel = hovered >= 0 ? WorldMap.LevelOfIndex(hovered) : (int?)null;

            for (var slot = 0; slot < PoolSize; slot++)
            {
                if (slot >= count)
                {
                    left.Hide(slot);
                    right.Hide(slot);
                    continue;
                }
                var index = highest - slot;
                var center = (viewTop - (WorldMap.FloorYOfIndex(index) + WorldMap.FloorHeight / 2f)) / unitsPerUi;
                var top = center - tagHeight / 2f;
                var hover = index == hovered;
                left.Show(slot, index, labels[index], top, hover);
                right.Show(slot, index, labels[index], top, hover);
            }
        }

        /// <summary>The tags shown on one side and their levels, top to bottom (tests).</summary>
        internal void ShownTags(Side side, List<(VisualElement Tag, int Level)> into)
        {
            var pool = side == Side.Left ? left : right;
            for (var slot = 0; slot < PoolSize; slot++)
            {
                if (pool.Shown(slot)) into.Add((pool.Tag(slot), WorldMap.LevelOfIndex(pool.Index(slot))));
            }
        }

        /// <summary>The level index under the shot's pointer or the mouse, or -1.</summary>
        int HoveredIndex(float viewTop, float unitsPerUi)
        {
            float worldY;
            var shot = pointer.ShotPoint;
            if (shot.HasValue)
            {
                worldY = shot.Value.y;
            }
            else
            {
                if (!pointer.HasPointer || pointer.OverUi) return -1;
                var y = pointer.PanelPosition.y;
                if (y < 0f || y >= sizeUi().y - UiScale.BottomChromeUi) return -1;
                worldY = viewTop - y * unitsPerUi;
            }
            var index = Mathf.FloorToInt(worldY / WorldMap.FloorHeight) + 10;
            return index >= 0 && index < LevelCount ? index : -1;
        }

        /// <summary>One side's tags and what each shows now.</summary>
        sealed class Pool
        {
            readonly Label[] tags = new Label[PoolSize];
            readonly int[] indexes = new int[PoolSize];
            readonly float[] tops = new float[PoolSize];
            readonly bool[] shown = new bool[PoolSize];
            readonly bool[] hovers = new bool[PoolSize];

            public Pool(VisualElement root, string sideClass, string name)
            {
                var column = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
                column.AddToClassList(UssClassName);
                column.AddToClassList(sideClass);
                root.Add(column);
                for (var slot = 0; slot < PoolSize; slot++)
                {
                    // Rich text off, so a new label does not allocate in the text generation.
                    var tag = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                    tag.AddToClassList(TagUssClassName);
                    tag.style.display = DisplayStyle.None;
                    column.Add(tag);
                    tags[slot] = tag;
                    indexes[slot] = -1;
                    tops[slot] = float.NaN;
                }
            }

            public bool Shown(int slot) => shown[slot];

            public Label Tag(int slot) => tags[slot];

            public int Index(int slot) => indexes[slot];

            public void SetHeight(float height)
            {
                foreach (var tag in tags) tag.style.height = height;
            }

            public void Hide(int slot)
            {
                if (!shown[slot]) return;
                shown[slot] = false;
                tags[slot].style.display = DisplayStyle.None;
            }

            public void Show(int slot, int index, string label, float top, bool hover)
            {
                var tag = tags[slot];
                if (!shown[slot])
                {
                    shown[slot] = true;
                    tag.style.display = DisplayStyle.Flex;
                }
                if (indexes[slot] != index)
                {
                    indexes[slot] = index;
                    tag.text = label;
                    tag.EnableInClassList(MarkUssClassName, IsMarked(WorldMap.LevelOfIndex(index)));
                }
                if (!(Mathf.Abs(tops[slot] - top) < 0.001f))
                {
                    tops[slot] = top;
                    tag.style.translate = new Translate(0f, top);
                }
                if (hovers[slot] != hover)
                {
                    hovers[slot] = hover;
                    tag.EnableInClassList(HoverUssClassName, hover);
                }
            }
        }
    }
}
