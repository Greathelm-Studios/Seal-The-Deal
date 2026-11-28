using CloseTheDeal.Editor.UI;
using CloseTheDeal.FloorRace;
using CloseTheDeal.MatchMode;
using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CloseTheDeal.Editor.FloorRace
{
    /// <summary>Builds the floor race HUD under the game menu's Hud from UI kit pieces.</summary>
    static class FloorRaceHudSetup
    {
        const string HudName = "FloorRaceHud";
        const string TokensPath = "Assets/_Project/UI/Tokens/UiTokens.asset";
        const string PlatePath = "Assets/_Project/UI/Kit/Plate.prefab";
        const float Margin = 24f, Pad = 16f;
        const float BlockWidth = 460f, BlockHeight = 88f, BlockInset = 8f;
        const float TileSize = BlockHeight - 2f * BlockInset;
        const float NumberSize = 44f;
        const float CashWidth = BlockWidth, CashHeight = 44f;
        const float TitleSize = 64f;

        public static bool AddToOpenScene()
        {
            GameMenu menu = Object.FindAnyObjectByType<GameMenu>();
            Transform hud = menu != null ? menu.transform.Find("Hud") : null;
            var race = Object.FindAnyObjectByType<FloorRaceDirector>();
            var match = Object.FindAnyObjectByType<MatchDirector>();
            var tokens = AssetDatabase.LoadAssetAtPath<UiTokens>(TokensPath);
            var plate = AssetDatabase.LoadAssetAtPath<GameObject>(PlatePath);
            if (hud == null || race == null || match == null || tokens == null || plate == null)
            {
                Debug.LogError("[Floor Race] No HUD added: the scene needs the game menu, the Match, the Floor Race object and the UI kit.");
                return false;
            }

            Transform old = hud.Find(HudName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            RectTransform holder = UiKitAssets.Node(hud, HudName);
            UiKitAssets.Stretch(holder);
            RectTransform root = UiKitAssets.Node(holder, "Root");
            UiKitAssets.Stretch(root);

            // Top left, one block like a lift's floor indicator: the number on a cobalt tile, then the goal and the room.
            // Opaque so it reads over white walls, bright sky and dark carpet alike.
            var corner = new Vector2(0f, 1f);
            var round16 = AssetDatabase.LoadAssetAtPath<Sprite>(UiKitArt.Folder + "/Kit_Round16.png");
            var round8 = AssetDatabase.LoadAssetAtPath<Sprite>(UiKitArt.Folder + "/Kit_Round8.png");
            RectTransform block = UiKitAssets.Node(root, "FloorBlock");
            block.anchorMin = block.anchorMax = block.pivot = corner;
            block.anchoredPosition = new Vector2(Margin, -Margin);
            block.sizeDelta = new Vector2(BlockWidth, BlockHeight);
            UiKitAssets.Img(block, round16, UiTokens.WithAlpha(tokens.Paper, 0.94f));

            RectTransform tile = UiKitAssets.At(block, "Tile", BlockInset, BlockInset, TileSize, TileSize);
            UiKitAssets.Img(tile, round8, tokens.Cobalt);
            UiTypeRole number = tokens.Item;
            number.Size = NumberSize;
            number.Tracking = 0f;
            TMP_Text floorText = UiKitAssets.Label(tile, "Number", 0f, 2f, TileSize, 50f, "1", number, tokens.Paper, TextAlignmentOptions.Midline);
            floorText.overflowMode = TextOverflowModes.Overflow;
            TMP_Text countText = UiKitAssets.Label(tile, "Count", 0f, 50f, TileSize, 16f, "OF 10", tokens.Micro, UiTokens.WithAlpha(tokens.Paper, 0.8f), TextAlignmentOptions.Midline);

            float textX = BlockInset + TileSize + Pad;
            float textWidth = BlockWidth - textX - Pad;
            TMP_Text goalText = UiKitAssets.Label(block, "Goal", textX, 14f, textWidth, 30f, "", tokens.Item, tokens.Navy);
            goalText.enableAutoSizing = true;
            goalText.fontSizeMin = 15f;
            goalText.fontSizeMax = tokens.Item.Size;
            TMP_Text roomText = UiKitAssets.Label(block, "Room", textX, 50f, textWidth, 20f, "", tokens.Caption, tokens.Ink3);

            RectTransform cash = Plate(plate, root, "Cash", corner, new Vector2(Margin, -Margin - BlockHeight - 8f), new Vector2(CashWidth, CashHeight));
            TMP_Text cashText = UiKitAssets.Label(cash, "Line", Pad, 6f, CashWidth - 2f * Pad, 32f, "", tokens.Item, tokens.Cobalt);
            CanvasGroup cashGroup = Quiet(cash);

            RectTransform transition = UiKitAssets.Node(root, "Transition");
            UiKitAssets.Stretch(transition);
            UiKitAssets.Img(transition, null, tokens.Navy);
            CanvasGroup transitionGroup = Quiet(transition);
            // The kit's Title face draws in navy whatever the colour, which vanishes on this navy screen.
            UiTypeRole big = tokens.Item;
            big.Size = TitleSize;
            TMP_Text title = Centred(transition, "Title", 60f, 96f, "FLOOR 2", big, tokens.Paper);
            TMP_Text line = Centred(transition, "Line", -30f, 40f, "", tokens.Body, tokens.Silver);

            var component = holder.gameObject.AddComponent<FloorRaceHud>();
            UiKitAssets.Set(component, "_race", race);
            UiKitAssets.Set(component, "_match", match);
            UiKitAssets.Set(component, "_root", root.gameObject);
            UiKitAssets.Set(component, "_floorText", floorText);
            UiKitAssets.Set(component, "_floorCountText", countText);
            UiKitAssets.Set(component, "_roomText", roomText);
            UiKitAssets.Set(component, "_goalText", goalText);
            UiKitAssets.Set(component, "_cashGroup", cashGroup);
            UiKitAssets.Set(component, "_cashText", cashText);
            UiKitAssets.Set(component, "_transitionGroup", transitionGroup);
            UiKitAssets.Set(component, "_transitionTitle", title);
            UiKitAssets.Set(component, "_transitionLine", line);
            root.gameObject.SetActive(false);
            return true;
        }

        static RectTransform Plate(GameObject prefab, Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = UiKitAssets.Instance<RectTransform>(prefab, parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static CanvasGroup Quiet(RectTransform rect)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        static TMP_Text Centred(RectTransform parent, string name, float y, float height, string content, UiTypeRole role, Color colour)
        {
            TextMeshProUGUI text = UiKitAssets.Label(parent, name, 0f, 0f, 1200f, height, content, role, colour, TextAlignmentOptions.Midline);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y);
            return text;
        }
    }
}
