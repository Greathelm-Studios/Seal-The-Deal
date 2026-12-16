using System;
using System.IO;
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
        internal static readonly Color Obsidian = new(0.024f, 0.035f, 0.067f, 1f);
        internal static readonly Color AeroAqua = new(0.24f, 0.68f, 0.96f, 0.88f);
        internal static readonly Color BlueprintPaper = new(0.984f, 0.988f, 0.996f, 0.95f);
        internal static readonly Color BlueprintBorder = new(0.145f, 0.388f, 0.922f, 0.42f);
        internal static readonly Color BlueprintPin = new(0.114f, 0.306f, 0.847f, 0.95f);
        internal static readonly Color BlueprintCobalt = new(0.133f, 0.369f, 0.902f, 1f);
        internal static readonly Color BlueprintKeyBorder = new(0.12f, 0.16f, 0.24f, 0.38f);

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
            Color glow = tokens.Cyan;
            glow.a = 0.35f;
            material.SetColor(ShaderUtilities.ID_GlowColor, glow);
            material.SetFloat(ShaderUtilities.ID_GlowOffset, 0f);
            material.SetFloat(ShaderUtilities.ID_GlowInner, 0.03f);
            material.SetFloat(ShaderUtilities.ID_GlowOuter, 0.22f);
            material.SetFloat(ShaderUtilities.ID_GlowPower, 0.30f);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.03f, 0.06f, 0.96f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.34f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.30f);
            ShaderUtilities.UpdateShaderRatios(material);
            if (created)
                AssetDatabase.CreateAsset(material, LitMaterialPath);
            else
                EditorUtility.SetDirty(material);
            GeneratedAssetGuard.MarkGenerated(material);
            return material;
        }

        /// <summary>Creates or updates a sharp SDF drop-shadow material so boxless white/cyan text reads cleanly over bright 3D glass.</summary>
        internal static Material ShadowText(TMP_FontAsset font, string assetName)
        {
            if (font == null)
                return null;

            string path = "Assets/_Project/UI/Fonts/" + assetName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && !GeneratedAssetGuard.MayOverwrite(path))
                return material;

            Shader shader = Shader.Find(DistanceFieldShader);
            if (shader == null)
                return null;

            ShaderUtilities.GetShaderPropertyIDs();
            bool created = material == null;
            if (created)
                material = new Material(font.material) { name = assetName };
            else
                material.CopyPropertiesFromMaterial(font.material);
            material.shader = shader;
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            material.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.03f, 0.06f, 0.90f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.30f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
            ShaderUtilities.UpdateShaderRatios(material);
            if (created)
                AssetDatabase.CreateAsset(material, path);
            else
                EditorUtility.SetDirty(material);
            GeneratedAssetGuard.MarkGenerated(material);
            return material;
        }

        internal static TMP_Text WithShadow(TMP_Text text, Material shadow)
        {
            if (text != null && shadow != null)
                text.fontSharedMaterial = shadow;
            return text;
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

        internal static void EnsureAeroArt(UiTokens tokens)
        {
            if (UiKitArt.Round12 == null)
                UiKitArt.Ensure(tokens);
        }

        /// <summary>Crisp Main-Menu-matched white architectural paper card with cobalt blueprint hairline and corner registration pins.</summary>
        internal static RectTransform AeroGlass(Transform parent, string name, float x, float y, float w, float h, UiTokens tokens, bool large = false, float alpha = 0.95f)
        {
            RectTransform rect = UiKitAssets.At(parent, name, x, y, w, h);
            AeroGlassOn(rect, tokens, large, alpha);
            return rect;
        }

        internal static void AeroGlassOn(RectTransform panel, UiTokens tokens, bool large = false, float alpha = 0.95f)
        {
            EnsureAeroArt(tokens);
            ClearOldBlueprint(panel);

            RectTransform shadow = UiKitAssets.Fill(panel, "AeroShadow", large ? -16f : -12f);
            shadow.anchoredPosition = new Vector2(0f, -3f);
            Image shadowImg = UiKitAssets.Img(shadow, large ? UiKitArt.Shadow20 : UiKitArt.Shadow12, UiTokens.WithAlpha(tokens.Navy, 0.10f));
            shadowImg.raycastTarget = false;

            Color paperColor = new(BlueprintPaper.r, BlueprintPaper.g, BlueprintPaper.b, alpha);
            Image paperImg = UiKitAssets.Img(UiKitAssets.Fill(panel, "AeroPaper"), UiKitArt.White, paperColor);
            paperImg.raycastTarget = false;

            if (large)
            {
                Image gridImg = UiKitAssets.Img(UiKitAssets.Fill(panel, "AeroGrid"), UiKitArt.Grid, new Color(tokens.Grid.r, tokens.Grid.g, tokens.Grid.b, 0.06f), Image.Type.Tiled);
                gridImg.raycastTarget = false;
            }

            Image borderImg = UiKitAssets.Img(UiKitAssets.Fill(panel, "AeroBorder"), UiKitArt.Outline1, BlueprintBorder, Image.Type.Sliced);
            borderImg.raycastTarget = false;

            CornerPin(panel, "PinTL", new Vector2(0f, 1f), new Vector2(0f, 1f));
            CornerPin(panel, "PinTR", new Vector2(1f, 1f), new Vector2(1f, 1f));
            CornerPin(panel, "PinBL", new Vector2(0f, 0f), new Vector2(0f, 0f));
            CornerPin(panel, "PinBR", new Vector2(1f, 0f), new Vector2(1f, 0f));
        }

        static void ClearOldBlueprint(RectTransform panel)
        {
            string[] oldNames = { "AeroShadow", "AeroGlass", "AeroPaper", "AeroGrid", "AeroBorder", "PinTL", "PinTR", "PinBL", "PinBR" };
            for (int i = 0; i < oldNames.Length; i++)
            {
                Transform child = panel.Find(oldNames[i]);
                if (child != null)
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        static void CornerPin(RectTransform panel, string name, Vector2 anchor, Vector2 pivot)
        {
            RectTransform pin = UiKitAssets.Node(panel, name);
            pin.anchorMin = pin.anchorMax = anchor;
            pin.pivot = pivot;
            pin.anchoredPosition = Vector2.zero;
            pin.sizeDelta = new Vector2(4f, 4f);
            Image img = UiKitAssets.Img(pin, UiKitArt.White, BlueprintPin);
            img.raycastTarget = false;
        }

        /// <summary>Flat architectural accent badge/pill (keeps "AeroDome" child name so runtime colour tints still work).</summary>
        internal static RectTransform AeroGel(Transform parent, string name, float x, float y, float w, float h, Color tint, UiTokens tokens, bool small = true)
        {
            RectTransform rect = UiKitAssets.At(parent, name, x, y, w, h);
            AeroGelOn(rect, tint, tokens, small);
            return rect;
        }

        internal static void AeroGelOn(RectTransform rect, Color tint, UiTokens tokens, bool small = true)
        {
            EnsureAeroArt(tokens);
            Image dome = UiKitAssets.Img(UiKitAssets.Fill(rect, "AeroDome"), UiKitArt.White, new Color(tint.r, tint.g, tint.b, Mathf.Max(0.95f, tint.a)));
            dome.raycastTarget = false;
        }

        /// <summary>Crisp squared cobalt architectural block (keeps "AeroOrb" child name).</summary>
        internal static RectTransform AeroOrb(Transform parent, string name, float x, float y, float w, float h, Color tint, UiTokens tokens)
        {
            RectTransform rect = UiKitAssets.At(parent, name, x, y, w, h);
            AeroOrbOn(rect, tint, tokens);
            return rect;
        }

        internal static void AeroOrbOn(RectTransform rect, Color tint, UiTokens tokens)
        {
            EnsureAeroArt(tokens);
            Image block = UiKitAssets.Img(UiKitAssets.Fill(rect, "AeroOrb"), UiKitArt.White, new Color(tint.r, tint.g, tint.b, 1f));
            block.raycastTarget = false;
        }

        /// <summary>Main-Menu-matched crisp white rounded keycap with thin dark-navy border and navy key text.</summary>
        internal static void StyleKeyCap(RectTransform keyCap, TMP_Text keyText, UiTokens tokens)
        {
            EnsureAeroArt(tokens);
            if (keyCap != null)
            {
                if (keyCap.TryGetComponent(out Image bg))
                {
                    bg.enabled = true;
                    bg.sprite = UiKitArt.Round8;
                    bg.type = Image.Type.Sliced;
                    bg.color = new Color(0.99f, 0.99f, 1f, 0.98f);
                    bg.raycastTarget = false;
                }
                Transform oldRing = keyCap.Find("KeyRing");
                if (oldRing != null)
                    UnityEngine.Object.DestroyImmediate(oldRing.gameObject);
                Image ring = UiKitAssets.Img(UiKitAssets.Fill(keyCap, "KeyRing"), UiKitArt.Ring8, BlueprintKeyBorder, Image.Type.Sliced);
                ring.raycastTarget = false;
            }
            if (keyText != null)
            {
                keyText.color = tokens.Navy;
                keyText.fontStyle &= ~FontStyles.Bold;
                EditorUtility.SetDirty(keyText);
            }
        }
    }
}
