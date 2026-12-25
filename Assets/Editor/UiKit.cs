using SlotGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.EditorTools
{
    /// <summary>
    /// Small factory + palette used by the scene builder. Everything is positioned in the
    /// 1920 x 1080 design space of the reference resolution and anchored to the top-left corner
    /// of its parent (y grows downward in the helper signatures, like a design tool).
    /// </summary>
    internal static class UiKit
    {
        // ------------------------------------------------------------------ palette
        public static readonly Color Gold = new Color(1f, 0.82f, 0.36f, 1f);
        public static readonly Color GoldBright = new Color(1f, 0.92f, 0.60f, 1f);
        public static readonly Color Cream = new Color(0.97f, 0.96f, 0.92f, 1f);
        public static readonly Color Lavender = new Color(0.80f, 0.82f, 0.97f, 1f);
        public static readonly Color LavenderDim = new Color(0.66f, 0.69f, 0.92f, 0.90f);
        public static readonly Color Navy = new Color(0.09f, 0.08f, 0.26f, 1f);
        public static readonly Color Cyan = new Color(0.55f, 0.90f, 1f, 1f);
        public static readonly Color Pink = new Color(1f, 0.60f, 0.58f, 1f);
        public static readonly Color ChipIdle = new Color(0.55f, 0.58f, 0.86f, 0.55f);
        public static readonly Color ChipDisabled = new Color(0.42f, 0.44f, 0.62f, 0.55f);
        public static readonly Color PurpleButton = new Color(0.32f, 0.34f, 0.74f, 1f);
        public static readonly Color RedButton = new Color(0.55f, 0.28f, 0.42f, 1f);
        public static readonly Color Scrim = new Color(0.02f, 0.01f, 0.08f, 0.74f);

        private static Font _font;

        /// <summary>Unity's built-in runtime font (no extra font asset needed, works in WebGL).</summary>
        public static Font DefaultFont => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        // ------------------------------------------------------------------ rect helpers

        /// <summary>Creates a bare RectTransform child (no Graphic).</summary>
        public static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Anchors to the parent's top-left corner with a top-left pivot; (x, y) is the top-left in parent space.</summary>
        public static RectTransform TopLeft(this RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        /// <summary>Anchors to the parent's top-left corner with a centred pivot; (cx, cy) is the centre in parent space.</summary>
        public static RectTransform Centered(this RectTransform rt, float cx, float cy, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(cx, -cy);
            return rt;
        }

        /// <summary>Stretches to fill the parent with the given insets.</summary>
        public static RectTransform Stretch(this RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        // ------------------------------------------------------------------ graphics

        public static Image AddImage(RectTransform rt, Sprite sprite, Color? tint = null, bool raycast = false, bool sliced = false, float pixelsPerUnitMultiplier = 1f)
        {
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = tint ?? Color.white;
            image.raycastTarget = raycast;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            return image;
        }

        public static Image CreateImage(string name, Transform parent, Sprite sprite, float x, float y, float width, float height, Color? tint = null, bool raycast = false, bool sliced = false, float pixelsPerUnitMultiplier = 1f)
        {
            RectTransform rt = Create(name, parent).TopLeft(x, y, width, height);
            return AddImage(rt, sprite, tint, raycast, sliced, pixelsPerUnitMultiplier);
        }

        public static Image CreateCenteredImage(string name, Transform parent, Sprite sprite, float cx, float cy, float width, float height, Color? tint = null, bool raycast = false, bool sliced = false, float pixelsPerUnitMultiplier = 1f)
        {
            RectTransform rt = Create(name, parent).Centered(cx, cy, width, height);
            return AddImage(rt, sprite, tint, raycast, sliced, pixelsPerUnitMultiplier);
        }

        // ------------------------------------------------------------------ text

        /// <summary>Adds a configured legacy Text component to an existing RectTransform.</summary>
        public static Text AddText(RectTransform rt, string content, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool wrap = false, bool shadow = true, float lineSpacing = 1f)
        {
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = DefaultFont;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = style;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = lineSpacing;

            if (shadow)
            {
                Shadow effect = rt.gameObject.AddComponent<Shadow>();
                effect.effectColor = new Color(0f, 0f, 0f, 0.62f);
                effect.effectDistance = new Vector2(2f, -2f);
            }

            return text;
        }

        /// <summary>Creates a top-left anchored text block.</summary>
        public static Text CreateText(Transform parent, string name, string content, float x, float y, float width, float height, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool wrap = false, bool shadow = true, float lineSpacing = 1f)
        {
            RectTransform rt = Create(name, parent).TopLeft(x, y, width, height);
            return AddText(rt, content, fontSize, color, anchor, style, wrap, shadow, lineSpacing);
        }

        /// <summary>Creates a centre-pivoted text block (so it can be pulse-scaled around its middle).</summary>
        public static Text CreateCenteredText(Transform parent, string name, string content, float cx, float cy, float width, float height, int fontSize, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool wrap = false, bool shadow = true, float lineSpacing = 1f)
        {
            RectTransform rt = Create(name, parent).Centered(cx, cy, width, height);
            return AddText(rt, content, fontSize, color, anchor, style, wrap, shadow, lineSpacing);
        }

        // ------------------------------------------------------------------ buttons

        /// <summary>
        /// Adds a Button to a Graphic-only RectTransform and hooks up the shared juice component.
        /// Returns the Button; the caller wires onClick listeners at runtime (HudView / PopupManager).
        /// </summary>
        public static Button AddButton(RectTransform rt, Graphic target, ColorBlock? colors, SpriteState? spriteState, float hoverScale, float pressScale, bool playSound = true)
        {
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            if (colors.HasValue)
            {
                button.transition = Selectable.Transition.ColorTint;
                button.colors = colors.Value;
            }
            else if (spriteState.HasValue)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = spriteState.Value;
            }
            else
            {
                button.transition = Selectable.Transition.None;
            }

            UiButtonFx fx = rt.gameObject.AddComponent<UiButtonFx>();
            fx.hoverScale = hoverScale;
            fx.pressScale = pressScale;
            fx.playClickSound = playSound;
            return button;
        }

        /// <summary>Colour block for ColorTint buttons; the graphic's own colour is expected to be white.</summary>
        public static ColorBlock TintColors(Color normal, Color highlighted, Color pressed, Color disabled, float fade = 0.08f)
        {
            return new ColorBlock
            {
                normalColor = normal,
                highlightedColor = highlighted,
                pressedColor = pressed,
                selectedColor = normal,
                disabledColor = disabled,
                colorMultiplier = 1f,
                fadeDuration = fade
            };
        }

        /// <summary>State sprites for SpriteSwap buttons (normal / hover / pressed / disabled).</summary>
        public static SpriteState SwapSprites(Sprite normal, Sprite highlighted, Sprite pressed, Sprite disabled)
        {
            // Note: Unity 6's SpriteState has no "normal" sprite; the Image keeps whatever sprite
            // it already shows when the button returns to the normal state.
            return new SpriteState
            {
                highlightedSprite = highlighted,
                pressedSprite = pressed,
                selectedSprite = highlighted,
                disabledSprite = disabled
            };
        }

        /// <summary>Creates a pill button (white "chip_pill" 9-slice tinted through a ColorTint block) with a text label.</summary>
        public static Button CreatePillButton(Transform parent, string name, string label, float cx, float cy, float width, float height, Color normalTint, Color highlightTint, Color pressTint, int fontSize, Color labelColor, out Text labelText, float hoverScale = 1.035f)
        {
            RectTransform rt = Create(name, parent).Centered(cx, cy, width, height);
            Image bg = AddImage(rt, SlotGameSceneBuilder.SpritePillChip, Color.white, true, true, 1.0f);
            Button button = AddButton(rt, bg, TintColors(normalTint, highlightTint, pressTint, new Color(0.3f, 0.3f, 0.4f, 0.6f)), null, hoverScale, 0.955f);
            labelText = CreateText(rt, "Label", label, 0f, 0f, width, height, fontSize, labelColor, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            return button;
        }
    }
}
