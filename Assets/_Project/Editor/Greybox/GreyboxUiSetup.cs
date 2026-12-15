using CloseTheDeal.Net;
using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CloseTheDeal.Editor.Greybox
{
    /// <summary>Builds the minimal GameUI canvas and hands off to UiKitSetup.EnsureInOpenScene.</summary>
    public static class GreyboxUiSetup
    {
        const string CanvasName = "GameUI";
        const string OldCanvasName = "LobbyCanvas";

        static readonly Color Text = new(0.95f, 0.95f, 0.96f, 1f);

        /// <summary>Adds GameUI when missing, replacing legacy LobbyCanvas/JoinCodeGroup setups, and ensures UI kit.</summary>
        public static void Ensure(SteamLobby lobby)
        {
            GameMenu existing = Object.FindAnyObjectByType<GameMenu>();
            if (existing != null && existing.transform.Find("Menu/Card/StartSection/JoinCodeGroup") == null)
            {
                CloseTheDeal.Editor.UI.UiKitSetup.EnsureInOpenScene();
                return;
            }

            if (existing != null)
            {
                Debug.Log("[UI] The game menu predates codeless joining; rebuilding it.");
                Object.DestroyImmediate(existing.gameObject);
            }

            DestroyNamed(OldCanvasName);
            Build(lobby);
            CloseTheDeal.Editor.UI.UiKitSetup.EnsureInOpenScene();
        }

        /// <summary>Imports TextMeshPro essential resources into Assets/TextMesh Pro.</summary>
        [MenuItem("Seal the Deal/Greybox/Import TextMeshPro Essentials")]
        public static void ImportTextMeshProEssentials()
        {
            if (TextMeshProReady())
            {
                Debug.Log("[UI] TextMeshPro essentials already present.");
                return;
            }

            TMP_PackageResourceImporter.ImportResources(true, false, false);
            Debug.Log("[UI] Importing TextMeshPro essentials...");
        }

        static double _importDeadline;

        /// <summary>Headless batch entry point for importing TMP essentials (run without -quit).</summary>
        public static void ImportTextMeshProEssentialsAndExit()
        {
            if (TextMeshProReady())
            {
                Debug.Log("[UI] TextMeshPro essentials already present.");
                EditorApplication.Exit(0);
                return;
            }

            AssetDatabase.importPackageCompleted += OnImportCompleted;
            AssetDatabase.importPackageFailed += OnImportFailed;
            _importDeadline = EditorApplication.timeSinceStartup + 300.0;
            EditorApplication.update += WatchImportTimeout;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
        }

        static void OnImportCompleted(string packageName)
        {
            AssetDatabase.Refresh();
            Debug.Log($"[UI] Imported {packageName}.");
            EditorApplication.Exit(0);
        }

        static void OnImportFailed(string packageName, string error)
        {
            Debug.LogError($"[UI] Importing {packageName} failed: {error}");
            EditorApplication.Exit(1);
        }

        static void WatchImportTimeout()
        {
            if (EditorApplication.timeSinceStartup < _importDeadline)
                return;

            Debug.LogError("[UI] Timed out waiting for the TextMeshPro import.");
            EditorApplication.Exit(2);
        }

        // TMP_Settings throws instead of returning null when its settings asset is missing.
        static bool TextMeshProReady()
        {
            return Resources.Load<TMP_Settings>("TMP Settings") != null && TMP_Settings.defaultFontAsset != null;
        }

        static void Build(SteamLobby lobby)
        {
            if (!TextMeshProReady())
            {
                Debug.LogError("[UI] TextMeshPro essentials are missing. Run Seal the Deal > Greybox > Import TextMeshPro Essentials.");
                return;
            }

            EnsureEventSystem();

            var canvasGo = new GameObject(CanvasName);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 810f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            GameObject hudRoot = BuildHud(canvasGo.transform, out TMP_Text readout);

            var menu = canvasGo.AddComponent<GameMenu>();
            var so = new SerializedObject(menu);
            GreyboxSceneSetup.SetReference(so, "_lobby", lobby);
            GreyboxSceneSetup.SetReference(so, "_hudRoot", hudRoot);
            so.ApplyModifiedPropertiesWithoutUndo();

            var hud = canvasGo.AddComponent<PredictionDebugHud>();
            var serializedHud = new SerializedObject(hud);
            GreyboxSceneSetup.SetReference(serializedHud, "_text", readout);
            serializedHud.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log("[UI] Built minimal GameUI.");
        }

        static GameObject BuildHud(Transform canvas, out TMP_Text readout)
        {
            GameObject hud = Stretch(canvas, "Hud");

            // A white dot with a dark ring reads on both the grey walls and the sky.
            Block(hud.transform, "CrosshairRing", new Color(0f, 0f, 0f, 0.6f), new Vector2(14f, 14f));
            Block(hud.transform, "Crosshair", Text, new Vector2(6f, 6f));

            Chip(hud.transform, "MenuHint", "<b>Esc</b>  Menu", 18, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(150f, 40f));
            readout = Chip(hud.transform, "NetworkReadout", string.Empty, 16, new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(470f, 64f));
            return hud;
        }

        static TMP_Text Chip(Transform parent, string name, string content, float size, Vector2 corner, Vector2 offset, Vector2 chipSize)
        {
            var chip = new GameObject(name, typeof(RectTransform));
            chip.transform.SetParent(parent, false);
            var back = chip.AddComponent<UnityEngine.UI.Image>();
            back.color = new Color(0.05f, 0.06f, 0.08f, 0.78f);
            back.raycastTarget = false;
            Pin((RectTransform)chip.transform, corner, offset, chipSize);

            TMP_Text text = Label(chip.transform, "Text", content, size, Text);
            Fill(text.rectTransform, 14f);
            return text;
        }

        static TMP_Text Label(Transform parent, string name, string content, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            return text;
        }

        static TMP_Text Row(TMP_Text text, float height)
        {
            Size(text.gameObject, height);
            return text;
        }

        static void Rule(Transform parent)
        {
            var go = new GameObject("Divider", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<UnityEngine.UI.Image>();
            image.color = Divider;
            image.raycastTarget = false;
            Size(go, 1f);
        }

        static GameObject Section(Transform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Column(go, spacing, new RectOffset(0, 0, 0, 0));
            return go;
        }

        static GameObject RowGroup(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var row = go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 12f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            Size(go, ControlHeight);
            return go;
        }

        static void Column(GameObject go, float spacing, RectOffset padding)
        {
            var column = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            column.spacing = spacing;
            column.padding = padding;
            column.childAlignment = TextAnchor.UpperLeft;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
        }

        static void Size(GameObject go, float height, float preferredWidth = -1f, float flexibleWidth = -1f)
        {
            var element = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (element == null)
                element = go.AddComponent<UnityEngine.UI.LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            element.preferredWidth = preferredWidth;
            element.minWidth = preferredWidth;
            element.flexibleWidth = flexibleWidth;
        }

        static GameObject Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Fill((RectTransform)go.transform, 0f);
            return go;
        }

        static void Fill(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, 0f);
            rect.offsetMax = new Vector2(-inset, 0f);
        }

        static void Pin(RectTransform rect, Vector2 corner, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        static void Block(Transform parent, string name, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            Pin((RectTransform)go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        }

        static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null)
                return;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        static void DestroyNamed(string name)
        {
            GameObject old = GameObject.Find(name);
            if (old != null)
                Object.DestroyImmediate(old);
        }
    }
}
