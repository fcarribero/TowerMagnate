using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Client.Scene;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>What the portraits need: the baker, the atlas catalog for the looks and the UI scale.</summary>
    public sealed class PortraitServices
    {
        public PortraitServices(PortraitBaker baker, AtlasCatalog catalog, Func<float> scale)
        {
            Baker = baker != null ? baker : throw new ArgumentNullException(nameof(baker));
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Scale = scale ?? throw new ArgumentNullException(nameof(scale));
        }

        public PortraitBaker Baker { get; }

        public AtlasCatalog Catalog { get; }

        /// <summary>Screen pixels per UI pixel.</summary>
        public Func<float> Scale { get; }
    }

    /// <summary>
    /// A baked portrait (PortraitBaker) shown at its exact pixel size: the texture's width and height
    /// in screen pixels, so each art pixel covers a whole number of screen pixels. It remembers what
    /// it shows and asks the baker again only when the person, their kind, the pixel factor, the UI
    /// scale or the baker's generation changed, so a steady frame does nothing and a refresh with
    /// the same person bakes nothing. It pins its texture in the baker from the bake until it leaves
    /// the panel, and again when it comes back while the baker still has the texture, so the cache
    /// keeps every portrait on screen, also one baked just before its row put it in the panel.
    /// </summary>
    public sealed class PortraitImage : VisualElement
    {
        public const string UssClassName = "tm-portrait";
        public const string AwayUssClassName = "tm-portrait--away";

        /// <summary>A person of a unit who is not inside it now: a dark silhouette (the web's brightness(0) at 35%).</summary>
        static readonly Color AwayTint = new Color(0f, 0f, 0f, 0.35f);

        string? personId;
        string? kind;
        PersonLookGpu look;
        SpriteRef sprite = SpriteRef.None;
        bool flip;
        int factor;
        float scale;
        int generation = int.MinValue;
        bool away;
        Texture? texture;
        /// <summary>The baker that made the texture.</summary>
        PortraitBaker? bakedBy;
        /// <summary>The baker the texture is pinned in, or null when nothing is pinned.</summary>
        PortraitBaker? pinnedIn;

        public PortraitImage()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            // Out of the panel (a closed window, a row laid out again) the texture is let go; back in,
            // it is pinned again while the baker has it, else the next refresh bakes it again.
            RegisterCallback<DetachFromPanelEvent>(_ => Unpin());
            RegisterCallback<AttachToPanelEvent>(_ => Repin());
        }

        /// <summary>The texture shown, or null before the first bake.</summary>
        public Texture? Texture => texture;

        /// <summary>The person shown, or null.</summary>
        public string? PersonId => personId;

        /// <summary>Shows the person as a silhouette.</summary>
        public bool Away
        {
            get => away;
            set
            {
                if (away == value) return;
                away = value;
                EnableInClassList(AwayUssClassName, value);
                style.unityBackgroundImageTintColor = value ? AwayTint : (StyleColor)StyleKeyword.Null;
            }
        }

        /// <summary>
        /// Shows a person standing, in their portrait look, pixelsPerArtPixel screen pixels per art
        /// pixel. Bakes only when something it depends on changed; true when it asked the baker.
        /// </summary>
        public bool ShowPerson(PortraitServices services, string id, string personKind, int pixelsPerArtPixel)
        {
            var baker = services.Baker;
            var uiScale = services.Scale();
            var newPerson = id != personId || personKind != kind || !sprite.IsNone;
            if (!newPerson && pixelsPerArtPixel == factor && uiScale == scale && baker.Generation == generation && texture != null) return false;
            if (newPerson)
            {
                look = PersonWindowModel.PortraitLook(id, personKind, services.Catalog);
                personId = id;
                kind = personKind;
                sprite = SpriteRef.None;
            }
            Show(baker, baker.Bake(id, look, pixelsPerArtPixel), pixelsPerArtPixel, uiScale);
            return true;
        }

        /// <summary>Shows one sprite (the parked vehicle), mirrored when flipX. True when it asked the baker.</summary>
        public bool ShowSprite(PortraitServices services, SpriteRef spriteRef, bool flipX, int pixelsPerArtPixel)
        {
            var baker = services.Baker;
            var uiScale = services.Scale();
            var newSprite = personId != null || spriteRef.Atlas != sprite.Atlas || spriteRef.Index != sprite.Index || flipX != flip;
            if (!newSprite && pixelsPerArtPixel == factor && uiScale == scale && baker.Generation == generation && texture != null) return false;
            personId = null;
            kind = null;
            sprite = spriteRef;
            flip = flipX;
            Show(baker, baker.BakeSprite(spriteRef, flipX, pixelsPerArtPixel), pixelsPerArtPixel, uiScale);
            return true;
        }

        /// <summary>
        /// Bakes again what is shown when the scale or the baker's generation moved (a cleared or
        /// evicted texture); nothing otherwise. Called once a frame by the window that shows it.
        /// </summary>
        public void Refresh(PortraitServices services, int pixelsPerArtPixel)
        {
            if (personId != null && kind != null) ShowPerson(services, personId, kind, pixelsPerArtPixel);
            else if (!sprite.IsNone) ShowSprite(services, sprite, flip, pixelsPerArtPixel);
        }

        /// <summary>Shows nothing.</summary>
        public void Clear()
        {
            personId = null;
            kind = null;
            sprite = SpriteRef.None;
            Unpin();
            texture = null;
            bakedBy = null;
            generation = int.MinValue;
            style.backgroundImage = StyleKeyword.Null;
        }

        void Repin()
        {
            if (texture == null || bakedBy == null) return;
            if (pinnedIn == null && bakedBy.Holds(texture))
            {
                bakedBy.Pin(texture);
                pinnedIn = bakedBy;
            }
            else if (pinnedIn == null)
            {
                generation = int.MinValue;
            }
        }

        void Unpin()
        {
            if (pinnedIn != null && texture != null) pinnedIn.Unpin(texture);
            pinnedIn = null;
        }

        void Show(PortraitBaker baker, Texture baked, int pixelsPerArtPixel, float uiScale)
        {
            factor = pixelsPerArtPixel;
            scale = uiScale;
            generation = baker.Generation;
            bakedBy = baker;
            if (baked != texture || pinnedIn != baker)
            {
                Unpin();
                baker.Pin(baked);
                pinnedIn = baker;
            }
            if (baked != texture)
            {
                texture = baked;
                style.backgroundImage = new StyleBackground(Background.FromRenderTexture((RenderTexture)baked));
            }
            style.width = baked.width / uiScale;
            style.height = baked.height / uiScale;
        }
    }
}
