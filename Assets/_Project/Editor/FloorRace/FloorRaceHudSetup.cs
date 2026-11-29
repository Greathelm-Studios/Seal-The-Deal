using CloseTheDeal.Editor.Lanes;
using CloseTheDeal.Editor.UI;
using CloseTheDeal.FloorRace;
using CloseTheDeal.MatchMode;
using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.Editor.FloorRace
{
    /// <summary>Builds the floor race HUD under the game menu's Hud from UI kit pieces.</summary>
    static class FloorRaceHudSetup
    {
        const string HudName = "FloorRaceHud";
        const string TokensPath = "Assets/_Project/UI/Tokens/UiTokens.asset";
        const float Margin = 48f, Bleed = 40f;
        const float SlabTop = 30f, SlabWidth = 360f, SlabHeight = 150f;
        const float StripTop = 190f, StripWidth = 560f, StripHeight = 48f;
        const float CashTop = 246f, CashWidth = 520f, CashHeight = 36f;
        const float BandCentre = 315f, BandHeight = 130f, BandTilt = 3f;
        const float TitleSize = 64f;

        public static bool AddToOpenScene()
        {
            GameMenu menu = Object.FindAnyObjectByType<GameMenu>();
            Transform hud = menu != null ? menu.transform.Find("Hud") : null;
            var race = Object.FindAnyObjectByType<FloorRaceDirector>();
            var match = Object.FindAnyObjectByType<MatchDirector>();
            var tokens = AssetDatabase.LoadAssetAtPath<UiTokens>(TokensPath);
            if (hud == null || race == null || match == null || tokens == null)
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

            // Direction C, "graphic cuts" (ArtSource/UI/motion/hud_directions/build_hud_directions.jsx, directionC; 1080p pixels):
            // a cobalt slab bleeding off the left edge with a huge floor number, the goal on a navy strip under it.
            Material lit = OfficeHudArt.LitDigits(tokens);
            var topLeft = new Vector2(0f, 1f);
            RectTransform desk = OfficeHudArt.Corner(root, "Desk", topLeft, topLeft, Vector2.zero, new Vector2(StripWidth + Bleed, 300f));
            CanvasGroup deskGroup = OfficeHudArt.Group(desk);

            RectTransform slab = UiKitAssets.Fill(desk, "FloorSlab");
            OfficeHudArt.SlideIn(slab, new Vector2(-480f, 0f), 0f);
            OfficeHudArt.Slant(slab, "Block", -Bleed, SlabTop, SlabWidth + Bleed, SlabHeight, tokens.Cobalt, false, true);
            float lean = SlabHeight * OfficeHudArt.Slope;
            UiSlant cut = OfficeHudArt.Slant(slab, "Cut", SlabWidth - lean + 6f, SlabTop, lean + 6f, SlabHeight, tokens.Cyan, true, true);
            UiTypeRole huge = tokens.Title;
            huge.Tracking = 0f;
            TMP_Text floorText = OfficeHudArt.OnBaseline(slab, "Number", Margin, SlabTop + 138f, 200f, 132f, "01", huge, tokens.Paper);
            OfficeHudArt.CentrePivot(floorText.rectTransform);
            TMP_Text countText = OfficeHudArt.OnBaseline(slab, "Count", 236f, SlabTop + 136f, 90f, 34f, "/10", huge, UiTokens.WithAlpha(tokens.Paper, 0.7f));

            RectTransform strip = UiKitAssets.Fill(desk, "GoalStrip");
            OfficeHudArt.SlideIn(strip, new Vector2(-480f, 0f), 0.06f);
            OfficeHudArt.Slant(strip, "Block", -Bleed, StripTop, StripWidth + Bleed, StripHeight, tokens.Navy, false, true);
            TMP_Text goalText = Caps(OfficeHudArt.OnBaseline(strip, "Goal", Margin, StripTop + 31f, StripWidth - Margin - 30f, 17f, "", tokens.Item, tokens.Paper, HorizontalAlignmentOptions.Left, 6f));
            goalText.enableAutoSizing = true;
            goalText.fontSizeMin = 12f;
            goalText.fontSizeMax = 17f;
            goalText.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform cash = UiKitAssets.Fill(desk, "Cash");
            OfficeHudArt.Slant(cash, "Block", -Bleed, CashTop, CashWidth + Bleed, CashHeight, tokens.Cobalt, false, true);
            TMP_Text cashText = Caps(OfficeHudArt.OnBaseline(cash, "Line", Margin, CashTop + 24f, CashWidth - Margin - 30f, 15f, "", tokens.Item, tokens.Paper, HorizontalAlignmentOptions.Left, 6f));
            CanvasGroup cashGroup = Quiet(cash);

            FloorRaceMemo memo = BuildMemo(root, tokens);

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
            UiKitAssets.Set(component, "_liftLight", cut);
            UiKitAssets.Set(component, "_deskGroup", deskGroup);
            UiKitAssets.Set(component, "_memo", memo);
            var hudSo = new SerializedObject(component);
            hudSo.FindProperty("_graphicNumbers").boolValue = true;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            Transform combat = hud.Find("CombatHud");
            UiKitAssets.Set(component, "_badgeRoleLine", combat != null ? combat.Find(ShootingLaneSetup.BadgeRolePath)?.GetComponent<TMP_Text>() : null);
            var matchHud = Object.FindAnyObjectByType<MatchHud>(FindObjectsInactive.Include);
            if (matchHud != null)
            {
                var so = new SerializedObject(matchHud);
                so.FindProperty("_memoAnnouncesTaken").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                GraphicMatchHud(so, tokens, lit);
            }
            UiKitAssets.Set(component, "_goalText", goalText);
            UiKitAssets.Set(component, "_cashGroup", cashGroup);
            UiKitAssets.Set(component, "_cashText", cashText);
            UiKitAssets.Set(component, "_transitionGroup", transitionGroup);
            UiKitAssets.Set(component, "_transitionTitle", title);
            UiKitAssets.Set(component, "_transitionLine", line);
            GraphicItemHud(tokens);
            root.gameObject.SetActive(false);
            return true;
        }

        static FloorRaceMemo BuildMemo(RectTransform root, UiTokens tokens)
        {
            float u = OfficeHudArt.DesignScale;
            RectTransform holder = UiKitAssets.Node(root, "Memo");
            holder.anchorMin = new Vector2(0f, 1f);
            holder.anchorMax = Vector2.one;
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(2f * Bleed * 4f * u, BandHeight * u);
            holder.anchoredPosition = new Vector2(0f, -BandCentre * u);
            holder.localRotation = Quaternion.Euler(0f, 0f, BandTilt);
            CanvasGroup group = Quiet(holder);

            RectTransform band = UiKitAssets.Fill(holder, "Band");
            band.pivot = new Vector2(0f, 0.5f);
            OfficeHudArt.SlantOn(band, tokens.Cobalt, false, false);

            RectTransform content = UiKitAssets.Node(holder, "Content");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(1920f, BandHeight);
            content.localScale = new Vector3(u, u, 1f);
            CanvasGroup contentGroup = OfficeHudArt.Group(content);
            UiTypeRole headline = tokens.Title;
            headline.Tracking = 4f;
            TMP_Text title = Caps(OfficeHudArt.OnBaseline(content, "Title", 260f, 72f, 1400f, 58f, "", headline, tokens.Paper, HorizontalAlignmentOptions.Center));
            TMP_Text line = OfficeHudArt.OnBaseline(content, "Line", 260f, 106f, 1400f, 20f, "", tokens.Body, UiTokens.WithAlpha(tokens.Paper, 0.85f), HorizontalAlignmentOptions.Center);
            Sprite priority = OfficeHudArt.Stamp("PRIORITY_WHITE");
            Sprite acquired = OfficeHudArt.Stamp("ACQUIRED_WHITE");
            Image stamp = OfficeHudArt.PlaceStamp(content, "Stamp", priority, 1500f, 20f, 10f, 1.2f);

            var memo = holder.gameObject.AddComponent<FloorRaceMemo>();
            UiKitAssets.Set(memo, "_tokens", tokens);
            UiKitAssets.Set(memo, "_group", group);
            UiKitAssets.Set(memo, "_band", band);
            UiKitAssets.Set(memo, "_content", content);
            UiKitAssets.Set(memo, "_contentGroup", contentGroup);
            UiKitAssets.Set(memo, "_title", title);
            UiKitAssets.Set(memo, "_line", line);
            UiKitAssets.Set(memo, "_stamp", stamp);
            UiKitAssets.Set(memo, "_priorityStamp", priority);
            UiKitAssets.Set(memo, "_acquiredStamp", acquired);
            return memo;
        }

        static TMP_Text Caps(TMP_Text text)
        {
            text.fontStyle |= FontStyles.UpperCase;
            return text;
        }

        static void GraphicMatchHud(SerializedObject matchHud, UiTokens tokens, Material lit)
        {
            var prompt = matchHud.FindProperty("_prompt").objectReferenceValue as GameObject;
            if (prompt != null)
                PaperTag((RectTransform)prompt.transform, prompt.transform.Find("HudFace"), tokens);
            var notice = matchHud.FindProperty("_notice").objectReferenceValue as RectTransform;
            if (notice != null)
                PaperTag(notice, notice.Find("HudFace"), tokens);

            var marker = matchHud.FindProperty("_edgeMarker").objectReferenceValue as UiEdgeMarker;
            if (marker == null)
                return;
            var markerSo = new SerializedObject(marker);
            var tag = markerSo.FindProperty("_tag").objectReferenceValue as RectTransform;
            var distance = markerSo.FindProperty("_distance").objectReferenceValue as TMP_Text;
            if (tag == null || distance == null)
                return;
            tag.sizeDelta = new Vector2(72f, 24f);
            HideImage(tag);
            OfficeHudArt.TagBehind(tag, tokens.Navy);
            distance.font = tokens.Title.Font;
            if (lit != null)
                distance.fontSharedMaterial = lit;
            distance.fontSize = 15f;
            distance.characterSpacing = 0f;
            distance.color = tokens.Electric;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tag);
            PrefabUtility.RecordPrefabInstancePropertyModifications(distance);
        }

        static void GraphicItemHud(UiTokens tokens)
        {
            var items = Object.FindAnyObjectByType<CloseTheDeal.Items.ItemHud>(FindObjectsInactive.Include);
            if (items == null)
                return;
            var so = new SerializedObject(items);
            foreach (string field in new[] { "_promptPlate", "_hands" })
            {
                var panel = so.FindProperty(field).objectReferenceValue as RectTransform;
                if (panel == null)
                    continue;
                if (field == "_hands")
                    panel = panel.Find("Plate") as RectTransform;
                if (panel == null)
                    continue;
                HideImage(panel.Find("Shadow"));
                PaperTag(panel, panel.Find("Surface"), tokens);
            }
        }

        static void PaperTag(RectTransform panel, Transform face, UiTokens tokens)
        {
            HideImage(face);
            HideImage(panel);
            foreach (RectTransform child in panel.GetComponentsInChildren<RectTransform>(true))
            {
                if (child.name == "KeyCap")
                    KeyTag(child, tokens);
            }

            OfficeHudArt.TagBehind(panel, tokens.Paper);
        }

        static void KeyTag(RectTransform keyCap, UiTokens tokens)
        {
            HideImage(keyCap);
            Transform parent = keyCap.parent;
            Transform key = parent.Find("Key");
            int index = key != null ? Mathf.Min(key.GetSiblingIndex(), keyCap.GetSiblingIndex()) : keyCap.GetSiblingIndex();
            RectTransform tag = UiKitAssets.Node(parent, "KeyTag");
            tag.anchorMin = keyCap.anchorMin;
            tag.anchorMax = keyCap.anchorMax;
            tag.pivot = keyCap.pivot;
            tag.anchoredPosition = keyCap.anchoredPosition;
            tag.sizeDelta = keyCap.sizeDelta;
            tag.SetSiblingIndex(index);
            OfficeHudArt.SlantOn(tag, tokens.Navy, true, true);
            if (key != null && key.TryGetComponent(out TMP_Text letter))
            {
                letter.color = tokens.Paper;
                PrefabUtility.RecordPrefabInstancePropertyModifications(letter);
            }
        }

        static void HideImage(Transform target)
        {
            if (target == null || !target.TryGetComponent(out Image image))
                return;
            image.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(image);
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
