using System.Collections.Generic;
using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CloseTheDeal.Editor.UI.UiKitAssets;
using static CloseTheDeal.Editor.UI.UiKitScreens;

namespace CloseTheDeal.Editor.UI
{
    /// <summary>Builds SessionPanel.prefab and ProblemPanel.prefab over the title's middle and right columns.</summary>
    internal static class UiKitSessionBuilder
    {
        const float Left = 976f;
        const float Width = 840f;

        internal static GameObject BuildSession()
        {
            UiTokens t = Tokens;
            RectTransform root = ScreenRoot("SessionPanel");
            RectTransform frame = DesignFrame(root, "Content");
            frame.gameObject.AddComponent<CanvasGroup>();
            var reveal = new List<CanvasGroup>();

            RectTransform head = RevealLine(frame, "Head");
            reveal.Add(head.GetComponent<CanvasGroup>());
            TMP_Text caption = Caption(head, out TMP_Text state);

            RectTransform statusLine = RevealLine(frame, "Status");
            reveal.Add(statusLine.GetComponent<CanvasGroup>());
            var status = Place<UiStatusLine>(UiKitComponents.StatusLine, statusLine, "StatusLine", Left, 764f);
            ((RectTransform)status.transform).sizeDelta = new Vector2(Width, 52f);
            ((RectTransform)status.transform.Find("Text")).sizeDelta = new Vector2(Width - 22f, 52f);

            RectTransform progress = RevealLine(frame, "Progress");
            reveal.Add(progress.GetComponent<CanvasGroup>());
            var chevrons = new Graphic[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform chevron = At(progress, "Step" + i, Left + i * 14f, 834f, 12f, 16f);
                chevrons[i] = Img(chevron, UiKitArt.Pointer, t.Hair);
                ((Image)chevrons[i]).preserveAspect = true;
            }

            Box(progress, "Track", Left + 56f, 841f, Width - 56f, 2f, t.Hair);
            RectTransform fill = At(progress, "Fill", 0f, 0f, 0f, 2f);
            fill.SetParent(progress.Find("Track"), false);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(0f, 0f);
            Img(fill, UiKitArt.White, t.Cobalt);
            TMP_Text detail = Label(progress, "Detail", Left, 858f, Width, 20f, "WAITING FOR STEAM", t.Caption, t.Ink3);

            RectTransform actions = RevealLine(frame, "Actions");
            reveal.Add(actions.GetComponent<CanvasGroup>());
            var cancel = Place<UiButton>(UiKitComponents.Secondary, actions, "Cancel", Left, 904f);
            ((RectTransform)cancel.transform).sizeDelta = new Vector2(240f, t.SecondaryHeight);
            SetLabel(cancel, "Cancel");
            Hint(actions, "CancelHint", Left + 264f, 912f, "Cancel", "UI/Cancel");
            cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit };

            var panel = root.gameObject.AddComponent<SessionPanel>();
            WireScreen(panel, frame, reveal, cancel);
            SetValue(panel, "_isDialog", 1f);
            Set(panel, "_caption", caption);
            Set(panel, "_state", state);
            Set(panel, "_status", status);
            Set(panel, "_fill", fill);
            SetArray(panel, "_chevrons", chevrons);
            Set(panel, "_detail", detail);
            Set(panel, "_cancel", cancel);
            return root.gameObject;
        }

        internal static GameObject BuildProblem()
        {
            UiTokens t = Tokens;
            RectTransform root = ScreenRoot("ProblemPanel");
            RectTransform frame = DesignFrame(root, "Content");
            frame.gameObject.AddComponent<CanvasGroup>();
            var reveal = new List<CanvasGroup>();

            RectTransform head = RevealLine(frame, "Head");
            reveal.Add(head.GetComponent<CanvasGroup>());
            TMP_Text caption = Caption(head, out TMP_Text state);
            state.text = "action needed";

            RectTransform notice = RevealLine(frame, "Notice");
            reveal.Add(notice.GetComponent<CanvasGroup>());
            Box(notice, "Plate", Left, 760f, Width, 124f, t.Amber);
            Box(notice, "Keyline", Left, 760f, Width, 124f, t.Navy, UiKitArt.Outline1);
            Box(notice, "Mark", Left + 24f, 784f, 12f, 12f, t.Navy); // the refusal mark: a navy square on amber
            TextMeshProUGUI headline = Label(notice, "Headline", Left + 52f, 772f, Width - 76f, 36f, "Unable to join. The game is full (8 players).", t.Item, t.Navy);
            headline.fontSize = 22f;
            headline.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI body = Label(notice, "Body", Left + 52f, 812f, Width - 76f, 60f,
                "A seat opens when a player leaves. Try again in a moment, or host your own game.", t.Body, t.Navy, TextAlignmentOptions.TopLeft, true);

            RectTransform actions = RevealLine(frame, "Actions");
            reveal.Add(actions.GetComponent<CanvasGroup>());
            var fix = Place<UiButton>(UiKitComponents.Primary, actions, "Fix", Left, 904f);
            ((RectTransform)fix.transform).sizeDelta = new Vector2(300f, t.SecondaryHeight);
            SetLabel(fix, "Try again");
            var back = Place<UiButton>(UiKitComponents.Secondary, actions, "Back", Left + 324f, 904f);
            ((RectTransform)back.transform).sizeDelta = new Vector2(180f, t.SecondaryHeight);
            SetLabel(back, "Back");
            Hint(actions, "BackHint", Left + 528f, 912f, "Back", "UI/Cancel");

            var panel = root.gameObject.AddComponent<ProblemPanel>();
            WireScreen(panel, frame, reveal, fix);
            SetValue(panel, "_isDialog", 1f);
            Set(panel, "_caption", caption);
            Set(panel, "_headline", headline);
            Set(panel, "_body", body);
            Set(panel, "_fix", fix);
            Set(panel, "_back", back);
            return root.gameObject;
        }

        internal static GameObject BuildJoin()
        {
            UiTokens t = Tokens;
            RectTransform root = ScreenRoot("JoinPanel");
            RectTransform frame = DesignFrame(root, "Content");
            frame.gameObject.AddComponent<CanvasGroup>();
            var reveal = new List<CanvasGroup>();

            RectTransform backing = RevealLine(frame, "Backing");
            reveal.Add(backing.GetComponent<CanvasGroup>());
            Box(backing, "Plate", Left - 48f, 684f, Width + 64f, 290f, t.Paper);
            Box(backing, "PlateBorder", Left - 48f, 684f, Width + 64f, 290f, t.Hair, UiKitArt.Ring8);

            RectTransform head = RevealLine(frame, "Head");
            reveal.Add(head.GetComponent<CanvasGroup>());
            Box(head, "Bullet", Left, 708f, 8f, 8f, t.Black);
            TextMeshProUGUI caption = Label(head, "Caption", Left + 16f, 700f, 500f, 24f, "§ 1  JOIN GAME", t.Section, t.Navy);
            caption.fontSize = 14f;
            TextMeshProUGUI state = Label(head, "State", Left + Width - 260f, 700f, 260f, 24f, "online", t.Caption, t.Ink3, TextAlignmentOptions.MidlineRight);
            Box(head, "Rule", Left, 728f, Width, 1f, t.Black);

            RectTransform body = RevealLine(frame, "Body");
            reveal.Add(body.GetComponent<CanvasGroup>());

            // Local mode: single calm prompt and Primary button.
            RectTransform localGroup = At(body, "LocalGroup", Left, 748f, Width, 150f);
            Label(localGroup, "LocalNote", 0f, 0f, Width, 28f,
                "Host in one copy, then join here. Start Steam to play with friends.", t.Body, t.Ink2);
            var joinLocal = Place<UiButton>(UiKitComponents.Primary, localGroup, "JoinLocal", 0f, 44f);
            ((RectTransform)joinLocal.transform).sizeDelta = new Vector2(300f, 52f);
            SetLabel(joinLocal, "Join on this PC");

            // Online mode: clean two-column layout without dividers, refresh chrome, or redundant subtitles.
            RectTransform onlineGroup = At(body, "OnlineGroup", Left, 742f, Width, 160f);
            Label(onlineGroup, "FriendsCaption", 0f, 0f, 240f, 18f, "FRIENDS", t.Section, t.Ink3).fontSize = 12f;

            var friendRows = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var row = Place<UiButton>(UiKitComponents.Secondary, onlineGroup, "FriendRow" + i, 0f, 26f + i * 44f);
                ((RectTransform)row.transform).sizeDelta = new Vector2(380f, 40f);
                SetLabel(row, "Friend · Join");
                row.gameObject.SetActive(false);
                friendRows[i] = row;
            }

            TextMeshProUGUI emptyText = Label(onlineGroup, "EmptyText", 0f, 28f, 380f, 28f, "No friends hosting.", t.Body, t.Ink2);

            Label(onlineGroup, "CodeCaption", 412f, 0f, 240f, 18f, "ROOM CODE", t.Section, t.Ink3).fontSize = 12f;
            TMP_InputField codeInput = CreateCodeInput(onlineGroup, t, 412f, 26f, 248f, 44f);

            var joinCode = Place<UiButton>(UiKitComponents.Primary, onlineGroup, "JoinCode", 672f, 26f);
            ((RectTransform)joinCode.transform).sizeDelta = new Vector2(168f, 44f);
            SetLabel(joinCode, "Join");

            var codeStatus = Place<UiStatusLine>(UiKitComponents.StatusLine, onlineGroup, "CodeStatus", 412f, 82f);
            ((RectTransform)codeStatus.transform).sizeDelta = new Vector2(428f, 52f);
            ((RectTransform)codeStatus.transform.Find("Text")).sizeDelta = new Vector2(406f, 52f);
            codeStatus.gameObject.SetActive(false);

            RectTransform actions = RevealLine(frame, "Actions");
            reveal.Add(actions.GetComponent<CanvasGroup>());
            var back = Place<UiButton>(UiKitComponents.Secondary, actions, "Back", Left, 914f);
            ((RectTransform)back.transform).sizeDelta = new Vector2(160f, 44f);
            SetLabel(back, "Back");
            var openFriends = Place<UiButton>(UiKitComponents.Secondary, actions, "OpenFriends", Left + 176f, 914f);
            ((RectTransform)openFriends.transform).sizeDelta = new Vector2(240f, 44f);
            SetLabel(openFriends, "Open Steam friends");

            var panel = root.gameObject.AddComponent<JoinPanel>();
            WireScreen(panel, frame, reveal, back);
            SetValue(panel, "_isDialog", 1f);
            Set(panel, "_state", state);
            Set(panel, "_onlineGroup", onlineGroup.gameObject);
            SetArray(panel, "_friendRows", friendRows);
            Set(panel, "_localGroup", localGroup.gameObject);
            Set(panel, "_joinLocal", joinLocal);
            Set(panel, "_emptyText", emptyText);
            Set(panel, "_codeInput", codeInput);
            Set(panel, "_joinCode", joinCode);
            Set(panel, "_codeStatus", codeStatus);
            Set(panel, "_openFriends", openFriends);
            Set(panel, "_back", back);
            return root.gameObject;
        }

        static TMP_InputField CreateCodeInput(Transform parent, UiTokens t, float x, float y, float w, float h)
        {
            RectTransform box = At(parent, "CodeInput", x, y, w, h);
            Image bg = Img(box, UiKitArt.White, Color.white, Image.Type.Simple, raycast: true);
            Box(box, "Outline", 0f, 0f, w, h, t.Navy, UiKitArt.Outline1);

            RectTransform textArea = Fill(box, "Text Area");
            textArea.offsetMin = new Vector2(14f, 4f);
            textArea.offsetMax = new Vector2(-14f, -4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            TMP_FontAsset font = t.Item.Font != null ? t.Item.Font : TMP_Settings.defaultFontAsset;
            TextMeshProUGUI placeholder = Label(textArea, "Placeholder", 0f, 0f, w - 28f, h - 8f, "6-CHAR CODE", t.Item, t.Ink3, TextAlignmentOptions.Midline);
            Stretch(placeholder.rectTransform);
            placeholder.font = font;
            placeholder.fontSize = 20f;
            placeholder.characterSpacing = 4f;

            TextMeshProUGUI inputText = Label(textArea, "Text", 0f, 0f, w - 28f, h - 8f, string.Empty, t.Item, t.Navy, TextAlignmentOptions.Midline);
            Stretch(inputText.rectTransform);
            inputText.font = font;
            inputText.fontSize = 20f;
            inputText.characterSpacing = 4f;
            inputText.richText = false;

            var input = box.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = textArea;
            input.textComponent = inputText;
            input.placeholder = placeholder;
            input.fontAsset = font;
            input.pointSize = 20f;
            input.characterLimit = 6;
            input.contentType = TMP_InputField.ContentType.Alphanumeric;
            input.customCaretColor = true;
            input.caretColor = t.Cobalt;
            input.caretWidth = 2;
            input.selectionColor = UiTokens.WithAlpha(t.Cobalt, 0.25f);
            return input;
        }

        static TMP_Text Caption(Transform parent, out TMP_Text state)
        {
            UiTokens t = Tokens;
            Box(parent, "Bullet", Left, 728f, 8f, 8f, t.Black);
            TextMeshProUGUI caption = Label(parent, "Caption", Left + 16f, 720f, 600f, 24f, "§ 1  JOIN GAME", t.Section, t.Navy);
            caption.fontSize = 14f;
            state = Label(parent, "State", Left + Width - 300f, 720f, 300f, 24f, "connecting", t.Caption, t.Ink3, TextAlignmentOptions.MidlineRight);
            Box(parent, "Rule", Left, 748f, Width, 1f, t.Black);
            return caption;
        }
    }
}
