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
        const float StripWidth = 340f;
        const float CashTop = 114f, CashWidth = 264f, CashHeight = 28f;
        const float BandCentre = 54f, BandHeight = 88f, BandWidth = 600f;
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

            // Bright Frutiger Aero telemetry: frosted sky-white glass pills, glossy aqua gel accents, crisp navy typography.
            OfficeHudArt.EnsureAeroArt(tokens);

            var topLeft = new Vector2(0f, 1f);
            RectTransform desk = OfficeHudArt.Corner(root, "Desk", topLeft, topLeft, new Vector2(28f, -22f), new Vector2(StripWidth, 160f));
            CanvasGroup deskGroup = OfficeHudArt.Group(desk);

            RectTransform slab = UiKitAssets.Fill(desk, "FloorSlab");
            OfficeHudArt.SlideIn(slab, new Vector2(-240f, 0f), 0f);
            OfficeHudArt.AeroGlass(slab, "Card", 0f, 0f, 196f, 66f, tokens, large: false);
            Image cut = UiKitAssets.Img(UiKitAssets.At(slab, "Cut", 10f, 12f, 3f, 42f), UiKitArt.White, OfficeHudArt.BlueprintCobalt);
            cut.raycastTarget = false;
            Caps(OfficeHudArt.OnBaseline(slab, "Kicker", 22f, 16f, 140f, 9.5f, "FLOOR", tokens.Caption, OfficeHudArt.BlueprintCobalt, HorizontalAlignmentOptions.Left, 6f));

            UiTypeRole huge = tokens.Title;
            huge.Tracking = 0f;
            TMP_Text floorText = OfficeHudArt.OnBaseline(slab, "Number", 20f, 54f, 84f, 46f, "01", huge, tokens.Navy);
            OfficeHudArt.CentrePivot(floorText.rectTransform);
            TMP_Text countText = OfficeHudArt.OnBaseline(slab, "Count", 108f, 52f, 76f, 20f, "/10", huge, OfficeHudArt.BlueprintCobalt);

            RectTransform strip = UiKitAssets.Fill(desk, "GoalStrip");
            OfficeHudArt.SlideIn(strip, new Vector2(-240f, 0f), 0.05f);
            OfficeHudArt.AeroGlass(strip, "Card", 0f, 74f, 328f, 32f, tokens, large: false);
            Image dotImg = UiKitAssets.Img(UiKitAssets.At(strip, "Dot", 12f, 87f, 6f, 6f), UiKitArt.White, OfficeHudArt.BlueprintCobalt);
            dotImg.raycastTarget = false;
            TMP_Text goalText = OfficeHudArt.OnBaseline(strip, "Goal", 28f, 94f, 286f, 13f, "", tokens.Item, tokens.Navy, HorizontalAlignmentOptions.Left, 0.4f);
            goalText.enableAutoSizing = true;
            goalText.fontSizeMin = 10.5f;
            goalText.fontSizeMax = 13f;
            goalText.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform cash = UiKitAssets.Fill(desk, "Cash");
            OfficeHudArt.AeroGel(cash, "Pill", 0f, CashTop, CashWidth, CashHeight, OfficeHudArt.BlueprintCobalt, tokens, small: false);
            TMP_Text cashText = Caps(OfficeHudArt.OnBaseline(cash, "Line", 14f, CashTop + 19f, CashWidth - 28f, 11.5f, "", tokens.Label, Color.white, HorizontalAlignmentOptions.Left, 2f));
            CanvasGroup cashGroup = Quiet(cash);

            FloorRaceMemo memo = BuildMemo(root, tokens);
            BuildVictory(root, tokens, out CanvasGroup victoryGroup, out TMP_Text victoryKicker, out TMP_Text victoryTitle, out TMP_Text victoryDetail);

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
                GraphicMatchHud(so, tokens);
            }
            UiKitAssets.Set(component, "_goalText", goalText);
            UiKitAssets.Set(component, "_cashGroup", cashGroup);
            UiKitAssets.Set(component, "_cashText", cashText);
            UiKitAssets.Set(component, "_transitionGroup", transitionGroup);
            UiKitAssets.Set(component, "_transitionTitle", title);
            UiKitAssets.Set(component, "_transitionLine", line);
            UiKitAssets.Set(component, "_victoryGroup", victoryGroup);
            UiKitAssets.Set(component, "_victoryKicker", victoryKicker);
            UiKitAssets.Set(component, "_victoryTitle", victoryTitle);
            UiKitAssets.Set(component, "_victoryDetail", victoryDetail);
            GraphicItemHud(tokens);
            root.gameObject.SetActive(false);
            return true;
        }

        static FloorRaceMemo BuildMemo(RectTransform root, UiTokens tokens)
        {
            float u = OfficeHudArt.DesignScale;
            RectTransform holder = UiKitAssets.Node(root, "Memo");
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 1f);
            holder.sizeDelta = new Vector2(BandWidth * u, BandHeight * u);
            holder.anchoredPosition = new Vector2(0f, -BandCentre * u);
            holder.localRotation = Quaternion.identity;
            CanvasGroup group = Quiet(holder);

            RectTransform band = UiKitAssets.Fill(holder, "Band");
            band.pivot = new Vector2(0f, 0.5f);
            OfficeHudArt.AeroGlassOn(band, tokens, large: true, alpha: 0.96f);
            Hairline(band, "TopHair", true, OfficeHudArt.BlueprintCobalt, 2.5f);

            RectTransform content = UiKitAssets.Node(holder, "Content");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(BandWidth, BandHeight);
            content.localScale = new Vector3(u, u, 1f);
            CanvasGroup contentGroup = OfficeHudArt.Group(content);
            Caps(OfficeHudArt.OnBaseline(content, "BriefKicker", 30f, 20f, 540f, 9.5f, "[ FLOOR BRIEFING ]", tokens.Caption, OfficeHudArt.BlueprintCobalt, HorizontalAlignmentOptions.Center, 5f));
            UiTypeRole headline = tokens.Title;
            headline.Tracking = 2f;
            TMP_Text title = Caps(OfficeHudArt.OnBaseline(content, "Title", 95f, 52f, 410f, 28f, "", headline, tokens.Navy, HorizontalAlignmentOptions.Center));
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f;
            title.fontSizeMax = 28f;
            title.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text line = OfficeHudArt.OnBaseline(content, "Line", 30f, 74f, 540f, 14f, "", tokens.Body, tokens.Ink2, HorizontalAlignmentOptions.Center);
            line.overflowMode = TextOverflowModes.Ellipsis;
            Sprite priority = OfficeHudArt.Stamp("PRIORITY_WHITE");
            Sprite acquired = OfficeHudArt.Stamp("ACQUIRED_WHITE");
            Image stamp = OfficeHudArt.PlaceStamp(content, "Stamp", priority, 546f, 22f, 8f, 0.46f);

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

        static void BuildVictory(RectTransform root, UiTokens tokens, out CanvasGroup group, out TMP_Text kicker, out TMP_Text title, out TMP_Text detail)
        {
            RectTransform victory = UiKitAssets.Node(root, "Victory");
            victory.anchorMin = victory.anchorMax = victory.pivot = new Vector2(0.5f, 0.5f);
            victory.anchoredPosition = new Vector2(0f, 128f);
            victory.sizeDelta = new Vector2(780f, 156f);
            group = Quiet(victory);
            OfficeHudArt.AeroGlassOn(victory, tokens, large: true, alpha: 0.96f);

            RectTransform kickerPill = UiKitAssets.Node(victory, "KickerPill");
            kickerPill.anchorMin = kickerPill.anchorMax = kickerPill.pivot = new Vector2(0.5f, 0.5f);
            kickerPill.anchoredPosition = new Vector2(0f, 46f);
            kickerPill.sizeDelta = new Vector2(132f, 24f);
            OfficeHudArt.AeroGelOn(kickerPill, OfficeHudArt.BlueprintCobalt, tokens, small: true);

            kicker = Caps(Centred(kickerPill, "Kicker", 0f, 24f, "VICTORY", tokens.Caption, Color.white));
            kicker.rectTransform.sizeDelta = new Vector2(132f, 24f);
            kicker.fontSize = 10.5f;
            kicker.characterSpacing = 8f;

            UiTypeRole headline = tokens.Title;
            headline.Size = 34f;
            title = Caps(Centred(victory, "Title", 2f, 74f, string.Empty, headline, tokens.Navy));
            title.rectTransform.sizeDelta = new Vector2(716f, 64f);
            title.characterSpacing = 2f;
            title.enableAutoSizing = true;
            title.fontSizeMin = 20f;
            title.fontSizeMax = 34f;
            title.overflowMode = TextOverflowModes.Ellipsis;

            detail = Centred(victory, "Detail", -42f, 30f, string.Empty, tokens.Body, tokens.Ink2);
            detail.rectTransform.sizeDelta = new Vector2(716f, 28f);
            detail.enableAutoSizing = true;
            detail.fontSizeMin = 11f;
            detail.fontSizeMax = 14f;
            detail.overflowMode = TextOverflowModes.Ellipsis;
        }

        static void Hairline(Transform parent, string name, bool top, Color colour, float thickness = 1f)
        {
            RectTransform line = UiKitAssets.Node(parent, name);
            line.anchorMin = new Vector2(0f, top ? 1f : 0f);
            line.anchorMax = new Vector2(1f, top ? 1f : 0f);
            line.pivot = new Vector2(0.5f, top ? 1f : 0f);
            line.anchoredPosition = Vector2.zero;
            line.sizeDelta = new Vector2(0f, thickness);
            UiKitAssets.Img(line, null, colour);
        }

        static TMP_Text Caps(TMP_Text text)
        {
            text.fontStyle |= FontStyles.UpperCase;
            return text;
        }

        static void GraphicMatchHud(SerializedObject matchHud, UiTokens tokens)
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
            Transform oldMarkerBg = tag.Find("AeroTag");
            if (oldMarkerBg != null)
                Object.DestroyImmediate(oldMarkerBg.gameObject);
            RectTransform bg = UiKitAssets.Fill(tag, "AeroTag");
            bg.SetAsFirstSibling();
            Image bgImg = UiKitAssets.Img(bg, UiKitArt.White, OfficeHudArt.BlueprintPaper);
            bgImg.raycastTarget = false;
            Image borderImg = UiKitAssets.Img(UiKitAssets.Fill(bg, "Border"), UiKitArt.Outline1, OfficeHudArt.BlueprintBorder, Image.Type.Sliced);
            borderImg.raycastTarget = false;
            distance.font = tokens.Item.Font;
            distance.fontSize = 13.5f;
            distance.characterSpacing = 0f;
            distance.color = OfficeHudArt.BlueprintCobalt;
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

            Transform oldTag = panel.Find("GlassTag");
            if (oldTag != null)
                Object.DestroyImmediate(oldTag.gameObject);

            RectTransform glass = UiKitAssets.Fill(panel, "GlassTag");
            glass.SetAsFirstSibling();
            OfficeHudArt.AeroGlassOn(glass, tokens, large: false);

            foreach (TMP_Text label in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name == "Key")
                    continue;
                label.color = tokens.Navy;
                PrefabUtility.RecordPrefabInstancePropertyModifications(label);
            }

            foreach (RectTransform child in panel.GetComponentsInChildren<RectTransform>(true))
            {
                if (child.name == "KeyCap")
                    KeyTag(child, tokens);
            }
        }

        static void KeyTag(RectTransform keyCap, UiTokens tokens)
        {
            Transform parent = keyCap.parent;
            Transform oldKeyTag = parent.Find("KeyTag");
            if (oldKeyTag != null)
                Object.DestroyImmediate(oldKeyTag.gameObject);
            Transform key = parent.Find("Key");
            TMP_Text letter = key != null ? key.GetComponent<TMP_Text>() : null;
            OfficeHudArt.StyleKeyCap(keyCap, letter, tokens);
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
