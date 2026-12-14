
using System.Collections;
using System.Reflection;
using CloseTheDeal.Combat;
using CloseTheDeal.Editor.UI;
using CloseTheDeal.FloorRace;
using CloseTheDeal.MatchMode;
using CloseTheDeal.Records;
using CloseTheDeal.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.Editor.Lanes
{
    /// <summary>The combat HUD's office look, drawn in direction C "graphic cuts": a slanted ID badge with health, the gun's
    /// slab with huge lit numerals, and a tilted band for the termination notice. Opt-in per scene (the floor race).</summary>
    public static partial class ShootingLaneSetup
    {
        const float BadgeWidth = 268f, BadgeHeight = 66f, BadgeBottom = 24f;
        const float GunWidth = 212f, GunHeight = 80f, GunBottom = 24f;
        const float NoticeCentreFromBottom = 280f, NoticeHeight = 112f, BlockWidth = 420f;

        /// <summary>The badge's "Associate, firm" line: the floor race fills it, since combat knows nothing of firms.</summary>
        internal const string BadgeRolePath = "Badge/Slide/Role";

        /// <summary>Adds the shooting pieces with the office HUD (the floor race). Other scenes keep the plate HUD from AddToOpenScene().</summary>
        public static void AddToOpenSceneWithOfficeHud()
        {
            EnsureAssets();
            EnsureSceneObjects(ReloadAssets());
            EnsureCombatHud(HudLookChoice.Office);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        enum HudLookChoice { Plate, Office }

        static void BuildOfficeHud(RectTransform root, UiTokens tokens, SerializedObject so)
        {
            OfficeHudArt.EnsureAeroArt(tokens);
            so.FindProperty("_look").enumValueIndex = (int)CombatHud.HudLook.Office;
            so.FindProperty("_ammoPunch").floatValue = 0.06f;
            BuildBadge(root, tokens, so);
            BuildGunCounter(root, tokens, so);
            BuildNotice(root, tokens, so);
        }

        static void BuildBadge(RectTransform root, UiTokens tokens, SerializedObject so)
        {
            RectTransform badge = OfficeHudArt.Corner(root, "Badge", Vector2.zero, Vector2.zero, new Vector2(28f, BadgeBottom), new Vector2(BadgeWidth, BadgeHeight));
            CanvasGroup group = OfficeHudArt.Group(badge);
            RectTransform slide = UiKitAssets.Fill(badge, "Slide");
            OfficeHudArt.SlideIn(slide, new Vector2(-240f, 0f), 0f);
            OfficeHudArt.AeroGlassOn(slide, tokens, large: false);

            RectTransform avatar = OfficeHudArt.AeroOrb(slide, "Avatar", 12f, 15f, 36f, 36f, OfficeHudArt.BlueprintCobalt, tokens);
            UiTypeRole saira = tokens.Title;
            saira.Tracking = 0f;
            TMP_Text initial = OfficeHudArt.OnBaseline(avatar, "Initial", 0f, 26f, 36f, 20f, "A", saira, Color.white, HorizontalAlignmentOptions.Center);

            TMP_Text name = OfficeHudArt.OnBaseline(slide, "Name", 58f, 23f, 194f, 14f, "", tokens.Item, tokens.Navy, HorizontalAlignmentOptions.Left, 0.4f);
            name.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text role = OfficeHudArt.OnBaseline(slide, "Role", 58f, 37f, 194f, 11.5f, "Associate", tokens.Body, tokens.Ink2);
            role.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform track = UiKitAssets.At(slide, "HealthTrack", 58f, 47f, 194f, 6f);
            UiKitAssets.Img(track, UiKitArt.White, new Color(0.14f, 0.22f, 0.36f, 0.14f));
            var left = new Vector2(0f, 0.5f);
            RectTransform fill = Anchored(track, "Fill", left, left, Vector2.zero, track.sizeDelta);
            Image fillImage = UiKitAssets.Img(fill, UiKitArt.White, OfficeHudArt.BlueprintCobalt);
            RectTransform loss = Anchored(track, "Loss", left, left, Vector2.zero, new Vector2(0f, track.sizeDelta.y));
            Image lossImage = UiKitAssets.Img(loss, UiKitArt.White, tokens.Amber);
            lossImage.enabled = false;

            so.FindProperty("_healthGroup").objectReferenceValue = group;
            so.FindProperty("_healthFill").objectReferenceValue = fill;
            so.FindProperty("_healthFillImage").objectReferenceValue = fillImage;
            so.FindProperty("_healthText").objectReferenceValue = null;
            so.FindProperty("_badgeName").objectReferenceValue = name;
            so.FindProperty("_badgeInitial").objectReferenceValue = initial;
            so.FindProperty("_healthLoss").objectReferenceValue = lossImage;
        }

        static void BuildGunCounter(RectTransform root, UiTokens tokens, SerializedObject so)
        {
            var corner = new Vector2(1f, 0f);
            RectTransform gun = OfficeHudArt.Corner(root, "GunCounter", corner, corner, new Vector2(-28f, GunBottom), new Vector2(GunWidth, GunHeight));
            CanvasGroup group = OfficeHudArt.Group(gun);
            RectTransform slide = UiKitAssets.Fill(gun, "Slide");
            OfficeHudArt.SlideIn(slide, new Vector2(240f, 0f), 0f);
            OfficeHudArt.AeroGlassOn(slide, tokens, large: false);

            TMP_Text name = OfficeHudArt.OnBaseline(slide, "WeaponName", 18f, 19f, 104f, 10f, "PISTOL", tokens.Caption, tokens.Ink2, HorizontalAlignmentOptions.Left, 8f);
            name.fontStyle |= FontStyles.UpperCase;
            name.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text state = OfficeHudArt.OnBaseline(slide, "State", 122f, 19f, 72f, 10f, "", tokens.Caption, tokens.Amber, HorizontalAlignmentOptions.Right, 2f);
            state.fontStyle |= FontStyles.UpperCase;
            state.enableAutoSizing = true;
            state.fontSizeMin = 8.5f;
            state.fontSizeMax = 10f;

            UiTypeRole num = tokens.Title;
            num.Tracking = 0f;
            TMP_Text ammo = OfficeHudArt.OnBaseline(slide, "Ammo", 14f, 62f, 124f, 54f, "12", num, tokens.Navy, HorizontalAlignmentOptions.Right);
            OfficeHudArt.CentrePivot(ammo.rectTransform);
            TMP_Text magazine = OfficeHudArt.OnBaseline(slide, "Magazine", 140f, 60f, 54f, 20f, "/12", num, OfficeHudArt.BlueprintCobalt, HorizontalAlignmentOptions.Right);

            RectTransform track = UiKitAssets.At(slide, "ProgressTrack", 18f, 70f, 176f, 3f);
            Solid(track, Color.clear);
            var left = new Vector2(0f, 0.5f);
            RectTransform fill = Anchored(track, "Fill", left, left, Vector2.zero, track.sizeDelta);
            UiKitAssets.Img(fill, UiKitArt.White, OfficeHudArt.BlueprintCobalt);
            fill.localScale = new Vector3(0f, 1f, 1f);

            so.FindProperty("_weaponPlate").objectReferenceValue = gun;
            so.FindProperty("_ammoText").objectReferenceValue = ammo;
            so.FindProperty("_magazineText").objectReferenceValue = magazine;
            so.FindProperty("_weaponName").objectReferenceValue = name;
            so.FindProperty("_weaponState").objectReferenceValue = state;
            so.FindProperty("_statePlate").objectReferenceValue = null;
            so.FindProperty("_progressFill").objectReferenceValue = fill;
            SetObjects(so, "_slotTexts", new Object[0]);
            SetObjects(so, "_slotBars", new Object[0]);
            so.FindProperty("_weaponGroup").objectReferenceValue = group;
        }

        static void BuildNotice(RectTransform root, UiTokens tokens, SerializedObject so)
        {
            float u = OfficeHudArt.DesignScale;
            RectTransform card = UiKitAssets.Node(root, "DownCard");
            card.anchorMin = Vector2.zero;
            card.anchorMax = new Vector2(1f, 0f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(0f, NoticeHeight * u);
            card.anchoredPosition = new Vector2(0f, NoticeCentreFromBottom * u);
            card.localRotation = Quaternion.identity;
            CanvasGroup group = OfficeHudArt.Group(card);
            group.alpha = 0f;

            RectTransform band = UiKitAssets.Fill(card, "Band");
            band.pivot = new Vector2(0f, 0.5f);
            OfficeHudArt.AeroGlassOn(band, tokens, large: true, alpha: 0.96f);

            RectTransform topHair = UiKitAssets.Node(band, "TopHair");
            topHair.anchorMin = new Vector2(0f, 1f);
            topHair.anchorMax = new Vector2(1f, 1f);
            topHair.pivot = new Vector2(0.5f, 1f);
            topHair.sizeDelta = new Vector2(0f, 2.5f);
            UiKitAssets.Img(topHair, null, new Color(0.78f, 0.16f, 0.22f, 1f));

            RectTransform content = UiKitAssets.Node(card, "Content");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(1920f, NoticeHeight);
            content.localScale = new Vector3(u, u, 1f);
            const float centreX = 760f, columnWidth = 960f;
            TMP_Text kicker = OfficeHudArt.OnBaseline(content, "Kind", centreX - columnWidth * 0.5f, 26f, columnWidth, 10.5f, "HUMAN RESOURCES",
                tokens.Caption, tokens.Cobalt, HorizontalAlignmentOptions.Center, 8f);
            kicker.fontStyle |= FontStyles.UpperCase;
            UiTypeRole headline = tokens.Title;
            headline.Tracking = 3f;
            TMP_Text heading = OfficeHudArt.OnBaseline(content, "Heading", centreX - columnWidth * 0.5f, 66f, columnWidth, 36f, "Notice of termination", headline, tokens.Navy, HorizontalAlignmentOptions.Center);
            heading.fontStyle |= FontStyles.UpperCase;
            TMP_Text reason = OfficeHudArt.OnBaseline(content, "Reason", centreX - columnWidth * 0.5f, 94f, columnWidth, 17f, "Effective immediately.",
                tokens.Body, tokens.Ink2, HorizontalAlignmentOptions.Center);
            reason.overflowMode = TextOverflowModes.Ellipsis;
            Image stamp = OfficeHudArt.PlaceStamp(content, "Stamp", OfficeHudArt.Stamp("LET GO"), 1120f, 90f, 8f, 0.8f);
            stamp.enabled = false;

            var right = new Vector2(1f, 0.5f);
            RectTransform block = UiKitAssets.Node(card, "CountBlock");
            block.anchorMin = block.anchorMax = block.pivot = right;
            block.anchoredPosition = Vector2.zero;
            block.sizeDelta = new Vector2(BlockWidth, NoticeHeight);
            block.localScale = new Vector3(u, u, 1f);
            UiKitAssets.Img(block, UiKitArt.White, OfficeHudArt.BlueprintCobalt);
            TMP_Text line = OfficeHudArt.OnBaseline(block, "BackIn", 36f, 28f, BlockWidth - 60f, 10.5f, "BACK ON THIS FLOOR IN", tokens.Caption, Color.white, HorizontalAlignmentOptions.Left, 6f);
            line.fontStyle |= FontStyles.UpperCase;
            line.enableAutoSizing = true;
            line.fontSizeMin = 9f;
            line.fontSizeMax = 10.5f;
            UiTypeRole countRole = tokens.Title;
            countRole.Tracking = 0f;
            TMP_Text count = OfficeHudArt.OnBaseline(block, "Count", 36f, 96f, 160f, 70f, "3", countRole, Color.white, HorizontalAlignmentOptions.Left);

            so.FindProperty("_downGroup").objectReferenceValue = group;
            so.FindProperty("_downWipe").objectReferenceValue = band;
            so.FindProperty("_downCount").objectReferenceValue = count;
            so.FindProperty("_downTitle").objectReferenceValue = reason;
            so.FindProperty("_downLine").objectReferenceValue = line;
            so.FindProperty("_downHeading").objectReferenceValue = heading;
            so.FindProperty("_downStamp").objectReferenceValue = stamp;
            so.FindProperty("_downCountPanel").objectReferenceValue = count.gameObject;
        }

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);

        static IEnumerator OfficeBrief(FloorRaceMemo memo)
        {
            var raceHud = Object.FindAnyObjectByType<FloorRaceHud>(FindObjectsInactive.Include);
            var screen = Field<CanvasGroup>(raceHud, "_transitionGroup");
            StartClip("clip_office_brief");
            yield return Until(() => memo.Showing, 20f, "the floor's brief memo");
            Check("the brief waits for the floor-change screen to fade", screen.alpha <= 0f, $"screen alpha {screen.alpha:0.00} when the memo dropped in");
            yield return Seconds(0.7f);
            HudShot("02_memo_brief");
            yield return Until(() => !memo.Showing, 6f, "the brief to lift away");
            StopClip();
        }

        static IEnumerator OfficeHudStates(Subject s, CombatHud hud, FloorRaceMemo memo, MatchDirector match)
        {
            var loss = Field<Image>(hud, "_healthLoss");
            var wipe = Field<RectTransform>(hud, "_downWipe");
            var badgeName = Field<TMP_Text>(hud, "_badgeName");
            var stamp = Field<Image>(hud, "_downStamp");
            var backIn = Field<TMP_Text>(hud, "_downLine");
            var countPanel = Field<GameObject>(hud, "_downCountPanel");
            Vector3 chest = s.Me.transform.position + Vector3.up * 1.2f;

            StartClip("clip_office_hud");
            BriefcaseStatus loose = CaseStatus(match);
            SetCase(match, Carried(loose, FirmMember.Local));
            yield return Until(() => memo.Showing, 3f, "the briefcase-secured memo");
            yield return Seconds(0.7f);
            HudShot("03_pickup");

            string expected = MatchRecords.NameOf(s.Me.OwnerId);
            Check("the badge name comes from the match records", badgeName.text == expected, $"badge '{badgeName.text}', records '{expected}'");

            s.Health.ApplyHit(38f, chest, -s.Me.transform.right, 1, Vector3.zero, Vector3.zero, 0f);
            yield return Seconds(0.08f);
            Check("a hit flashes the health lost in amber", loss.enabled && loss.color.a > 0.5f, $"flash shown {loss.enabled}, ink {loss.color.a:0.00}");
            yield return Seconds(0.07f);
            HudShot("04_hurt");
            yield return Seconds(1.5f);
            HudShot("05_hurt_settled");
            StopClip();

            s.Health.KnockOut(Vector3.zero, 3f);
            yield return Seconds(0.7f);
            HudShot("06_knocked_out");
            Check("knocked out shows no stamp", !stamp.enabled, $"stamp shown {stamp.enabled}");
            yield return Until(() => !s.Health.IsKnockedOut, 10f, "recovery from the knockout");
            yield return Seconds(0.6f);

            // A memo up when the player is let go: the notice takes it away.
            SetCase(match, loose);
            yield return Frames(3);
            SetCase(match, Carried(loose, FirmMember.Local));
            yield return Until(() => memo.Showing, 3f, "a second briefcase memo");
            StartClip("clip_office_let_go");
            s.Health.ApplyDamage(999f, chest, Vector3.back, 1);
            yield return Frames(3);
            Check("the termination notice takes the memo away", !memo.Showing, $"memo showing {memo.Showing}");
            yield return Seconds(0.8f);
            HudShot("07_let_go_held");
            Check("a held comeback says so", backIn.text == "Back when your whole firm is down" && !countPanel.activeSelf,
                $"line '{backIn.text}', count panel {countPanel.activeSelf}");
            GameObject prompt = Field<GameObject>(Object.FindAnyObjectByType<MatchHud>(FindObjectsInactive.Include), "_prompt");
            Check("no pickup prompt while let go", !prompt.activeInHierarchy, $"prompt showing {prompt.activeInHierarchy}");
            Check("let go lands the stamp", stamp.enabled && Mathf.Approximately(stamp.rectTransform.localScale.x, 1f), $"stamp {stamp.enabled}, scale {stamp.rectTransform.localScale.x:0.00}");
            yield return Until(() => !s.Health.IsDead, 15f, "the firm's comeback");
            StopClip();
            yield return Seconds(1f);
            HudShot("08_back");

            Health.RespawnsHeld = false;
            s.Health.ApplyDamage(999f, chest, Vector3.back, 1);
            yield return Seconds(0.8f);
            HudShot("07b_let_go_count");
            Check("a timed comeback shows the count panel", countPanel.activeSelf, $"line '{backIn.text}'");
            yield return Until(() => !s.Health.IsDead, 15f, "respawn");
            Health.RespawnsHeld = true;
            yield return Seconds(1f);

            bool wasReduced = UiSettings.ReducedMotion;
            UiSettings.ReducedMotion = true;
            s.Health.ApplyHit(30f, chest, -s.Me.transform.right, 1, Vector3.zero, Vector3.zero, 0f);
            yield return Seconds(0.08f);
            s.Health.ApplyDamage(999f, chest, Vector3.back, 1);
            yield return Frames(2);
            Check("reduced motion: the notice band fades instead of wiping", Mathf.Approximately(wipe.localScale.x, 1f), $"band at {wipe.localScale.x:0.00} of its width");
            yield return Seconds(0.45f);
            Check("reduced motion: the stamp fades in instead of slamming", stamp.enabled && Mathf.Approximately(stamp.rectTransform.localScale.x, 1f) && stamp.color.a < 0.93f,
                $"scale {stamp.rectTransform.localScale.x:0.00}, ink {stamp.color.a:0.00}");
            HudShot("09_reduced_stamp");
            UiSettings.ReducedMotion = wasReduced;
            yield return Until(() => !s.Health.IsDead, 15f, "the last comeback");
        }

        // FishNet's code generation can rename SyncVar fields, so the briefcase's is found by its type.
        static object CaseVar(MatchDirector match)
        {
            var names = new System.Text.StringBuilder();
            for (System.Type type = match.GetType(); type != null; type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(Hidden | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    System.Type t = field.FieldType;
                    if (t.IsGenericType && t.GetGenericArguments()[0] == typeof(BriefcaseStatus) && t.GetProperty("Value") != null)
                        return field.GetValue(match);
                    if (type == typeof(MatchDirector))
                        names.Append(field.Name).Append(':').Append(t.Name).Append(' ');
                }
            }

            throw new System.MissingFieldException("MatchDirector has no briefcase SyncVar. Fields: " + names);
        }

        static BriefcaseStatus CaseStatus(MatchDirector match)
        {
            object syncVar = CaseVar(match);
            return (BriefcaseStatus)syncVar.GetType().GetProperty("Value").GetValue(syncVar);
        }

        static void SetCase(MatchDirector match, BriefcaseStatus status)
        {
            object syncVar = CaseVar(match);
            syncVar.GetType().GetProperty("Value").SetValue(syncVar, status);
        }

        static BriefcaseStatus Carried(BriefcaseStatus status, FirmMember member)
        {
            status.State = BriefcaseState.Carried;
            status.CarrierId = member.ObjectId;
            status.CarrierFirm = (byte)member.Firm;
            status.LastCarrierFirm = (byte)member.Firm;
            return status;
        }

        static byte[] RenderWithHud(Camera camera, int width, int height)
        {
            Canvas canvas = Object.FindAnyObjectByType<CombatHud>(FindObjectsInactive.Include)?.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null || camera == null)
                return Render(camera, width, height, true);

            RenderMode mode = canvas.renderMode;
            Camera previous = canvas.worldCamera;
            float plane = canvas.planeDistance;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
            byte[] jpg = Render(camera, width, height, true);
            canvas.renderMode = mode;
            canvas.worldCamera = previous;
            canvas.planeDistance = plane;
            return jpg;
        }
    }
}
