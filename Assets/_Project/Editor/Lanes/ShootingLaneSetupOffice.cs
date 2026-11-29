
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
        const float CutBleed = 40f;
        const float BadgeWidth = 380f, BadgeHeight = 110f, BadgeBottom = 40f, PhotoWidth = 110f;
        const float GunWidth = 380f, GunHeight = 160f, GunBottom = 30f;
        // The notice band sits in the lower third, well under the crosshair; the count block sits at its right end.
        const float NoticeCentreFromBottom = 320f, NoticeHeight = 150f, NoticeTilt = 3f, BlockWidth = 520f;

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
            Material lit = OfficeHudArt.LitDigits(tokens);
            so.FindProperty("_look").enumValueIndex = (int)CombatHud.HudLook.Office;
            so.FindProperty("_ammoPunch").floatValue = 0.06f;
            BuildBadge(root, tokens, so);
            BuildGunCounter(root, tokens, lit, so);
            BuildNotice(root, tokens, lit, so);
        }

        static void BuildBadge(RectTransform root, UiTokens tokens, SerializedObject so)
        {
            RectTransform badge = OfficeHudArt.Corner(root, "Badge", Vector2.zero, Vector2.zero, new Vector2(0f, BadgeBottom), new Vector2(BadgeWidth, BadgeHeight));
            CanvasGroup group = OfficeHudArt.Group(badge);
            RectTransform slide = UiKitAssets.Fill(badge, "Slide");
            OfficeHudArt.SlideIn(slide, new Vector2(-480f, 0f), 0f);
            OfficeHudArt.Slant(slide, "Card", -CutBleed, 0f, BadgeWidth + CutBleed, BadgeHeight, tokens.Paper, false, true);
            OfficeHudArt.Slant(slide, "Photo", -CutBleed, 0f, PhotoWidth + CutBleed, BadgeHeight, tokens.Cobalt, false, true);
            UiTypeRole saira = tokens.Title;
            saira.Tracking = 0f;
            TMP_Text initial = OfficeHudArt.OnBaseline(slide, "Initial", 0f, 74f, 80f, 54f, "A", saira, tokens.Paper, HorizontalAlignmentOptions.Center);
            TMP_Text name = OfficeHudArt.OnBaseline(slide, "Name", 120f, 46f, 230f, 22f, "", tokens.Item, tokens.Navy, HorizontalAlignmentOptions.Left, 8f);
            name.fontStyle |= FontStyles.UpperCase;
            name.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text role = OfficeHudArt.OnBaseline(slide, "Role", 120f, 68f, 230f, 13f, "Associate", tokens.Body, tokens.Ink3);
            role.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform track = UiKitAssets.At(slide, "HealthTrack", 120f, 84f, 210f, 10f);
            Solid(track, tokens.Hair);
            var left = new Vector2(0f, 0.5f);
            RectTransform fill = Anchored(track, "Fill", left, left, Vector2.zero, track.sizeDelta);
            Image fillImage = Solid(fill, tokens.Cobalt);
            RectTransform loss = Anchored(track, "Loss", left, left, Vector2.zero, new Vector2(0f, track.sizeDelta.y));
            Image lossImage = Solid(loss, tokens.Amber);
            lossImage.enabled = false;

            so.FindProperty("_healthGroup").objectReferenceValue = group;
            so.FindProperty("_healthFill").objectReferenceValue = fill;
            so.FindProperty("_healthFillImage").objectReferenceValue = fillImage;
            so.FindProperty("_healthText").objectReferenceValue = null;
            so.FindProperty("_badgeName").objectReferenceValue = name;
            so.FindProperty("_badgeInitial").objectReferenceValue = initial;
            so.FindProperty("_healthLoss").objectReferenceValue = lossImage;
        }

        static void BuildGunCounter(RectTransform root, UiTokens tokens, Material lit, SerializedObject so)
        {
            var corner = new Vector2(1f, 0f);
            RectTransform gun = OfficeHudArt.Corner(root, "GunCounter", corner, corner, new Vector2(CutBleed, GunBottom), new Vector2(GunWidth + CutBleed, GunHeight));
            CanvasGroup group = OfficeHudArt.Group(gun);
            RectTransform slide = UiKitAssets.Fill(gun, "Slide");
            OfficeHudArt.SlideIn(slide, new Vector2(480f, 0f), 0f);
            OfficeHudArt.Slant(slide, "Slab", 0f, 0f, GunWidth + CutBleed, GunHeight, tokens.Navy, true, false);
            Color dim = UiTokens.WithAlpha(tokens.Electric, 0.75f);
            TMP_Text name = OfficeHudArt.OnBaseline(slide, "WeaponName", 70f, 40f, 160f, 14f, "PISTOL", tokens.Item, dim, HorizontalAlignmentOptions.Right, 12f);
            name.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text state = OfficeHudArt.OnBaseline(slide, "State", 236f, 40f, 96f, 12f, "", tokens.Item, tokens.Amber, HorizontalAlignmentOptions.Right, 6f);
            state.enableAutoSizing = true;
            state.fontSizeMin = 9f;
            state.fontSizeMax = 12f;
            TMP_Text ammo = OfficeHudArt.Digits(slide, "Ammo", 230f, 132f, 230f, 120f, "12", tokens, lit, HorizontalAlignmentOptions.Right);
            OfficeHudArt.CentrePivot(ammo.rectTransform);
            UiTypeRole saira = tokens.Title;
            saira.Tracking = 0f;
            TMP_Text magazine = OfficeHudArt.OnBaseline(slide, "Magazine", 232f, 128f, 100f, 34f, "/12", saira, tokens.Electric, HorizontalAlignmentOptions.Right);
            if (lit != null)
                magazine.fontSharedMaterial = lit;

            RectTransform track = UiKitAssets.At(slide, "ProgressTrack", 60f, 148f, 272f, 2f);
            Solid(track, Color.clear);
            var left = new Vector2(0f, 0.5f);
            RectTransform fill = Anchored(track, "Fill", left, left, Vector2.zero, track.sizeDelta);
            Solid(fill, tokens.Electric);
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

        static void BuildNotice(RectTransform root, UiTokens tokens, Material lit, SerializedObject so)
        {
            float u = OfficeHudArt.DesignScale;
            RectTransform card = UiKitAssets.Node(root, "DownCard");
            card.anchorMin = Vector2.zero;
            card.anchorMax = new Vector2(1f, 0f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(8f * CutBleed * u, NoticeHeight * u);
            card.anchoredPosition = new Vector2(0f, NoticeCentreFromBottom * u);
            card.localRotation = Quaternion.Euler(0f, 0f, NoticeTilt);
            CanvasGroup group = OfficeHudArt.Group(card);
            group.alpha = 0f;

            RectTransform band = UiKitAssets.Fill(card, "Band");
            band.pivot = new Vector2(0f, 0.5f);
            OfficeHudArt.SlantOn(band, tokens.Navy, false, false);

            RectTransform content = UiKitAssets.Node(card, "Content");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(1920f, NoticeHeight);
            content.localScale = new Vector3(u, u, 1f);
            const float centreX = 800f, columnWidth = 1000f;
            TMP_Text kicker = OfficeHudArt.OnBaseline(content, "Kind", centreX - columnWidth * 0.5f, 36f, columnWidth, 14f, "Human Resources",
                tokens.Item, UiTokens.WithAlpha(tokens.Paper, 0.7f), HorizontalAlignmentOptions.Center, 10f);
            kicker.fontStyle |= FontStyles.UpperCase;
            UiTypeRole headline = tokens.Title;
            headline.Tracking = 4f;
            TMP_Text heading = OfficeHudArt.OnBaseline(content, "Heading", centreX - columnWidth * 0.5f, 90f, columnWidth, 44f, "Notice of termination", headline, tokens.Paper, HorizontalAlignmentOptions.Center);
            heading.fontStyle |= FontStyles.UpperCase;
            TMP_Text reason = OfficeHudArt.OnBaseline(content, "Reason", centreX - columnWidth * 0.5f, 124f, columnWidth, 20f, "Effective immediately.",
                tokens.Body, UiTokens.WithAlpha(tokens.Paper, 0.85f), HorizontalAlignmentOptions.Center);
            reason.overflowMode = TextOverflowModes.Ellipsis;
            Image stamp = OfficeHudArt.PlaceStamp(content, "Stamp", OfficeHudArt.Stamp("LET GO"), 1150f, 128f, 10f, 0.9f);
            stamp.enabled = false;

            // The block hangs off the band's right end, which sits a little past the screen's edge.
            var right = new Vector2(1f, 0.5f);
            RectTransform block = UiKitAssets.Node(card, "CountBlock");
            block.anchorMin = block.anchorMax = block.pivot = right;
            block.anchoredPosition = new Vector2(-(4f * CutBleed - 30f) * u, 0f);
            block.sizeDelta = new Vector2(BlockWidth, NoticeHeight);
            block.localScale = new Vector3(u, u, 1f);
            OfficeHudArt.SlantOn(block, tokens.Black, true, false);
            TMP_Text line = OfficeHudArt.OnBaseline(block, "BackIn", 80f, 40f, BlockWidth - 110f, 14f, "Back on this floor in", tokens.Item, tokens.Electric, HorizontalAlignmentOptions.Left, 8f);
            line.fontStyle |= FontStyles.UpperCase;
            line.enableAutoSizing = true;
            line.fontSizeMin = 11f;
            line.fontSizeMax = 14f;
            TMP_Text count = OfficeHudArt.Digits(block, "Count", 76f, 128f, 200f, 92f, "3", tokens, lit, HorizontalAlignmentOptions.Left);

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
