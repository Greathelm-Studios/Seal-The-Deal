using System.Collections.Generic;
using CloseTheDeal.Integration;
using CloseTheDeal.Lobby;
using CloseTheDeal.Player;
using CloseTheDeal.Records;
using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.Combat
{
    /// <summary>Displays host-confirmed hit markers, ammo, slots, reload/draw progress, health, damage direction, and respawn countdown.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatHud : MonoBehaviour
    {
        /// <summary>Plate: the kit's frosted plates. Office: the HUD as part of the building (ID badge, gun counter, termination notice).</summary>
        public enum HudLook : byte { Plate, Office }

        [Tooltip("The UI kit's tokens: every colour, type size and motion timing here comes from them.")]
        [SerializeField] UiTokens _tokens;

        [Tooltip("Which HUD this scene was built with. Plate: health shows only after a hit. Office: health always shows on the ID badge, and dying brings up a termination notice.")]
        [SerializeField] HudLook _look = HudLook.Plate;

        [Header("Hit marker")]
        [Tooltip("The four ticks around the crosshair: outline images, then the cores, in the same order.")]
        [SerializeField] RectTransform[] _tickOutlines = new RectTransform[4];
        [SerializeField] RectTransform[] _ticks = new RectTransform[4];

        [Tooltip("How long a hit marker stays, in seconds. A kill keeps it two and a half times as long.")]
        [Range(0.05f, 0.6f)] [SerializeField] float _hitSeconds = 0.18f;

        [Tooltip("How far the ticks drift outward as they fade, in pixels at 1080p.")]
        [Range(0f, 20f)] [SerializeField] float _hitSpread = 5f;

        [Tooltip("How far from the centre the ticks start, in pixels at 1080p.")]
        [Range(2f, 40f)] [SerializeField] float _hitGap = 9f;

        [Header("Weapon")]
        [Tooltip("The plate holding the ammo and the gun's name; it shakes on a dry fire.")]
        [SerializeField] RectTransform _weaponPlate;
        [SerializeField] TMP_Text _ammoText;
        [SerializeField] TMP_Text _magazineText;
        [SerializeField] TMP_Text _weaponName;
        [SerializeField] TMP_Text _weaponState;
        [Tooltip("The action strip behind the weapon status. It changes colour for reloads and ammo warnings.")]
        [SerializeField] Image _statePlate;
        [Tooltip("The thin bar under the ammo that fills during a reload or a draw.")]
        [SerializeField] RectTransform _progressFill;
        [Tooltip("The two slot rows, slot 1 first: their text and the bar that marks the gun in hand.")]
        [SerializeField] TMP_Text[] _slotTexts = new TMP_Text[2];
        [SerializeField] Image[] _slotBars = new Image[2];

        [Tooltip("At or below this share of a full magazine the count turns to a warning, as a fraction.")]
        [Range(0f, 1f)] [SerializeField] float _lowAmmo = 0.25f;

        [Header("Health")]
        [Tooltip("Health shows only while hurt and for this long after the last hit, in seconds.")]
        [Range(0f, 10f)] [SerializeField] float _healthLinger = 2.5f;
        [SerializeField] CanvasGroup _healthGroup;
        [SerializeField] RectTransform _healthFill;
        [SerializeField] Image _healthFillImage;
        [SerializeField] TMP_Text _healthText;

        [Tooltip("At or below this share of full health the bar turns to a warning, as a fraction.")]
        [Range(0f, 1f)] [SerializeField] float _lowHealth = 0.35f;

        [Header("Damage direction")]
        [Tooltip("The markers that point at whoever hit you. Reused; the oldest makes way for a new hit.")]
        [SerializeField] Image[] _damageMarks = new Image[4];
        [Tooltip("How far from the centre the damage markers sit, in pixels at 1080p.")]
        [Range(40f, 400f)] [SerializeField] float _damageRadius = 150f;
        [Tooltip("How long a damage marker stays, in seconds.")]
        [Range(0.2f, 3f)] [SerializeField] float _damageSeconds = 1.2f;

        [Header("Knocked out")]
        [SerializeField] CanvasGroup _downGroup;
        [SerializeField] TMP_Text _downCount;
        [Tooltip("The card's heading and its line: who and how, then where you come back.")]
        [SerializeField] TMP_Text _downTitle;
        [SerializeField] TMP_Text _downLine;

        [Header("Office look (optional: empty keeps the plate look)")]
        [Tooltip("The player's name on the ID badge.")]
        [SerializeField] TMP_Text _badgeName;
        [SerializeField] TMP_Text _badgeInitial;
        [Tooltip("The amber strip that flashes over the health just lost.")]
        [SerializeField] Image _healthLoss;
        [Tooltip("The gun counter: it steps back while the player is down.")]
        [SerializeField] CanvasGroup _weaponGroup;
        [Tooltip("The notice's heading: 'Notice of termination', or 'Knocked out'.")]
        [SerializeField] TMP_Text _downHeading;
        [Tooltip("The LET GO stamp that lands on the notice. Not shown when knocked out.")]
        [SerializeField] Image _downStamp;
        [Tooltip("The lit panel behind the countdown; hidden while the comeback waits for the rest of the firm.")]
        [SerializeField] GameObject _downCountPanel;

        [Tooltip("The notice's colour band, which wipes across from the left as the notice comes up (pivot on its left edge).")]
        [SerializeField] RectTransform _downWipe;

        [Tooltip("How much the ammo count swells when a round leaves the gun, as a fraction of its size.")]
        [Range(0f, 0.3f)] [SerializeField] float _ammoPunch = 0.12f;

        const string DefaultDownTitle = "YOU HAVE BEEN LET GO";
        const string DefaultDownLine = "BACK ON THIS FLOOR IN";
        const string HeldDownLine = "BACK WHEN YOUR WHOLE FIRM IS DOWN";
        const int HeldCount = -2;
        const string KnockedOutTitle = "KNOCKED OUT";
        const string KnockedOutLine = "RECOVERING IN";
        const string OfficeHeading = "Notice of termination";
        const string OfficeKnockedOutHeading = "Knocked out";
        const string OfficeDownTitle = "Effective immediately.";
        const string OfficeDownLine = "Back on this floor in";
        const string OfficeHeldLine = "Back when your whole firm is down";
        const string OfficeKnockedOutTitle = "Out cold.";
        const string OfficeKnockedOutLine = "Back on your feet in";
        const float LossHold = 0.1f, LossFade = 0.35f;
        const float MaxBeatStep = 1f / 30f;
        const float StampDelay = 0.4f, StampSeconds = 0.14f, StampFrom = 1.35f, StampInk = 0.94f;
        const string EmptySlot0 = "1  —";
        const string EmptySlot1 = "2  —";

        enum HitKind : byte { Hit, Head, Kill }

        struct WeaponLabelCache
        {
            public string Upper;
            public string Slot0;
            public string Slot1;
        }

        static readonly Vector2[] TickUnitDirections =
        {
            new Vector2(-1f, 1f).normalized,
            new Vector2(1f, 1f).normalized,
            new Vector2(-1f, -1f).normalized,
            new Vector2(1f, -1f).normalized
        };

        static readonly Quaternion[] TickRotations =
        {
            Quaternion.Euler(0f, 0f, 135f),
            Quaternion.Euler(0f, 0f, 45f),
            Quaternion.Euler(0f, 0f, -135f),
            Quaternion.Euler(0f, 0f, -45f)
        };

        WeaponHolder _holder;
        Health _health;
        PlayerMotor _bound;
        Image[] _tickImages;
        Image[] _tickOutlineImages;
        CanvasGroup _hitGroup;
        readonly Dictionary<WeaponDefinition, WeaponLabelCache> _weaponLabels = new();

        float _hitAge = float.MaxValue;
        float _hitLife;
        HitKind _hitKind;

        UiSpring _shake;
        UiSpring _punch = new(1f);
        bool _animating;

        float _lastHurtTime = float.MinValue;
        UiTween _healthFade;
        float _shownHealth = -1f;

        readonly Vector3[] _damageSources = new Vector3[4];
        readonly float[] _damageAges = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        int _nextDamage;

        UiTween _downFade;
        int _shownCount = -1;
        bool _showingKnockedOut;
        float _lossAge = float.MaxValue;
        float _stampAge = float.MaxValue;
        float _shownShare = 1f;
        bool _wasDown, _wasLetGo;
        int _boundClient = int.MinValue;
        int _shownAmmo = -1;
        int _shownMagazine = -1;
        bool _empty;

        bool Office => _look == HudLook.Office;
        string DownTitleCopy => Office ? OfficeDownTitle : DefaultDownTitle;
        string DownLineCopy => Office ? OfficeDownLine : DefaultDownLine;
        string HeldLineCopy => Office ? OfficeHeldLine : HeldDownLine;

        void Awake()
        {
            _tickImages = ImagesOf(_ticks);
            _tickOutlineImages = ImagesOf(_tickOutlines);
            EnsureSubCanvas();
            ShowHitMarker(false);
            foreach (Image mark in _damageMarks)
            {
                if (mark != null)
                    mark.enabled = false;
            }

            if (_healthGroup != null)
                _healthGroup.alpha = 0f;
            if (_downGroup != null)
                _downGroup.alpha = 0f;
            _healthFade.Snap(0f);
            _downFade.Snap(0f);
            // Here, not in OnEnable: the HUD is hidden while the menu is open, and a death then still needs its line.
            LocalDeath.Down += OnLocalDeath;
        }

        void EnsureSubCanvas()
        {
            Transform hitRoot = FindHitMarkerRoot();
            if (hitRoot == null)
                return;

            if (hitRoot == transform)
            {
                var holder = new GameObject("HitMarkerCanvas", typeof(RectTransform));
                var rt = (RectTransform)holder.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                for (int i = 0; i < _tickOutlines.Length; i++)
                {
                    if (_tickOutlines[i] != null)
                        _tickOutlines[i].SetParent(rt, true);
                }
                for (int i = 0; i < _ticks.Length; i++)
                {
                    if (_ticks[i] != null)
                        _ticks[i].SetParent(rt, true);
                }
                hitRoot = rt;
            }

            if (!hitRoot.TryGetComponent<Canvas>(out _))
                hitRoot.gameObject.AddComponent<Canvas>();
            if (!hitRoot.TryGetComponent(out _hitGroup))
                _hitGroup = hitRoot.gameObject.AddComponent<CanvasGroup>();

            _hitGroup.blocksRaycasts = false;
            _hitGroup.interactable = false;
        }

        Transform FindHitMarkerRoot()
        {
            for (int i = 0; i < _ticks.Length; i++)
            {
                if (_ticks[i] != null)
                    return _ticks[i].parent;
            }
            for (int i = 0; i < _tickOutlines.Length; i++)
            {
                if (_tickOutlines[i] != null)
                    return _tickOutlines[i].parent;
            }
            return null;
        }

        void OnDestroy()
        {
            LocalDeath.Down -= OnLocalDeath;
        }

        /// <summary>The match records' word on how this player went down: who, how, and where they come back.</summary>
        void OnLocalDeath(DeathReport report)
        {
            if (_downTitle == null || _downLine == null)
                return;

            if (Office)
            {
                string name = MatchRecords.NameOf(report.KillerClientId);
                switch (report.Kind)
                {
                    case KillKind.Killed: _downTitle.text = "Let go by " + name + "."; break;
                    case KillKind.KnockedOut: _downTitle.text = "Shown the window by " + name + "."; break;
                    case KillKind.Fell: _downTitle.text = "Left the building."; break;
                    default: _downTitle.text = OfficeDownTitle; break;
                }

                _downLine.text = Health.RespawnsHeld ? OfficeHeldLine
                    : string.IsNullOrEmpty(report.ComesBackOn) ? OfficeDownLine : "Back on " + report.ComesBackOn + " in";
                return;
            }

            string who = MatchRecords.NameOf(report.KillerClientId).ToUpperInvariant();
            switch (report.Kind)
            {
                case KillKind.Killed: _downTitle.text = "LET GO BY " + who; break;
                case KillKind.KnockedOut: _downTitle.text = "SHOWN THE WINDOW BY " + who; break;
                case KillKind.Fell: _downTitle.text = "LEFT THE BUILDING"; break;
                default: _downTitle.text = DefaultDownTitle; break;
            }

            // The report arrives after the card has said the comeback is held; don't talk over it.
            _downLine.text = Health.RespawnsHeld ? HeldDownLine
                : string.IsNullOrEmpty(report.ComesBackOn) ? DefaultDownLine : "BACK ON " + report.ComesBackOn.ToUpperInvariant() + " IN";
        }

        void OnEnable() => UiGlyphs.Changed += ShowState;

        void OnDisable()
        {
            UiGlyphs.Changed -= ShowState;
            Bind(null);
        }

        void Update()
        {
            if (PlayerMotor.Local != _bound)
                Bind(PlayerMotor.Local);
            if (_holder == null)
                return;

            float dt = Time.unscaledDeltaTime;
            AgeHitMarker(dt);
            AgeDamageMarks(dt);
            ShowProgress();
            ShowHealthFade(dt);
            ShowDown(dt);
            Animate(dt);
        }

        void Bind(PlayerMotor player)
        {
            if (_holder != null)
            {
                _holder.HitConfirmed -= OnHitConfirmed;
                _holder.KillConfirmed -= OnKillConfirmed;
                _holder.AmmoChanged -= OnAmmoChanged;
                _holder.WeaponChanged -= OnWeaponChanged;
                _holder.DryFired -= OnDryFired;
                _holder.ReloadStarted -= OnReloadChanged;
                _holder.ReloadFinished -= OnReloadEnded;
                _holder.ReloadCancelled -= OnReloadEnded;
            }

            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.HealthChanged -= OnHealthChanged;
                _health.Respawned -= OnRespawned;
            }

            _bound = player;
            _holder = player != null ? player.GetComponent<WeaponHolder>() : null;
            _health = player != null ? player.GetComponent<Health>() : null;
            ResetActiveIndicators();
            if (_holder == null || _health == null)
            {
                _holder = null;
                _health = null;
                return;
            }

            _holder.HitConfirmed += OnHitConfirmed;
            _holder.KillConfirmed += OnKillConfirmed;
            _holder.AmmoChanged += OnAmmoChanged;
            _holder.WeaponChanged += OnWeaponChanged;
            _holder.DryFired += OnDryFired;
            _holder.ReloadStarted += OnReloadChanged;
            _holder.ReloadFinished += OnReloadEnded;
            _holder.ReloadCancelled += OnReloadEnded;
            _health.Damaged += OnDamaged;
            _health.HealthChanged += OnHealthChanged;
            _health.Respawned += OnRespawned;

            ShowBadgeName(player.OwnerId);
            // A fresh player: everything as it is now, no leftovers from the last one.
            OnWeaponChanged(_holder.ActiveWeapon, _holder.ActiveSlot);
            OnHealthChanged(_health.Current, _health.Max);
        }

        void ResetActiveIndicators()
        {
            _hitAge = float.MaxValue;
            _hitLife = 0f;
            _hitKind = HitKind.Hit;
            ShowHitMarker(false);

            for (int i = 0; i < _damageAges.Length; i++)
                _damageAges[i] = float.MaxValue;
            for (int i = 0; i < _damageMarks.Length; i++)
            {
                if (_damageMarks[i] != null)
                    _damageMarks[i].enabled = false;
            }
            _nextDamage = 0;

            _lastHurtTime = float.MinValue;
            _shownAmmo = _shownMagazine = -1;
            _shownHealth = -1f;
            _shownCount = -1;
            _lastState = WeaponState.Ready;
            _shownProgress = -1f;
            _healthFade.Snap(0f);
            if (_healthGroup != null)
                _healthGroup.alpha = 0f;
            _downFade.Snap(0f);
            if (_downGroup != null)
                _downGroup.alpha = 0f;
            _lossAge = _stampAge = float.MaxValue;
            _wasDown = _wasLetGo = false;
            _shownShare = 1f;
            if (_healthLoss != null)
                _healthLoss.enabled = false;
            if (_downStamp != null)
                _downStamp.enabled = false;
        }

        void ShowBadgeName(int clientId)
        {
            if (_badgeName == null || clientId == _boundClient)
                return;

            _boundClient = clientId;
            string name = MatchRecords.NameOf(clientId);
            _badgeName.text = name;
            if (_badgeInitial != null)
                _badgeInitial.text = name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : string.Empty;
        }

        void OnHitConfirmed(Vector3 point, float damage, bool killed, bool precision)
        {
            HitKind kind = killed ? HitKind.Kill : precision ? HitKind.Head : HitKind.Hit;
            if (WouldDowngradeKill(kind))
                return;

            _hitKind = kind;
            _hitAge = 0f;
            _hitLife = kind == HitKind.Kill ? _hitSeconds * 2.5f : _hitSeconds;
            if (kind != HitKind.Kill)
                UiSound.Play(precision ? UiSoundEvent.HitMarkerHead : UiSoundEvent.HitMarker);

            Color core = ColourOf(kind);
            float length = HitTickLength(kind);
            Vector2 coreSize = new(length, 2f);
            Vector2 outlineSize = new(length + 2f, 4f);
            for (int i = 0; i < _tickImages.Length; i++)
            {
                if (_tickImages[i] != null)
                    _tickImages[i].color = core;
                if (_ticks[i] != null)
                {
                    _ticks[i].sizeDelta = coreSize;
                    _ticks[i].localRotation = TickRotations[i];
                }
                if (i < _tickOutlines.Length && _tickOutlines[i] != null)
                {
                    _tickOutlines[i].sizeDelta = outlineSize;
                    _tickOutlines[i].localRotation = TickRotations[i];
                }
            }

            ShowHitMarker(true);
            PlaceTicks(0f);
        }

        static float HitTickLength(HitKind kind)
        {
            return kind == HitKind.Kill ? 14f : kind == HitKind.Head ? 11f : 8f;
        }

        /// <summary>A later hit in the same moment never downgrades a kill marker that is still showing.</summary>
        bool WouldDowngradeKill(HitKind kind) => _hitAge < _hitLife && _hitKind == HitKind.Kill && kind != HitKind.Kill;

        Color ColourOf(HitKind kind)
        {
            switch (kind)
            {
                case HitKind.Kill: return _tokens.Electric;
                case HitKind.Head: return _tokens.Cyan;
                default: return _tokens.Paper;
            }
        }

        void OnKillConfirmed(Vector3 point)
        {
            UiSound.Play(UiSoundEvent.KillConfirm);
        }

        void AgeHitMarker(float dt)
        {
            if (_hitAge >= _hitLife)
                return;

            _hitAge += dt;
            if (_hitAge >= _hitLife)
            {
                ShowHitMarker(false);
                return;
            }

            float t = _hitAge / _hitLife;
            PlaceTicks(t);
            if (_hitGroup != null)
                _hitGroup.alpha = 1f - t * t;
        }

        /// <summary>Ticks sit diagonally around the centre and drift outward as they fade; a kill's are longer.</summary>
        void PlaceTicks(float t)
        {
            float length = HitTickLength(_hitKind);
            float drift = UiMotion.Reduced ? 0f : _hitSpread * UiMotion.Bezier(_tokens.EaseOut, t);
            float offset = _hitGap + drift + length * 0.5f;
            for (int i = 0; i < TickUnitDirections.Length && i < _ticks.Length; i++)
            {
                Vector2 pos = TickUnitDirections[i] * offset;
                if (_ticks[i] != null)
                    _ticks[i].anchoredPosition = pos;
                if (i < _tickOutlines.Length && _tickOutlines[i] != null)
                    _tickOutlines[i].anchoredPosition = pos;
            }
        }

        void ShowHitMarker(bool show)
        {
            SetEnabled(_tickImages, show);
            SetEnabled(_tickOutlineImages, show);
            if (_hitGroup != null)
                _hitGroup.alpha = show ? 1f : 0f;
        }

        WeaponLabelCache LabelsFor(WeaponDefinition weapon)
        {
            if (_weaponLabels.TryGetValue(weapon, out WeaponLabelCache cached))
                return cached;

            string upper = weapon.DisplayName.ToUpperInvariant();
            cached = new WeaponLabelCache
            {
                Upper = upper,
                Slot0 = "1  " + upper,
                Slot1 = "2  " + upper
            };
            _weaponLabels[weapon] = cached;
            return cached;
        }

        void OnWeaponChanged(WeaponDefinition weapon, int slot)
        {
            if (_holder == null)
                return;

            _weaponName.text = weapon != null ? LabelsFor(weapon).Upper : "NO WEAPON";
            for (int i = 0; i < WeaponHolder.SlotCount && i < _slotTexts.Length && i < _slotBars.Length; i++)
            {
                WeaponDefinition inSlot = _holder.WeaponInSlot(i);
                bool active = i == _holder.ActiveSlot && inSlot != null;
                if (inSlot != null)
                {
                    WeaponLabelCache labels = LabelsFor(inSlot);
                    _slotTexts[i].text = i == 0 ? labels.Slot0 : labels.Slot1;
                }
                else
                {
                    _slotTexts[i].text = i == 0 ? EmptySlot0 : EmptySlot1;
                }
                Color selectedInk = _statePlate != null ? _tokens.Paper : _tokens.Navy;
                _slotTexts[i].color = active ? selectedInk : inSlot != null ? _tokens.Ink2 : _tokens.Ink3;
                if (_statePlate != null)
                {
                    // The equipped weapon already has its name on the ammo strip.
                    _slotTexts[i].transform.parent.gameObject.SetActive(inSlot != null && !active);
                    _slotBars[i].color = _tokens.Paper;
                    _slotBars[i].enabled = true;
                    _slotTexts[i].color = _tokens.Navy;
                }
                else
                    _slotBars[i].enabled = active;
            }

            _shownAmmo = -1;
            OnAmmoChanged(_holder.AmmoInMagazine, weapon != null ? weapon.MagazineSize : 0);
        }

        void OnAmmoChanged(int inMagazine, int magazineSize)
        {
            if (inMagazine == _shownAmmo && magazineSize == _shownMagazine)
                return;

            // A round leaving the gun punches the count; a refill doesn't.
            bool roundLeft = inMagazine < _shownAmmo && magazineSize == _shownMagazine;
            if (roundLeft && !UiMotion.Reduced)
                Kick(ref _punch, 1f + _ammoPunch);

            _shownAmmo = inMagazine;
            _shownMagazine = magazineSize;
            // The office counter is a two-digit display: 09, not 9.
            if (Office && inMagazine < 10)
                _ammoText.SetText("0{0}", inMagazine);
            else
                _ammoText.SetText("{0}", inMagazine);
            _magazineText.SetText("/ {0}", magazineSize);
            _empty = magazineSize > 0 && inMagazine == 0;
            if (magazineSize == 0 && (_statePlate != null || Office))
            {
                _ammoText.text = "—";
                _magazineText.text = string.Empty;
            }
            if (Office)
                _ammoText.color = _empty || LowAmmo ? _tokens.Amber : _tokens.Navy;
            else
                _ammoText.color = _statePlate != null ? _tokens.Navy : _empty ? _tokens.Amber : LowAmmo ? _tokens.Electric : _tokens.Navy;
            ShowState();
        }

        bool LowAmmo => _shownMagazine > 0 && _shownAmmo <= _shownMagazine * _lowAmmo;

        void OnDryFired()
        {
            if (UiMotion.Reduced)
                return;

            _shake.Velocity += _tokens.ErrorShakeDistance * 40f;
            Wake();
        }

        void OnReloadChanged(float seconds) => ShowState();

        void OnReloadEnded() => ShowState();

        /// <summary>One line under the ammo: what the gun is doing, or what to do about it.</summary>
        void ShowState()
        {
            if (_holder == null)
                return;

            switch (_holder.State)
            {
                case WeaponState.Reloading: _weaponState.text = "RELOADING"; break;
                case WeaponState.Equipping: _weaponState.text = "DRAWING"; break;
                default: _weaponState.text = _empty ? EmptyText() : _holder.ActiveWeapon == null ? string.Empty : LowAmmo ? "LOW AMMO" : Office ? string.Empty : "READY"; break;
            }

            if (Office)
            {
                _weaponState.color = _holder.State != WeaponState.Ready ? _tokens.Electric : _tokens.Amber;
                return;
            }

            if (_statePlate == null)
            {
                _weaponState.color = _empty && _holder.State == WeaponState.Ready ? _tokens.Amber : _tokens.Ink3;
                return;
            }

            bool busy = _holder.State != WeaponState.Ready;
            bool show = _holder.ActiveWeapon != null && (busy || LowAmmo || _empty);
            _statePlate.enabled = show;
            _weaponState.enabled = show;
            _statePlate.color = busy ? _tokens.Cobalt : LowAmmo ? _tokens.Amber : _tokens.HoverTint;
            _weaponState.color = busy ? _tokens.Paper : _tokens.Navy;
        }

        WeaponState _lastState;
        float _shownProgress = -1f;

        static string EmptyText()
        {
            var device = UiGlyphs.Current;
            string binding = device == UiDeviceKind.KeyboardMouse ? WeaponHolder.ReloadKeyboardBinding : WeaponHolder.ReloadPadBinding;
            return "RELOAD · " + UiGlyphs.Name(binding, device).ToUpperInvariant();
        }

        void ShowProgress()
        {
            WeaponState state = _holder.State;
            if (state != _lastState)
            {
                _lastState = state;
                ShowState();
            }

            float progress = state == WeaponState.Ready ? 0f : _holder.StateProgress;
            if (!Mathf.Approximately(progress, _shownProgress))
            {
                _shownProgress = progress;
                _progressFill.localScale = new Vector3(progress, 1f, 1f);
            }
        }

        void OnHealthChanged(float current, float max)
        {
            if (Mathf.Approximately(current, _shownHealth))
                return;

            bool firstShow = _shownHealth < 0f;
            _shownHealth = current;
            float share = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (share < _shownShare && !firstShow)
                FlashLoss(share, _shownShare);
            _shownShare = share;
            _healthFill.localScale = new Vector3(share, 1f, 1f);
            _healthFillImage.color = share <= _lowHealth ? _tokens.Amber : Office ? new Color(0.24f, 0.72f, 0.96f, 0.92f) : _tokens.Cobalt;
            if (_healthText != null)
                _healthText.SetText("{0}", Mathf.CeilToInt(current));
            if (current < max)
                _lastHurtTime = Time.unscaledTime;
        }

        void FlashLoss(float from, float to)
        {
            if (_healthLoss != null)
            {
                RectTransform rect = _healthLoss.rectTransform;
                float width = ((RectTransform)rect.parent).rect.width;
                rect.anchoredPosition = new Vector2(from * width, rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2((to - from) * width, rect.sizeDelta.y);
                _healthLoss.enabled = true;
                _lossAge = 0f;
                Wake();
            }
        }

        void ShowHealthFade(float dt)
        {
            // Never while knocked out or waiting in neutral Reception.
            bool inReception = LobbyRoom.Instance != null && LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress;
            bool hurt = _health.Current < _health.Max;
            bool show = !inReception && (Office
                ? !_health.IsDead && !_health.IsKnockedOut
                : !_health.IsDead && (hurt || Time.unscaledTime - _lastHurtTime < _healthLinger));
            float target = show ? 1f : 0f;
            if (!Mathf.Approximately(_healthFade.To, target))
                _healthFade.Start(_healthGroup.alpha, target, show ? _tokens.PanelIn : _tokens.PanelOut, show ? _tokens.EaseOut : _tokens.EaseIn);

            float alpha = _healthFade.Step(dt);
            if (!Mathf.Approximately(alpha, _healthGroup.alpha))
                _healthGroup.alpha = alpha;
            if (_weaponGroup != null && !Mathf.Approximately(alpha, _weaponGroup.alpha))
                _weaponGroup.alpha = alpha;
        }

        void OnDamaged(Health health, DamageInfo info)
        {
            _lastHurtTime = Time.unscaledTime;
            if (info.AttackerClientId < 0 || info.Direction.sqrMagnitude < 0.0001f)
                return;

            // The attacker's side: back along the shot from where it landed.
            int slot = _nextDamage;
            _nextDamage = (_nextDamage + 1) % _damageMarks.Length;
            _damageSources[slot] = info.Point - info.Direction.normalized * 20f;
            _damageAges[slot] = 0f;
            _damageMarks[slot].enabled = true;
        }

        /// <summary>Each marker keeps pointing at where the hit came from as the player turns, and fades.</summary>
        void AgeDamageMarks(float dt)
        {
            Transform view = PlayerCamera.Instance != null ? PlayerCamera.Instance.transform : null;
            for (int i = 0; i < _damageMarks.Length; i++)
            {
                if (_damageAges[i] >= _damageSeconds)
                    continue;

                _damageAges[i] += dt;
                Image mark = _damageMarks[i];
                if (_damageAges[i] >= _damageSeconds || view == null)
                {
                    mark.enabled = false;
                    continue;
                }

                Vector3 toSource = Vector3.ProjectOnPlane(_damageSources[i] - view.position, Vector3.up);
                Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
                float angle = Vector3.SignedAngle(forward, toSource, Vector3.up);
                float radians = (90f - angle) * Mathf.Deg2Rad;
                var rect = mark.rectTransform;
                rect.anchoredPosition = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * _damageRadius;
                rect.localRotation = Quaternion.Euler(0f, 0f, -angle);

                Color colour = _tokens.Amber;
                colour.a = 1f - _damageAges[i] / _damageSeconds;
                mark.color = colour;
            }
        }

        void ShowDown(float dt)
        {
            bool dead = _health.IsDead;
            bool knockedOut = _health.IsKnockedOut;
            bool down = dead || knockedOut;
            float target = down ? 1f : 0f;
            if (!Mathf.Approximately(_downFade.To, target))
                _downFade.Start(_downGroup.alpha, target, down ? _tokens.PanelIn : _tokens.PanelOut, down ? _tokens.EaseOut : _tokens.EaseIn);

            bool letGo = dead && !knockedOut;
            bool arriving = down && (!_wasDown || letGo != _wasLetGo);
            _wasDown = down;
            _wasLetGo = letGo;
            float downAlpha = _downFade.Step(dt);
            if (!Mathf.Approximately(downAlpha, _downGroup.alpha))
            {
                _downGroup.alpha = downAlpha;
                RaiseNotice(downAlpha);
            }

            if (arriving && Office)
                ArriveNotice(letGo);
            if (!down)
                _stampAge = float.MaxValue;

            if (knockedOut && !_showingKnockedOut)
            {
                _showingKnockedOut = true;
                _shownCount = -1;
                if (_downTitle != null)
                    _downTitle.text = Office ? OfficeKnockedOutTitle : KnockedOutTitle;
                if (_downLine != null)
                    _downLine.text = Office ? OfficeKnockedOutLine : KnockedOutLine;
            }
            else if (!knockedOut && _showingKnockedOut)
            {
                _showingKnockedOut = false;
                _shownCount = -1;
                if (!dead)
                {
                    if (_downTitle != null)
                        _downTitle.text = DownTitleCopy;
                    if (_downLine != null)
                        _downLine.text = DownLineCopy;
                }
            }

            if (!down)
                return;

            if (dead && Health.RespawnsHeld)
            {
                if (_shownCount != HeldCount)
                {
                    _shownCount = HeldCount;
                    _downCount.SetText(string.Empty);
                    if (_downLine != null)
                        _downLine.text = HeldLineCopy;
                    if (_downCountPanel != null)
                        _downCountPanel.SetActive(false);
                }
                return;
            }

            if (_downCountPanel != null && !_downCountPanel.activeSelf)
                _downCountPanel.SetActive(true);

            float remaining = dead ? _health.SecondsUntilRespawn : _health.SecondsUntilRecovery;
            int seconds = Mathf.CeilToInt(remaining);
            if (seconds == _shownCount)
                return;

            _shownCount = seconds;
            _downCount.SetText("{0}", seconds);
            if (dead && seconds > 0)
                UiSound.Play(UiSoundEvent.CountdownTick);
        }

        void OnRespawned(Health health)
        {
            _shownCount = -1;
            if (_downTitle != null)
                _downTitle.text = DownTitleCopy;
            if (_downLine != null)
                _downLine.text = DownLineCopy;
            UiSound.Play(UiSoundEvent.CountdownGo);
            for (int i = 0; i < _damageAges.Length; i++)
                _damageAges[i] = float.MaxValue;
            foreach (Image mark in _damageMarks)
                mark.enabled = false;
        }

        void Kick(ref UiSpring spring, float value)
        {
            spring.Value = value;
            Wake();
        }

        void Wake() => _animating = true;

        void Animate(float dt)
        {
            if (!_animating)
                return;

            bool shaking = _shake.Step(dt, _tokens.ErrorShake);
            bool punching = _punch.Step(dt, _tokens.PressRelease);
            _weaponPlate.anchoredPosition = new Vector2(_weaponPlateRest.x + _shake.Value, _weaponPlateRest.y);
            _ammoText.rectTransform.localScale = Vector3.one * _punch.Value;
            // A hitch must not swallow a short beat (a flash or a stamp lasts a few frames).
            float beat = Mathf.Min(dt, MaxBeatStep);
            bool office = Office && (StepLoss(beat) | StepStamp(beat));
            _animating = shaking || punching || office;
        }

        bool StepLoss(float dt)
        {
            if (_healthLoss == null || _lossAge >= LossHold + LossFade)
                return false;

            _lossAge += dt;
            Color amber = _tokens.Amber;
            amber.a = 1f - UiMotion.Bezier(_tokens.EaseIn, Mathf.Clamp01((_lossAge - LossHold) / LossFade));
            _healthLoss.color = amber;
            bool going = _lossAge < LossHold + LossFade;
            if (!going)
                _healthLoss.enabled = false;
            return going;
        }

        bool StepStamp(float dt)
        {
            if (_downStamp == null || _stampAge >= StampDelay + StampSeconds)
                return false;

            _stampAge += dt;
            float since = _stampAge - StampDelay;
            if (since < 0f)
                return true;

            if (!_downStamp.enabled)
            {
                _downStamp.enabled = true;
                UiSound.Play(UiSoundEvent.Confirm);
            }

            bool reduced = UiMotion.Reduced;
            float t = UiMotion.Bezier(_tokens.EaseOutExpo, Mathf.Clamp01(since / StampSeconds));
            Color ink = Color.white;
            ink.a = reduced ? StampInk * t : StampInk;
            _downStamp.color = ink;
            float scale = reduced ? 1f : Mathf.LerpUnclamped(StampFrom, 1f, t);
            _downStamp.rectTransform.localScale = new Vector3(scale, scale, 1f);
            return _stampAge < StampDelay + StampSeconds;
        }

        void ArriveNotice(bool letGo)
        {
            if (_downHeading != null)
                _downHeading.text = letGo ? OfficeHeading : OfficeKnockedOutHeading;
            if (_downStamp == null)
                return;

            _downStamp.enabled = false;
            _stampAge = letGo ? 0f : float.MaxValue;
            if (letGo)
                Wake();
        }

        void RaiseNotice(float alpha)
        {
            if (!Office || _downWipe == null)
                return;
            float wipe = UiMotion.Reduced ? 1f : alpha;
            _downWipe.localScale = new Vector3(wipe, 1f, 1f);
        }

        Vector2 _weaponPlateRest;

        void Start()
        {
            _weaponPlateRest = _weaponPlate.anchoredPosition;
        }

        static Image[] ImagesOf(RectTransform[] rects)
        {
            var images = new Image[rects.Length];
            for (int i = 0; i < rects.Length; i++)
                images[i] = rects[i] != null ? rects[i].GetComponent<Image>() : null;
            return images;
        }

        static void SetEnabled(Image[] images, bool on)
        {
            foreach (Image image in images)
            {
                if (image != null)
                    image.enabled = on;
            }
        }
    }
}
