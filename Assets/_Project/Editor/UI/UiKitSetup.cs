using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static CloseTheDeal.Editor.UI.UiKitAssets;

namespace CloseTheDeal.Editor.UI
{
    /// <summary>Additive scene setup and replacement tool for the UI kit (docs/systems/UI_KIT.md).</summary>
    public static class UiKitSetup
    {
        internal const string IntegrationScene = "Assets/_Project/Scenes/FloorRace.unity";
        const string CanvasName = "KitUI";
        const string CrosshairName = "KitCrosshair";

        [MenuItem("Seal the Deal/Lanes/Set Up UI")]
        public static void SetUpFromMenu()
        {
            BuildAssets();
            if (AddToOpenScene())
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        /// <summary>Rebuilds untouched kit prefabs and replaces the open scene's KitUI after confirmation.</summary>
        [MenuItem("Seal the Deal/Lanes/Replace UI In Open Scene")]
        public static void ReplaceFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Replace UI", "This rebuilds the kit's prefabs (any a person edited are skipped), deletes KitUI in the open scene and adds a fresh one. Changes made to KitUI in this scene are lost; the match lane's section in the in-game menu is carried across; other objects are untouched.", "Replace", "Cancel"))
                return;
            ParkMatchSection(); // out of KitUI before its prefabs are rebuilt under it
            BuildAssets(true); // the screens are rebuilt only when asked: this is the ask
            if (Replace())
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        /// <summary>Shell variant: rebuilds the kit's untouched assets, then Replace UI in FloorRace.unity, no question asked.</summary>
        public static void ReplaceFromCommandLine()
        {
            EditorSceneManager.OpenScene(IntegrationScene, OpenSceneMode.Single);
            ParkMatchSection(); // out of KitUI before its prefabs are rebuilt under it
            BuildAssets(true);
            if (!Replace())
            {
                EditorApplication.Exit(1);
                return;
            }

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        static bool Replace()
        {
            if (Object.FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include) == null)
            {
                Debug.LogError("[UI] No game menu in the open scene, so KitUI was left as it is.");
                return false;
            }

            UiRoot old = Object.FindAnyObjectByType<UiRoot>(FindObjectsInactive.Include);
            if (old != null)
            {
                ParkMatchSection();
                Object.DestroyImmediate(old.gameObject);
            }

            return AddToOpenScene();
        }

        /// <summary>Shell entry: builds the assets and adds the kit to FloorRace.unity, then saves it.</summary>
        public static void SetUpFromCommandLine()
        {
            BuildAssets();
            EditorSceneManager.OpenScene(IntegrationScene, OpenSceneMode.Single);
            if (AddToOpenScene())
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Shell entry: rebuilds the kit's untouched tokens, sprites and component prefabs; no scene is opened or saved.
        /// -handBack &lt;asset path&gt; first hands that one asset back to the tool (Let the Tool Rebuild Selected);
        /// -rebuildScreens rebuilds the screen prefabs too.
        /// </summary>
        public static void BuildAssetsFromCommandLine()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-handBack");
            if (at >= 0 && at + 1 < args.Length)
            {
                Object asset = AssetDatabase.LoadMainAssetAtPath(args[at + 1]);
                if (asset == null)
                {
                    Debug.LogError("[UI] -handBack: no asset at " + args[at + 1]);
                    EditorApplication.Exit(1);
                    return;
                }

                CloseTheDeal.Editor.Greybox.GeneratedAssetGuard.MarkGenerated(asset);
            }

            BuildAssets(System.Array.IndexOf(args, "-rebuildScreens") >= 0);
        }

        /// <summary>Builds tokens, sprites, component prefabs, and missing (or requested) screen prefabs.</summary>
        public static void BuildAssets(bool rebuildScreens = false)
        {
            UiTokens tokens = EnsureTokens();
            UiKitArt.Ensure(tokens);
            UiKitComponents.Build();
            UiKitScreens.Build(rebuildScreens);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Ensures kit assets exist and adds KitUI to the open scene (used by GreyboxUiSetup.Ensure).</summary>
        public static void EnsureInOpenScene()
        {
            EnsureAssets();
            AddToOpenScene();
        }

        static void EnsureAssets()
        {
            LoadPrefabsIfNeeded();
            if (Tokens == null || UiKitScreens.Canvas == null || UiKitComponents.Crosshair == null)
                BuildAssets();
        }

        /// <summary>Adds what is missing to the open scene. True when something was added.</summary>
        public static bool AddToOpenScene()
        {
            GameMenu menu = Object.FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include);
            if (menu == null)
            {
                Debug.LogError("[UI] No game menu in the open scene. Run Seal the Deal > Greybox > Set Up Scene (or the lane's own setup) first.");
                return false;
            }

            LoadPrefabsIfNeeded();
            ReportTitleSky();
            bool added = EnsureEventSystem();
            added |= EnsureCrosshair(menu);
            // The movement lane's feed (speed, spread, hits) on the kit crosshair (review #563).
            added |= CloseTheDeal.Editor.Lanes.MovementLaneSetup.EnsureCrosshairFeed();
            added |= EnsureMenuFade(menu);
            added |= HideMenuHints(menu);
            added |= EnsureNetworkReadout(menu);

            UiRoot existing = Object.FindAnyObjectByType<UiRoot>(FindObjectsInactive.Include);
            if (existing != null)
                return RelinkMenu(existing, menu) | MoveMatchSection(existing, menu) | added;

            UiRoot root = BuildCanvas(menu);
            MoveMatchSection(root, menu);
            Debug.Log("[UI] Added the UI kit (title, settings, quit confirm, in-game menu, focus marks) to the scene.");
            return true;
        }

        internal const string MatchSlotPath = "InGameMenu/Content/MatchSlot";
        const string MatchSectionName = "MatchSection";

        static bool MoveMatchSection(UiRoot root, GameMenu menu)
        {
            Transform slot = root.transform.Find(MatchSlotPath);
            if (slot == null || slot.childCount > 0)
                return false;
            Transform section = menu.transform.Find("Menu/Card/" + MatchSectionName) ?? menu.transform.Find(MatchSectionName);
            if (section == null)
                return false;
            section.SetParent(slot, false);
            CloseTheDeal.Editor.Lanes.GameModeLaneSetup.StyleMatchSummary((RectTransform)section, AssetDatabase.LoadAssetAtPath<UiTokens>(TokensPath));
            Debug.Log("[UI] Moved the match lane's section from the playtest card into the in-game menu (" + MatchSlotPath + ").");
            return true;
        }

        static void ParkMatchSection()
        {
            UiRoot old = Object.FindAnyObjectByType<UiRoot>(FindObjectsInactive.Include);
            GameMenu menu = Object.FindAnyObjectByType<GameMenu>(FindObjectsInactive.Include);
            Transform slot = old != null ? old.transform.Find(MatchSlotPath) : null;
            if (slot == null || menu == null)
                return;
            Transform card = menu.transform.Find("Menu/Card");
            for (int i = slot.childCount - 1; i >= 0; i--)
                slot.GetChild(i).SetParent(card != null ? card : menu.transform, false);
        }

        // The HUD carries no "Esc · Menu" hint: players know Esc, and the top-left corner belongs to the floor race HUD.
        static bool HideMenuHints(GameMenu menu)
        {
            Transform hud = menu.transform.Find("Hud");
            if (hud == null)
                return false;

            bool changed = false;
            foreach (string name in new[] { MenuHintName, "MenuHint" })
            {
                Transform hint = hud.Find(name);
                if (hint == null || !hint.gameObject.activeSelf)
                    continue;
                hint.gameObject.SetActive(false);
                changed = true;
            }
            return changed;
        }

        static bool EnsureNetworkReadout(GameMenu menu)
        {
            Transform hud = menu.transform.Find("Hud");
            if (hud == null || hud.Find(ReadoutName) != null || UiKitComponents.Plate == null)
                return false;

            // The readout hides its text's parent (the plate), so it lives on a holder above the plate: hidden, it can
            // still hear Show network stats come back on.
            RectTransform holder = Node(hud, ReadoutName);
            // Compact top-right diagnostics pill, shown only when Settings › Accessibility › Show network stats is on.
            Pin(holder, Vector2.one, new Vector2(-16f, -16f), new Vector2(424f, 60f));
            var plate = Instance<RectTransform>(UiKitComponents.Plate, holder, "Plate");
            Stretch(plate);
            StyleReadoutPlate(plate, Tokens);
            TextMeshProUGUI text = Label(plate, "Text", 10f, 6f, 404f, 48f, string.Empty, Tokens.Caption, Tokens.Navy, TextAlignmentOptions.TopLeft, false);
            text.fontSize = 9.8f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 9.8f;
            var readout = holder.gameObject.AddComponent<PredictionDebugHud>();
            Set(readout, "_text", text);

            foreach (PredictionDebugHud old in menu.GetComponents<PredictionDebugHud>())
            {
                old.enabled = false;
                EditorUtility.SetDirty(old);
            }

            SwitchOff(hud, "NetworkReadout");
            return true;
        }

        internal static void StyleReadoutPlate(RectTransform plate, UiTokens tokens)
        {
            if (plate == null || tokens == null)
                return;
            foreach (string old in new[] { "Surface", "Shadow" })
            {
                Transform child = plate.Find(old);
                if (child != null && child.TryGetComponent(out Image img))
                    img.enabled = false;
            }
            OfficeHudArt.AeroGlassOn(plate, tokens, large: false, alpha: 0.94f);
            Transform textChild = plate.Find("Text");
            if (textChild != null)
                textChild.SetAsLastSibling();
        }

        const string MenuHintName = "KitMenuHint";
        const string ReadoutName = "KitNetworkReadout";

        static void Pin(RectTransform rect, Vector2 corner, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        static void SwitchOff(Transform hud, string name)
        {
            Transform old = hud.Find(name);
            if (old != null)
                old.gameObject.SetActive(false);
        }

        static void ReportTitleSky()
        {
            if (RenderSettings.skybox == null)
                Debug.LogWarning("[UI] This scene has no sky material, so the title shows the flat fallback sky instead of the live one. Seal the Deal > Art > Apply Office Look gives it the game's sky.");
            else
                Debug.Log("[UI] The title will show this scene's sky (" + RenderSettings.skybox.name + ") live behind its window frame.");
        }

        static void LoadPrefabsIfNeeded()
        {
            if (Tokens == null)
                Tokens = AssetDatabase.LoadAssetAtPath<UiTokens>(TokensPath);
            if (UiKitScreens.Canvas == null)
                UiKitScreens.Canvas = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenFolder + "/KitCanvas.prefab");
            if (UiKitScreens.PartyLobby == null)
                UiKitScreens.PartyLobby = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenFolder + "/PartyLobbyScreen.prefab");
            if (UiKitComponents.Crosshair == null)
                UiKitComponents.Crosshair = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Crosshair.prefab");
            if (UiKitComponents.KeyHint == null)
                UiKitComponents.KeyHint = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/KeyHint.prefab");
            if (UiKitComponents.Plate == null)
                UiKitComponents.Plate = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Plate.prefab");
        }

        static UiRoot BuildCanvas(GameMenu menu)
        {
            var root = Instance<UiRoot>(UiKitScreens.Canvas, null, CanvasName);
            Set(root, "_menu", menu);
            return root;
        }

        static bool RelinkMenu(UiRoot root, GameMenu menu)
        {
            bool changed = false;
            var so = new SerializedObject(root);
            if (so.FindProperty("_menu").objectReferenceValue == null)
            {
                Set(root, "_menu", menu);
                Debug.Log("[UI] Pointed the UI kit at the rebuilt game menu.");
                changed = true;
            }

            if (so.FindProperty("_partyLobby").objectReferenceValue == null)
            {
                PartyLobbyScreen partyLobby = root.GetComponentInChildren<PartyLobbyScreen>(true);
                if (partyLobby == null && UiKitScreens.PartyLobby != null)
                {
                    partyLobby = Instance<PartyLobbyScreen>(UiKitScreens.PartyLobby, root.transform, "PartyLobbyScreen");
                    partyLobby.gameObject.SetActive(false);
                }

                if (partyLobby != null)
                {
                    Set(root, "_partyLobby", partyLobby);
                    changed = true;
                }
            }

            if (!changed)
                Debug.Log("[UI] The scene already has the UI kit; left it as it is.");
            return changed;
        }

        static bool EnsureCrosshair(GameMenu menu)
        {
            Transform hud = menu.transform.Find("Hud");
            if (hud == null || hud.GetComponentInChildren<UiCrosshair>(true) != null || UiKitComponents.Crosshair == null)
                return false;

            var crosshair = Instance<RectTransform>(UiKitComponents.Crosshair, hud, CrosshairName);
            crosshair.anchorMin = crosshair.anchorMax = crosshair.pivot = new Vector2(0.5f, 0.5f);
            crosshair.anchoredPosition = Vector2.zero;
            crosshair.SetAsFirstSibling();
            foreach (string old in new[] { "Crosshair", "CrosshairRing" })
            {
                Transform t = hud.Find(old);
                if (t != null)
                    t.gameObject.SetActive(false);
            }

            return true;
        }

        static bool EnsureMenuFade(GameMenu menu)
        {
            Transform card = menu.transform.Find("Menu");
            if (card == null || card.GetComponent<UiFadeIn>() != null)
                return false;
            var fade = card.gameObject.AddComponent<UiFadeIn>();
            Set(fade, "_tokens", Tokens);
            return true;
        }

        static bool EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null)
                return false;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
            return true;
        }
    }
}
