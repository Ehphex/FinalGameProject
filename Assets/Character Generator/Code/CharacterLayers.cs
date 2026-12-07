using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// The renderers of one character (used by <see cref="CharacterView"/>): the body on the view's own SpriteRenderer (the
    /// body mask), one child layer per part slot (+ a "Behind" layer under the body for parts with behind-the-body pixels)
    /// and the "Fixed" layer (ground shadow, hearts, flashes, ghost). All mask layers share one material; the palette of the
    /// character goes to each of them through a MaterialPropertyBlock.
    /// </summary>
    internal sealed class CharacterLayers
    {
        /// <summary>Children of older versions (removed automatically).</summary>
        static readonly string[] LegacyChildren = { "Face", "Outfit", "Accessory", "Held", "Effect", "Lifted", "Shoes" };

        const string FixedChild = "Fixed";
        const int FixedOrder = 5; // above the body, under the parts (a hat covers the flash silhouette like in the art)
        const string ShadowChild = "Shadow";
        const int ShadowOrder = -20; // on the ground: under the behind-the-body layers and the body

        static PartSlot[] LayerOrder => CharacterSchema.DrawOrder;

        readonly SpriteRenderer _body;
        readonly Transform _root;
        readonly SpriteRenderer[] _front = new SpriteRenderer[CharacterSchema.SlotCount];
        readonly SpriteRenderer[] _behind = new SpriteRenderer[CharacterSchema.SlotCount];
        SpriteRenderer _fixed, _shadow;
        MaterialPropertyBlock _block;
        readonly CharacterPalette.Cache _palette = new CharacterPalette.Cache();

        public CharacterLayers(SpriteRenderer body)
        {
            _body = body;
            _root = body.transform;
        }

        public bool IsReady => _body != null && _fixed != null && _shadow != null && _front[0] != null;

        /// <summary>True if the look changed since the palette was last sent (one int comparison).</summary>
        public bool IsPaletteStale(CharacterLook look) => _palette.IsStale(look);

        /// <summary>Forces the next <see cref="ApplyPalette"/> to rebuild (the look may have been replaced outside its revision).</summary>
        public void InvalidatePalette() => _palette.Invalidate();

        /// <summary>Finds / creates the child layers and gives them the right materials and sorting orders.</summary>
        public void Ensure(CharacterLibrary library)
        {
            Material palette = CharacterPalette.SharedMaterial(library);
            if (palette != null && _body.sharedMaterial != palette) _body.sharedMaterial = palette;
            _body.sortingOrder = 0;

            for (int i = 0; i < LayerOrder.Length; i++)
            {
                string slot = LayerOrder[i].ToString();
                if (_front[i] == null) _front[i] = FindOrCreateLayer(slot, 10 + i);
                if (_behind[i] == null) _behind[i] = FindOrCreateLayer(slot + " Behind", -10 + i);
                if (palette != null)
                {
                    if (_front[i].sharedMaterial != palette) _front[i].sharedMaterial = palette;
                    if (_behind[i].sharedMaterial != palette) _behind[i].sharedMaterial = palette;
                }
            }
            if (_fixed == null) _fixed = FindOrCreateLayer(FixedChild, FixedOrder);
            if (_shadow == null) _shadow = FindOrCreateLayer(ShadowChild, ShadowOrder);
            Material plain = library != null && library.fixedMaterial != null ? library.fixedMaterial : PlainSpriteMaterial;
            if (plain != null && _fixed.sharedMaterial != plain) _fixed.sharedMaterial = plain;
            if (plain != null && _shadow.sharedMaterial != plain) _shadow.sharedMaterial = plain;

            RemoveLegacyChildren();
        }

        void RemoveLegacyChildren()
        {
            foreach (string legacy in LegacyChildren)
            {
                Transform old = _root.Find(legacy);
                if (old == null) continue;
                if (Application.isPlaying) Object.Destroy(old.gameObject);
#if UNITY_EDITOR
                else UnityEditor.EditorApplication.delayCall += () => { if (old != null) Object.DestroyImmediate(old.gameObject); };
#endif
            }
        }

        SpriteRenderer FindOrCreateLayer(string childName, int order)
        {
            Transform t = _root.Find(childName);
            if (t == null)
            {
                var go = new GameObject(childName) { layer = _root.gameObject.layer };
                t = go.transform;
                t.SetParent(_root, false);
            }
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order; // inside the SortingGroup of this character
            return sr;
        }

        /// <summary>Mutable static state, kept in one readonly holder and cleared on every Play Mode start.</summary>
        sealed class StaticState { public Material plainMaterial; }

        static readonly StaticState State = new StaticState();

        /// <summary>Works with "Enter Play Mode Options" (no domain reload): never reuse a material from the last session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticState() => State.plainMaterial = null;

        /// <summary>Unlit sprite material for the fixed-colour layer (same look as the unlit palette layers).</summary>
        static Material PlainSpriteMaterial
        {
            get
            {
                if (State.plainMaterial != null) return State.plainMaterial;
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) State.plainMaterial = new Material(shader) { name = "Character Fixed (runtime)", hideFlags = HideFlags.DontSave };
                return State.plainMaterial;
            }
        }

        /// <summary>Sends the palette of the look to every mask layer (rebuilt only if the look changed).</summary>
        public void ApplyPalette(CharacterLook look)
        {
            _block ??= new MaterialPropertyBlock();
            _palette.Update(look);
            _block.Clear();
            _block.SetVectorArray(CharacterPalette.PaletteId, _palette.Palette);

            _block.SetFloat(CharacterPalette.BehindModeId, 0f);
            _body.SetPropertyBlock(_block);
            foreach (SpriteRenderer sr in _front) if (sr != null) sr.SetPropertyBlock(_block);
            _block.SetFloat(CharacterPalette.BehindModeId, 1f);
            foreach (SpriteRenderer sr in _behind) if (sr != null) sr.SetPropertyBlock(_block);
        }

        /// <summary>Shows the sprites of one animation frame on all layers.</summary>
        public void ShowFrame(CharacterLibrary library, CharacterLook look, CharacterAnim anim, CharacterDirection dir, int frame,
            bool showShadow = true)
        {
            SetSprite(_body, library != null ? library.GetBodySprite(anim, dir, frame) : null);
            SetSprite(_fixed, library != null ? library.GetFixedSprite(anim, dir, frame) : null);
            SetSprite(_shadow, showShadow && library != null ? library.GetShadowSprite(anim, dir, frame) : null);

            PartSlot[] order = look != null ? look.DrawOrder : LayerOrder; // a fringe over an eye puts the hair above the eyes
            for (int i = 0; i < LayerOrder.Length; i++)
            {
                int sorting = 10 + System.Array.IndexOf(order, LayerOrder[i]);
                if (_front[i] != null && _front[i].sortingOrder != sorting) _front[i].sortingOrder = sorting;
                CharacterPart part = look?.GetVisiblePart(LayerOrder[i]);
                Sprite s = part != null ? part.GetSprite(anim, dir, frame) : null;
                // the body is bald: no hairstyle (or one hidden under the hat) = the original hair
                if (part == null && LayerOrder[i] == PartSlot.Hair && library != null) s = library.GetBaseHairSprite(anim, dir, frame);
                // a closed helmet: no hair at all
                if (LayerOrder[i] == PartSlot.Hair && look != null && look.HairCoveredByHat)
                {
                    part = null;
                    s = null;
                }
                SetSprite(_front[i], s);
                SetSprite(_behind[i], part != null && part.hasBehindPixels ? s : null);
                if (LayerOrder[i] == PartSlot.Hat)
                {
                    // the hat sits on voluminous hair: the layers move up by whole pixels
                    float lift = (look != null ? look.HatLift : 0) / (float)CharacterSheet.PixelsPerUnit;
                    SetLift(_front[i], lift);
                    SetLift(_behind[i], lift);
                }
            }
        }

        static void SetLift(SpriteRenderer sr, float lift)
        {
            if (sr == null) return;
            Transform t = sr.transform;
            if (t.localPosition.y != lift) t.localPosition = new Vector3(t.localPosition.x, lift, t.localPosition.z);
        }

        public void SetAlpha(float a)
        {
            SetLayerAlpha(_body, a);
            SetLayerAlpha(_fixed, a);
            SetLayerAlpha(_shadow, a);
            foreach (SpriteRenderer sr in _front) SetLayerAlpha(sr, a);
            foreach (SpriteRenderer sr in _behind) SetLayerAlpha(sr, a);
        }

        static void SetLayerAlpha(SpriteRenderer sr, float a)
        {
            if (sr == null) return;
            Color c = sr.color;
            c.a = a;
            sr.color = c;
        }

        static void SetSprite(SpriteRenderer sr, Sprite s)
        {
            if (sr != null && sr.sprite != s) sr.sprite = s;
        }
    }
}
