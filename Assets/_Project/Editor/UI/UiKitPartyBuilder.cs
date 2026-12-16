using System.Collections.Generic;
using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CloseTheDeal.Editor.UI.UiKitAssets;
using static CloseTheDeal.Editor.UI.UiKitScreens;

namespace CloseTheDeal.Editor.UI
{
    /// <summary>Builds PartyLobbyScreen.prefab over the title's middle and right columns.</summary>
    internal static class UiKitPartyBuilder
    {
        const float Left = 976f;
        const float Width = 840f;

        internal static GameObject BuildPartyLobby()
        {
            UiTokens t = Tokens;
            RectTransform root = ScreenRoot("PartyLobbyScreen");
            RectTransform frame = DesignFrame(root, "Content");
            frame.gameObject.AddComponent<CanvasGroup>();
            var reveal = new List<CanvasGroup>();

            RectTransform backing = RevealLine(frame, "Backing");
            reveal.Add(backing.GetComponent<CanvasGroup>());
            Box(backing, "Plate", Left - 48f, 592f, Width + 64f, 420f, t.Paper);
            Box(backing, "PlateBorder", Left - 48f, 592f, Width + 64f, 420f, t.Hair, UiKitArt.Ring8);

            RectTransform head = RevealLine(frame, "Head");
            reveal.Add(head.GetComponent<CanvasGroup>());
            Box(head, "Bullet", Left, 620f, 8f, 8f, t.Black);
            TextMeshProUGUI caption = Label(head, "Caption", Left + 16f, 612f, 260f, 24f, "§ PARTY LOBBY", t.Section, t.Navy);
            caption.fontSize = 14f;
            TextMeshProUGUI mode = Label(head, "Mode", Left + 280f, 612f, 140f, 24f, "online", t.Caption, t.Ink3);
            TextMeshProUGUI partyCode = Label(head, "PartyCode", Left + 436f, 612f, 128f, 24f, "------", t.Section, t.Navy, TextAlignmentOptions.MidlineRight);
            partyCode.fontSize = 14f;

            var copyCode = Place<UiButton>(UiKitComponents.Quiet, head, "CopyCode", Left + 572f, 608f);
            ((RectTransform)copyCode.transform).sizeDelta = new Vector2(88f, 30f);
            SetLabel(copyCode, "Copy");

            TextMeshProUGUI countText = Label(head, "CountText", Left + Width - 110f, 612f, 110f, 24f, "1 / 8", t.Caption, t.Navy, TextAlignmentOptions.MidlineRight);
            Box(head, "Rule", Left, 644f, Width, 1f, t.Black);

            RectTransform body = RevealLine(frame, "Body");
            reveal.Add(body.GetComponent<CanvasGroup>());

            var findMatch = Place<UiButton>(UiKitComponents.Primary, body, "FindMatch", Left, 660f);
            ((RectTransform)findMatch.transform).sizeDelta = new Vector2(340f, 46f);
            SetLabel(findMatch, "Find Match");

            var customMatch = Place<UiButton>(UiKitComponents.Secondary, body, "CustomMatch", Left, 716f);
            ((RectTransform)customMatch.transform).sizeDelta = new Vector2(340f, 44f);
            SetLabel(customMatch, "Custom Match");

            var inviteFriends = Place<UiButton>(UiKitComponents.Secondary, body, "InviteFriends", Left, 770f);
            ((RectTransform)inviteFriends.transform).sizeDelta = new Vector2(340f, 44f);
            SetLabel(inviteFriends, "Invite Friends");

            var leaveParty = Place<UiButton>(UiKitComponents.Quiet, body, "LeaveParty", Left, 824f);
            ((RectTransform)leaveParty.transform).sizeDelta = new Vector2(340f, 40f);
            SetLabel(leaveParty, "Leave Party");

            const float rosterX = Left + 372f;
            const float rosterW = 468f;
            RectTransform partyRosterGroup = At(body, "PartyRosterGroup", rosterX, 660f, rosterW, 216f);
            Label(partyRosterGroup, "PartyRosterCaption", 0f, 0f, 240f, 18f, "PARTY", t.Section, t.Ink3).fontSize = 12f;
            var partyRowNames = new Object[8];
            var partyRowTags = new Object[8];
            for (int i = 0; i < 8; i++)
            {
                float y = 22f + i * 24f;
                partyRowNames[i] = Label(partyRosterGroup, "RowName" + i, 0f, y, 340f, 22f, "—", t.Label, t.Navy);
                partyRowTags[i] = Label(partyRosterGroup, "RowTag" + i, 348f, y, 120f, 22f, string.Empty, t.Caption, t.Ink3, TextAlignmentOptions.MidlineRight);
            }

            RectTransform matchRosterGroup = At(body, "MatchRosterGroup", rosterX, 660f, rosterW, 216f);
            Label(matchRosterGroup, "FirmACaption", 0f, 0f, 224f, 18f, "FIRM A", t.Section, t.Cobalt).fontSize = 12f;
            Label(matchRosterGroup, "FirmBCaption", 244f, 0f, 224f, 18f, "FIRM B", t.Section, t.Navy).fontSize = 12f;
            var firmARows = new Object[4];
            var firmBRows = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                float y = 24f + i * 32f;
                firmARows[i] = Label(matchRosterGroup, "FirmARow" + i, 0f, y, 224f, 28f, "—", t.Label, t.Navy);
                firmBRows[i] = Label(matchRosterGroup, "FirmBRow" + i, 244f, y, 224f, 28f, "—", t.Label, t.Navy);
            }
            matchRosterGroup.gameObject.SetActive(false);

            RectTransform queueStrip = RevealLine(frame, "QueueStrip");
            reveal.Add(queueStrip.GetComponent<CanvasGroup>());

            var queueStatus = Place<UiStatusLine>(UiKitComponents.StatusLine, queueStrip, "QueueStatus", Left, 884f);
            ((RectTransform)queueStatus.transform).sizeDelta = new Vector2(Width, 44f);
            ((RectTransform)queueStatus.transform.Find("Text")).sizeDelta = new Vector2(Width - 22f, 44f);
            queueStatus.gameObject.SetActive(false);

            RectTransform queueGroup = At(queueStrip, "QueueGroup", Left, 936f, Width, 48f);
            var chevrons = new Graphic[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform chevron = At(queueGroup, "Step" + i, i * 14f, 14f, 12f, 16f);
                chevrons[i] = Img(chevron, UiKitArt.Pointer, t.Hair);
                ((Image)chevrons[i]).preserveAspect = true;
            }

            var cancelQueue = Place<UiButton>(UiKitComponents.Secondary, queueGroup, "CancelQueue", 56f, 4f);
            ((RectTransform)cancelQueue.transform).sizeDelta = new Vector2(180f, 40f);
            SetLabel(cancelQueue, "Cancel");

            var startNowLocal = Place<UiButton>(UiKitComponents.Primary, queueGroup, "StartNowLocal", 252f, 4f);
            ((RectTransform)startNowLocal.transform).sizeDelta = new Vector2(220f, 40f);
            SetLabel(startNowLocal, "Start now");
            startNowLocal.gameObject.SetActive(false);
            queueGroup.gameObject.SetActive(false);

            var screen = root.gameObject.AddComponent<PartyLobbyScreen>();
            WireScreen(screen, frame, reveal, findMatch);
            SetValue(screen, "_isDialog", 1f);
            Set(screen, "_caption", caption);
            Set(screen, "_mode", mode);
            Set(screen, "_partyCodeText", partyCode);
            Set(screen, "_copyCode", copyCode);
            Set(screen, "_countText", countText);
            Set(screen, "_findMatch", findMatch);
            Set(screen, "_customMatch", customMatch);
            Set(screen, "_inviteFriends", inviteFriends);
            Set(screen, "_leaveParty", leaveParty);
            Set(screen, "_queueGroup", queueGroup.gameObject);
            Set(screen, "_queueStatus", queueStatus);
            SetArray(screen, "_chevrons", chevrons);
            Set(screen, "_cancelQueue", cancelQueue);
            Set(screen, "_startNowLocal", startNowLocal);
            Set(screen, "_partyRosterGroup", partyRosterGroup.gameObject);
            SetArray(screen, "_partyRowNames", partyRowNames);
            SetArray(screen, "_partyRowTags", partyRowTags);
            Set(screen, "_matchRosterGroup", matchRosterGroup.gameObject);
            SetArray(screen, "_firmARows", firmARows);
            SetArray(screen, "_firmBRows", firmBRows);
            return root.gameObject;
        }
    }
}
