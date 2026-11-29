using CloseTheDeal.Editor.Greybox;
using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.Editor.UI
{
    /// <summary>Shared pieces of the "part of the office" HUD: lit display digits, paper, letterheads and stamps.</summary>
    static class OfficeHudArt
    {
        internal const string LitMaterialPath = "Assets/_Project/UI/Fonts/SairaExpanded-Light Lit.mat";
        internal const string StampFolder = "Assets/_Project/UI/Stamps";
        const string DistanceFieldShader = "TextMeshPro/Distance Field";

        /// <summary>The mockup's numbers are 1080p pixels; the game's HUD canvas is laid out at 1440 x 810, so each corner group is drawn at this scale.</summary>
        internal const float DesignScale = 810f / 1080f;

        /// <summary>A group pinned to a canvas corner (or edge), laid out inside in mockup pixels and scaled to the canvas.</summary>
        internal static RectTransform Corner(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 mockupPosition, Vector2 size)
        {
            RectTransform rect = UiKitAssets.Node(parent, name);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = mockupPosition * DesignScale;
            rect.sizeDelta = size;
            rect.localScale = new Vector3(DesignScale, DesignScale, 1f);
            return rect;
        }

        /// <summary>Saira on its own atlas with a soft electric glow: the building's lit displays. Face stays white so the text colour carries the ink.</summary>
        internal static Material LitDigits(UiTokens tokens)
        {
            TMP_FontAsset font = tokens.Title.Font;
            if (font == null)
                return null;

            var material = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
            if (material != null && !GeneratedAssetGuard.MayOverwrite(LitMaterialPath))
                return material;

            Shader shader = Shader.Find(DistanceFieldShader);
            if (shader == null)
            {
                Debug.LogError("[Floor Race] TextMeshPro's Distance Field shader is missing; the lit digits fall back to the plain face.");
                return null;
            }

            ShaderUtilities.GetShaderPropertyIDs();
            bool created = material == null;
            if (created)
                material = new Material(font.material) { name = "SairaExpanded-Light Lit" };
            else
                material.CopyPropertiesFromMaterial(font.material);
            material.shader = shader;
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.EnableKeyword(ShaderUtilities.Keyword_Glow);
            Color glow = tokens.Electric;
            glow.a = 0.75f;
            material.SetColor(ShaderUtilities.ID_GlowColor, glow);
            material.SetFloat(ShaderUtilities.ID_GlowOffset, 0f);
            material.SetFloat(ShaderUtilities.ID_GlowInner, 0.05f);
            material.SetFloat(ShaderUtilities.ID_GlowOuter, 0.75f);
            material.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
            ShaderUtilities.UpdateShaderRatios(material);
            if (created)
                AssetDatabase.CreateAsset(material, LitMaterialPath);
            else
                EditorUtility.SetDirty(material);
            GeneratedAssetGuard.MarkGenerated(material);
            return material;
        }

        /// <summary>Lit digits whose baseline sits at y (pixels from the parent's top), aligned left, centre or right of x.</summary>
        internal static TextMeshProUGUI Digits(Transform parent, string name, float x, float baseline, float width, float size, string content,
            UiTokens tokens, Material lit, HorizontalAlignmentOptions align)
        {
            UiTypeRole role = tokens.Title;
            role.Size = size;
            role.Tracking = 0f;
            float left = align == HorizontalAlignmentOptions.Center ? x - width * 0.5f : align == HorizontalAlignmentOptions.Right ? x - width : x;
            TextMeshProUGUI text = OnBaseline(parent, name, left, baseline, width, size, content, role, tokens.Electric, align);
            if (lit != null)
                text.fontSharedMaterial = lit;
            return text;
        }

        /// <summary>A one-line label whose baseline sits at y, as the mockup's numbers give it.</summary>
        internal static TextMeshProUGUI OnBaseline(Transform parent, string name, float x, float baseline, float width, float size, string content,
            UiTypeRole role, Color colour, HorizontalAlignmentOptions align = HorizontalAlignmentOptions.Left, float tracking = 0f)
        {
            role.Size = size;
            role.Tracking = tracking;
            float height = size * 2f;
            TextMeshProUGUI text = UiKitAssets.Label(parent, name, x, baseline - height * 0.5f, width, height, content, role, colour);
            text.horizontalAlignment = align;
            text.verticalAlignment = VerticalAlignmentOptions.Baseline;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        /// <summary>How far every cut leans across per unit of height (40 px over 150 px, from the mockup); every cut leans the same way (/).</summary>
        internal const float Slope = 40f / 150f;

        /// <summary>A flat block with hard slanted cuts, placed by its top-left corner in mockup pixels.</summary>
        internal static UiSlant Slant(Transform parent, string name, float x, float y, float w, float h, Color colour, bool cutLeft, bool cutRight)
        {
            return SlantOn(UiKitAssets.At(parent, name, x, y, w, h), colour, cutLeft, cutRight);
        }

        internal static UiSlant SlantOn(RectTransform rect, Color colour, bool cutLeft, bool cutRight)
        {
            var slant = rect.gameObject.AddComponent<UiSlant>();
            slant.color = colour;
            slant.raycastTarget = false;
            slant.SetCut(Slope, cutLeft, cutRight);
            return slant;
        }

        /// <summary>Makes a holder slide in from its screen edge when shown (a fade with reduced motion). From is in the holder's parent's units.</summary>
        internal static void SlideIn(RectTransform holder, Vector2 from, float delay)
        {
            CanvasGroup group = Group(holder);
            var slide = holder.gameObject.AddComponent<UiEdgeSlide>();
            var so = new SerializedObject(slide);
            so.FindProperty("_from").vector2Value = from;
            so.FindProperty("_delay").floatValue = delay;
            so.FindProperty("_group").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Puts a slanted tag behind a kit panel that resizes at runtime (stretched to it, first in its draw order).</summary>
        internal static UiSlant TagBehind(RectTransform panel, Color colour)
        {
            RectTransform tag = UiKitAssets.Fill(panel, "SlantTag");
            tag.SetAsFirstSibling();
            return SlantOn(tag, colour, true, true);
        }

        /// <summary>Moves a rect's pivot to its centre without moving it, so it can swell from the middle.</summary>
        internal static void CentrePivot(RectTransform rect)
        {
            Vector2 shift = (new Vector2(0.5f, 0.5f) - rect.pivot) * rect.sizeDelta;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition += shift;
        }

        internal static CanvasGroup Group(Component on)
        {
            if (!on.TryGetComponent(out CanvasGroup group))
                group = on.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        /// <summary>A baked stamp sprite (PRIORITY, ACQUIRED, LET GO), or null with an error if it has not been baked.</summary>
        internal static Sprite Stamp(string word)
        {
            string path = StampFolder + "/Stamp_" + word.Replace(' ', '_') + ".png";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogError($"[Floor Race] No stamp sprite at {path}. Bake them: ArtSource/UI/motion/hud_v4/bake_stamps.jsx (see docs/systems/MENU_AND_HUD.md).");
            return sprite;
        }

        /// <summary>A stamp placed by its centre, rotated, drawn at half its baked size (the sprites are baked at 2x).</summary>
        internal static Image PlaceStamp(Transform parent, string name, Sprite sprite, float cx, float cy, float angle, float scale = 1f)
        {
            RectTransform rect = UiKitAssets.Node(parent, name);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(cx, -cy);
            rect.sizeDelta = (sprite != null ? sprite.rect.size * 0.5f : new Vector2(120f, 40f)) * scale;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image image = UiKitAssets.Img(rect, sprite, Color.white);
            image.enabled = sprite != null;
            return image;
        }
    }
}
