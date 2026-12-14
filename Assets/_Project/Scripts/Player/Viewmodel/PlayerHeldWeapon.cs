using System.Collections.Generic;
using CloseTheDeal.Combat;
using CloseTheDeal.Customisation;
using CloseTheDeal.Integration;
using CloseTheDeal.Items;
using CloseTheDeal.Lobby;
using UnityEngine;
using UnityEngine.Rendering;

namespace CloseTheDeal.Player
{
    /// <summary>Posed held weapon and arm IK on the player body (local-only, runs before and after <see cref="PlayerRagdoll"/>).</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(HoldOrder)]
    public sealed class PlayerHeldWeapon : MonoBehaviour
    {
        // Runs after PlayerAnimator (100) and before PlayerRagdoll (110); HeldWeaponSettle runs at 115.
        const int HoldOrder = 105;

        static readonly Vector3 MaxSwing = new(0.04f, 0.07f, 0.06f);
        static readonly Vector3 ElbowSide = new(0.45f, -1f, 0f);
        const float MaxTurn = 12f;
        static readonly Vector3 BodyViewElbowSide = new(0.95f, -1f, -0.12f);
        static readonly Vector3 BodyViewSwingMin = new(-0.008f, -0.045f, -0.012f);
        static readonly Vector3 BodyViewSwingMax = new(0.045f, 0.015f, 0.014f);
        const float BodyViewMaxTurn = 10f;
        const float BodyViewCushion = 0.03f;
        const float LeftArmClearX = 0.24f, LeftArmClearY = 0.22f, LeftArmFrontFade = 0.12f;
        const float RemoteCurlDistance = 12f;
        const float RackPulledAt = 0.4f, RackReleasedAt = 0.6f;
        static readonly Vector3 RackPalmContact = new(0.014f, -0.005f, -0.026f);
        public static readonly Vector3 SupportGripCentre = new(0.038f, 0f, -0.033f);
        public const float SupportWristBack = 0.085f;
        const float ReloadPalmLength = 0.07f, ReloadPalmBelow = 0.015f;
        // How much longer the left arm may be drawn to reach its seat on a long gun: in your own view, where arms
        // are routinely lengthened, and on the body others see, where a long arm would show.
        const float SupportStretchView = 1.45f, SupportStretchBody = 1.15f;
        // The body's own left hand is shrunk to this share of its size while a modelled hand stands in for it,
        // and comes back once the reload has taken this much of the hand off the gun. WHY half and not nothing:
        // the cuff's edge is partly skinned to the hand, and at nothing it was dragged into a spiked point; at
        // half the hand is hidden inside the modelled hand's palm and the cuff only narrows a little.
        const float FoldedHandScale = 0.001f, SupportHandLeavesAt = 0.05f;

        /// <summary>Name of a held model's child that is a left hand modelled round the weapon; while it is shown, the body's own left hand is hidden.</summary>
        public const string SupportHandName = "SupportHand";

        /// <summary>Name of a held model's child that is a hand modelled round the weapon; while it is held, the body's own right hand is hidden.</summary>
        public const string HeldHandName = "HeldHand";

        /// <summary>A held model's moving top: a child named "Slide" or ending in "_Slide".</summary>
        public const string SlideName = "Slide";

        /// <summary>A held model's magazine, or its base plate: a child named "Magazine" or ending in "_Magazine".</summary>
        public const string MagazineName = "Magazine";

        struct GunCopy
        {
            public Transform Gun;
            public Transform Muzzle;
            public Transform Slide;
            public Vector3 SlideRest;
            public Transform Magazine;
            public Vector3 MagazineRest;
            public float MagazineUnit;
            public Vector3 MagazineWell;
        }

        PlayerMotor _motor;
        Health _health;
        ItemCarrier _carrier;
        PlayerViewmodel _view;
        ViewmodelProfile _profile;
        ViewmodelArms _source;
        bool _gunHiddenForDown;

        readonly HandGrip _grip = new();
        readonly HandGrip _support = new();
        Vector3 _supportPosition;
        Quaternion _supportRotation;
        bool _hasSupport;
        bool _leftArm;
        Transform _leanPivot;
        Transform _gun;
        Vector3 _gripPosition;
        Quaternion _gripRotation;
        float _pivotHeight;
        Vector3 _restOffset;
        Quaternion _restTurn = Quaternion.identity;
        bool _wasBodyView;
        Vector3 _bodyViewSwing;
        Quaternion _bodyViewSwingTurn = Quaternion.identity;
        int _cachedPoseFrame = -1;
        Vector3 _cachedEye;
        Quaternion _cachedLook;
        Vector3 _cachedGunLocal;
        Quaternion _cachedGunRotation;
        Vector3 _cachedWrist;
        bool _ready;
        WeaponHold _waiting;
        bool _hasWaiting;
        WeaponHold _defaultHold;
        Transform _supportHand;
        Vector3 _leftHandScale = Vector3.one;
        bool _ownLeftHandFolded;
        bool _ownMagazine;
        float _magazineLength;
        float _magazineLean;
        readonly List<SkinnedMeshRenderer> _handMeshes = new();
        readonly List<int> _handMeshSlot = new();
        bool _ownHandHidden;
        readonly Dictionary<Transform, GunCopy> _copies = new();
        Transform _slide;
        Vector3 _slideRest;
        float _slideBack;
        float _rackElapsed = -1f;
        bool _slideLocked;
        float _slideHeld;
        bool _slideMoved;
        GameObject _rackGuide;
        Transform _rackPalm;
        Transform _rackHand;
        bool _rackHandShown;
        bool _rackStartedLocked;
        Vector3 _rackGripPoint;
        Quaternion _rackGripRotation;
        float _rackGripZ;
        float _rackStroke;
        float _rackPalmOffset;
        GunCopy _held;
        bool _magazineMoved;

        /// <summary>The muzzle of the held weapon (child named "Muzzle", or the weapon root if none).</summary>
        public Transform Muzzle { get; private set; }

        /// <summary>Attaches <see cref="PlayerHeldWeapon"/> to the player's visual root at spawn.</summary>
        public static PlayerHeldWeapon Attach(GameObject graphics, PlayerMotor motor, PlayerViewmodel view, ViewmodelProfile profile, ViewmodelArms source)
        {
            var held = graphics.AddComponent<PlayerHeldWeapon>();
            held._motor = motor;
            held._view = view;
            held._profile = profile;
            held._source = source;
            return held;
        }

        // Start runs before PlayerAnimator clears the humanoid avatar on the first frame, while the rig is still in T-pose.
        void Start()
        {
            var avatar = GetComponentInChildren<Animator>();
            Transform seat = _source != null ? _source.GripTarget : null;
            Transform weapon = _source != null ? _source.HeldModel : null;
            if (_motor == null || _view == null || _profile == null || avatar == null || seat == null || weapon == null || !_grip.Bind(avatar))
            {
                Debug.LogWarning("[Viewmodel] The body cannot hold the weapon: the player, the view's tuning, the arms prefab's weapon and grip, or the model's right arm bones are missing.", this);
                enabled = false;
                return;
            }

            _grip.CopyTuning(_source.Grip);

            // The left hand's seat is optional: a prefab without one is simply one-handed.
            Transform supportSeat = _source.SupportTarget;
            _leftArm = _support.Bind(avatar, true);
            if (_leftArm)
            {
                _support.CopyTuning(_source.SupportGrip);
                _leftHandScale = _support.Hand.localScale;
            }

            // The model hangs off the pivot the motor tilts for a lean; its height on the
            // prefab is fixed, a lean only slides it sideways.
            // The pivot is the child of this object that the model is somewhere under; the
            // Animator itself may sit deeper inside the model.
            _leanPivot = avatar.transform;
            while (_leanPivot.parent != null && _leanPivot.parent != transform)
                _leanPivot = _leanPivot.parent;
            _pivotHeight = _leanPivot.localPosition.y;

            FindHandMeshes(transform);
            _health = _motor.GetComponent<Health>();
            _carrier = _motor.GetComponent<ItemCarrier>();
            gameObject.AddComponent<HeldWeaponSettle>().Follow(this);
            _ready = true;

            _defaultHold = supportSeat != null
                ? new WeaponHold(weapon, seat.localPosition, seat.localRotation, supportSeat.localPosition, supportSeat.localRotation, _source.TwoHanded)
                : new WeaponHold(weapon, seat.localPosition, seat.localRotation.eulerAngles);

            // What the arms prefab holds, unless weapon code has already asked for something else.
            Equip(_hasWaiting ? _waiting : _defaultHold);
        }

        /// <summary>Puts the arms prefab's own weapon back in the hands; call <see cref="PlayerViewmodel.Equip(HeldWeapon)"/> with null instead so view and body stay in sync.</summary>
        public void EquipDefault()
        {
            _hasWaiting = false;
            if (_ready)
                Equip(_defaultHold);
        }

        /// <summary>Swaps the weapon on the player's body; call <see cref="PlayerViewmodel.Equip"/> instead so view and body stay in sync.</summary>
        public void Equip(in WeaponHold hold)
        {
            if (hold.Model == null)
                return;

            if (!_ready)
            {
                // Start has not found the arm yet (or could not); it picks this up if it does.
                _waiting = hold;
                _hasWaiting = true;
                return;
            }

            if (_gun != null)
                _gun.gameObject.SetActive(false);

            _gripPosition = hold.GripPosition;
            _gripRotation = hold.GripRotation;
            _hasSupport = _leftArm && hold.HasSupport;
            _supportPosition = hold.SupportPosition;
            _supportRotation = hold.SupportRotation;

            if (!_copies.TryGetValue(hold.Model, out GunCopy copy) || copy.Gun == null)
            {
                _gun = Instantiate(hold.Model, _grip.Hand);
                _gun.name = "HeldWeapon";
                // The bones carry the rig's own scale, so the size is set against the world.
                float boneScale = _grip.Hand.lossyScale.x;
                _gun.localScale = hold.Model.lossyScale / (boneScale > 0f ? boneScale : 1f);
                foreach (Transform part in _gun.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = gameObject.layer;
                Renderer[] renderers = _gun.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].shadowCastingMode = ShadowCastingMode.On;
                Transform muzzle = FindMuzzle(_gun);
                Transform slide = FindPart(_gun, SlideName);
                copy = new GunCopy { Gun = _gun, Muzzle = muzzle, Slide = slide, SlideRest = slide != null ? slide.localPosition : Vector3.zero };
                MeasureMagazine(ref copy);
                _copies[hold.Model] = copy;
            }
            else
            {
                _gun = copy.Gun;
            }
            _gun.gameObject.SetActive(true);
            _gunHiddenForDown = false;
            Muzzle = copy.Muzzle;
            if (_slide != null)
                _slide.localPosition = _slideRest;
            _slide = copy.Slide;
            _slideRest = copy.SlideRest;
            _slideBack = 0f;
            _rackElapsed = -1f;
            _slideLocked = false;
            _slideHeld = 0f;
            _slideMoved = false;
            SeatMagazine();
            _held = copy;
            _ownMagazine = hold.HasMagazine;
            _magazineLength = hold.MagazineLength;
            _magazineLean = hold.MagazineLean;
            ShowOwnHand(_gun.Find(HeldHandName) == null);
            if (_supportHand != null)
                _supportHand.gameObject.SetActive(false);
            _supportHand = _leftArm ? _gun.Find(SupportHandName) : null;
            if (_view.ReloadRackClip != null)
                PrepareReloadRack();

            // A different weapon hangs differently; let the steady sag be found again.
            _restOffset = Vector3.zero;
            _restTurn = Quaternion.identity;
            _bodyViewSwing = Vector3.zero;
            _bodyViewSwingTurn = Quaternion.identity;
        }

        // The body's renderers whose meshes the arms prefab lists; the swap is a mesh reference, nothing is built.
        void FindHandMeshes(Transform model)
        {
            Mesh[] with = _source.WithOwnHand, without = _source.WithoutOwnHand;
            if (with == null || without == null || with.Length != without.Length)
                return;
            foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int slot = System.Array.IndexOf(with, skin.sharedMesh);
                if (slot >= 0 && without[slot] != null)
                {
                    _handMeshes.Add(skin);
                    _handMeshSlot.Add(slot);
                }
            }
        }

        void ShowOwnHand(bool show, bool rackHand = false)
        {
            if (show != _ownHandHidden && rackHand == _rackHandShown)
                return;

            _ownHandHidden = !show;
            _rackHandShown = rackHand;
            if (_rackHand != null && _rackHand.gameObject.activeSelf != rackHand)
                _rackHand.gameObject.SetActive(rackHand);
            Mesh[] meshes = rackHand ? _profile.RackBodyMeshes : show ? _source.WithOwnHand : _source.WithoutOwnHand;
            for (int i = 0; i < _handMeshes.Count; i++)
                _handMeshes[i].sharedMesh = meshes[_handMeshSlot[i]];
        }

        static Transform FindMuzzle(Transform model)
        {
            if (model == null)
                return null;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == "Muzzle")
                    return part;
            }
            return model;
        }

        static Transform FindPart(Transform model, string name)
        {
            string suffix = "_" + name;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == name || part.name.EndsWith(suffix))
                    return part;
            }
            return null;
        }

        /// <summary>Where a new copy's magazine sits and how tall it is, so it can slide out of the grip from its top edge.</summary>
        void MeasureMagazine(ref GunCopy copy)
        {
            Transform magazine = FindPart(copy.Gun, MagazineName);
            copy.Magazine = magazine;
            if (magazine == null)
                return;

            copy.MagazineRest = magazine.localPosition;
            float parentScale = magazine.parent != null ? magazine.parent.lossyScale.y : 1f;
            copy.MagazineUnit = parentScale > 0f ? 1f / parentScale : 1f;

            Vector3 bottom = Vector3.zero;
            if (magazine.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
            {
                Bounds bounds = filter.sharedMesh.bounds;
                bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            copy.MagazineWell = copy.Gun.InverseTransformPoint(magazine.TransformPoint(bottom));
        }

        /// <summary>Snaps the held weapon's slide fully back; it returns over the profile's slide time.</summary>
        public void CycleSlide()
        {
            if (_slide != null)
                _slideBack = 1f;
        }

        /// <summary>Pulls the held weapon's slide back, holds it and lets it slam forward, over the profile's rack time. Ignored while a rack is already playing.</summary>
        public void RackSlide()
        {
            if (_slide != null && _rackElapsed < 0f)
                _rackElapsed = 0f;
        }

        /// <summary>True while the slide is held back on an empty magazine.</summary>
        public bool SlideLocked => _slideLocked;

        /// <summary>Pulls the slide back and keeps it there (an empty gun), or lets a held slide slam forward (it has been reloaded).</summary>
        public void SetSlideLocked(bool locked)
        {
            _slideLocked = locked && _slide != null;
        }

        internal void PrepareReloadRack()
        {
            if (_gun == null || _slide == null)
                return;

            _rackStartedLocked = _slideLocked;
            if (_rackGuide == null)
            {
                // A player build needs an Animator to sample the imported transform clip.
                _rackGuide = new GameObject("Reload rack guide", typeof(Animator));
                _rackPalm = new GameObject("RackPalm").transform;
                _rackPalm.SetParent(_rackGuide.transform, false);
            }
            _rackGuide.transform.SetParent(_gun, false);
            AnimationClip clip = _view.ReloadRackClip;
            clip.SampleAnimation(_rackGuide, PlayerViewmodel.ReloadSlideGripAt * clip.length);
            _rackGripPoint = _gun.InverseTransformPoint(_rackPalm.position);
            _rackGripRotation = Quaternion.Inverse(_gun.rotation) * _rackPalm.rotation;
            _rackGripZ = _slide.parent.InverseTransformPoint(_rackPalm.position).z;
            clip.SampleAnimation(_rackGuide, PlayerViewmodel.ReloadSlideReleaseAt * clip.length);
            _rackStroke = Mathf.Max(0f, _rackGripZ - _slide.parent.InverseTransformPoint(_rackPalm.position).z);
            if (_rackHand == null && _leftArm && _profile.RackHandModel != null
                && _handMeshes.Count > 0 && _profile.RackBodyMeshes?.Length == _source.WithoutOwnHand.Length)
            {
                _rackHand = Instantiate(_profile.RackHandModel, _support.Hand, false);
                float scale = _gun.lossyScale.x / _support.Hand.lossyScale.x;
                _rackHand.localScale = Vector3.one * scale;
                _rackHand.SetLocalPositionAndRotation(_support.KnuckleFrame * Vector3.forward * (SupportWristBack * scale), _support.KnuckleFrame);
                foreach (Transform part in _rackHand.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = gameObject.layer;
                _rackHand.gameObject.SetActive(false);
            }
        }

        internal void RestoreReloadLock() => SetSlideLocked(_rackStartedLocked);

        void AnimateSlide(float dt)
        {
            bool manualRack = _view.ReloadRackBlend > 0f;
            if (_slide == null || (_slideBack <= 0f && _rackElapsed < 0f && !_slideLocked && !_slideMoved && !manualRack))
                return;

            float back = 0f;
            if (_slideLocked || _slideHeld > 0f)
            {
                // Pulled back at the rack's speed and let go at the shot's, eased so it slows into the stop and slams home.
                float seconds = _slideLocked ? _profile.SlideRackSeconds * RackPulledAt : _profile.SlideReturnSeconds;
                _slideHeld = Mathf.MoveTowards(_slideHeld, _slideLocked ? 1f : 0f, dt / Mathf.Max(0.01f, seconds));
                float open = 1f - _slideHeld;
                back = 1f - open * open;
            }

            if (_slideBack > 0f)
            {
                // Back at once on the shot's frame, then an ease-in return so it slams home rather than drifting.
                float home = 1f - _slideBack;
                back = Mathf.Max(back, 1f - home * home);
                _slideBack = Mathf.MoveTowards(_slideBack, 0f, dt / Mathf.Max(0.01f, _profile.SlideReturnSeconds));
            }

            if (_rackElapsed >= 0f)
            {
                float t = _rackElapsed / Mathf.Max(0.01f, _profile.SlideRackSeconds);
                _rackElapsed = t < 1f ? _rackElapsed + dt : -1f;
                back = Mathf.Max(back, RackTravel(t));
            }

            float distance = back * _profile.SlideTravel;
            if (manualRack)
                distance = Mathf.Max(distance, HandDrawnSlideTravel(distance));

            _slideMoved = distance > 0f;
            _slide.localPosition = _slideRest + Vector3.back * distance;
        }

        float HandDrawnSlideTravel(float currentTravel)
        {
            float progress = _view.ReloadProgress;
            AnimationClip clip = _view.ReloadRackClip;
            clip.SampleAnimation(_rackGuide, progress * clip.length);
            if (progress < PlayerViewmodel.ReloadSlideGripAt)
            {
                _rackPalmOffset = currentTravel;
                return currentTravel;
            }

            if (progress < PlayerViewmodel.ReloadSlideReleaseAt)
            {
                float palmZ = _slide.parent.InverseTransformPoint(_rackPalm.position).z;
                float pull = Mathf.Clamp(_rackGripZ - palmZ, 0f, _rackStroke);
                // An already open slide meets the hand earlier but reaches the same rear stop.
                float remaining = 1f - Mathf.InverseLerp(0f, _rackStroke, pull);
                _rackPalmOffset = _rackStartedLocked ? _profile.SlideTravel * remaining : 0f;
                return (_rackPalmOffset + pull) * _view.ReloadFade;
            }

            _rackPalmOffset = 0f;
            float home = Mathf.Clamp01(_view.SecondsSinceSlideRelease / _profile.SlideReturnSeconds);
            return _rackStroke * (1f - home * home) * _view.ReloadFade;
        }

        /// <summary>A hand's rack: eased back, held, then let go so it slams home.</summary>
        static float RackTravel(float t)
        {
            if (t >= 1f)
                return 0f;
            if (t < RackPulledAt)
            {
                float left = 1f - t / RackPulledAt;
                return 1f - left * left;
            }
            if (t < RackReleasedAt)
                return 1f;
            float gone = (t - RackReleasedAt) / (1f - RackReleasedAt);
            return 1f - gone * gone;
        }

        /// <summary>The reload's magazine: it slides out of the grip from its top edge, drops away, and a new one comes up and in.</summary>
        void AnimateMagazine()
        {
            Transform magazine = _held.Magazine;
            if (magazine == null)
                return;

            float outBy = _view.ReloadMagazineOut;
            float away = _view.ReloadMagazineAway;
            float drop = _view.ReloadMagazineDrop;
            bool shown = _view.ReloadMagazineShown;
            bool moved = outBy > 0f || away > 0f || drop > 0f || !shown;
            if (!moved && !_magazineMoved)
                return;

            _magazineMoved = moved;
            if (magazine.gameObject.activeSelf != shown)
                magazine.gameObject.SetActive(shown);

            float length = _ownMagazine ? _magazineLength : _profile.ReloadMagazineLength;
            float along = (outBy * length + away) * _held.MagazineUnit;
            magazine.localPosition = _held.MagazineRest - MagazineAxis() * along;
            if (drop > 0f)
                magazine.position += Vector3.down * drop;
        }

        /// <summary>The line the magazine slides along, in the gun's own space, pointing up into the grip: the grip leans, so it is not straight up.</summary>
        Vector3 MagazineAxis()
        {
            float lean = (_ownMagazine ? _magazineLean : _profile.ReloadMagazineLean) * Mathf.Deg2Rad;
            return new Vector3(0f, Mathf.Cos(lean), Mathf.Sin(lean));
        }

        void SeatMagazine()
        {
            if (_held.Magazine != null)
            {
                _held.Magazine.localPosition = _held.MagazineRest;
                _held.Magazine.gameObject.SetActive(true);
            }
            _magazineMoved = false;
        }

        void LateUpdate()
        {
            if (!_ready)
                return;

            if (_view.IsReloading && _health != null && _health.IsIncapacitated)
                _view.CancelReload();
            if (!_gunHiddenForDown)
                ShowOwnHand(!_ownHandHidden, _ownHandHidden && _rackHand != null && _view.ReloadRackClip != null);
            AnimateSlide(Time.deltaTime);
            Hold(false);
        }

        bool IsHolstered()
        {
            if (_motor != null && LobbyRoom.Instance != null && LobbyRoom.Instance.Contains(_motor.transform.position))
                return true;
            if (PlayerMotor.Local == _motor && FittingRoom.Instance != null && FittingRoom.Instance.IsOpen)
                return true;
            return _carrier != null && _carrier.Held != null;
        }

        internal void Hold(bool afterRagdoll)
        {
            if (!_ready)
                return;

            bool down = _health != null && _health.IsIncapacitated;
            bool hidden = down || IsHolstered();
            if (hidden != _gunHiddenForDown)
            {
                _gunHiddenForDown = hidden;
                if (_gun != null)
                    _gun.gameObject.SetActive(!hidden);
                if (hidden)
                {
                    ShowSupportHand(false);
                    ShowOwnHand(true);
                    _grip.Relax();
                    if (_leftArm)
                        _support.Relax();
                }
                else
                {
                    ShowOwnHand(_gun == null || _gun.Find(HeldHandName) == null);
                }
            }
            if (hidden)
                return;

            PlayerCamera bodyEye = PlayerMotor.Local == _motor ? PlayerCamera.Instance : null;
            bool inBodyView = bodyEye != null;
            if (inBodyView != _wasBodyView)
            {
                _wasBodyView = inBodyView;
                _restOffset = Vector3.zero;
                _restTurn = Quaternion.identity;
                _bodyViewSwing = Vector3.zero;
                _bodyViewSwingTurn = Quaternion.identity;
                _cachedPoseFrame = -1;
            }

            // Keep body-view mantling guided so climbing drops the gun cleanly instead of waving across the lens.
            MoveState state = _motor.State;
            if (state != MoveState.Grounded && state != MoveState.Airborne && (!inBodyView || state != MoveState.Mantling))
                return;

            Vector3 eye;
            Quaternion look;
            Vector3 gunLocal;
            Quaternion gunRotation;
            Vector3 wrist;
            if (afterRagdoll && _cachedPoseFrame == Time.frameCount)
            {
                eye = _cachedEye;
                look = _cachedLook;
                gunLocal = _cachedGunLocal;
                gunRotation = _cachedGunRotation;
                wrist = _cachedWrist;
            }
            else
            {
                gunLocal = _view.RestPosition;
                if (inBodyView)
                {
                    eye = bodyEye.transform.position;
                    look = bodyEye.transform.rotation;
                    gunLocal += _profile.BodyViewGunShift + _view.BodyViewMotionOffset;
                    gunRotation = look * _view.BodyViewMotionRotation;
                    Vector3 gunPosition = eye + look * gunLocal;
                    wrist = gunPosition + gunRotation * _gripPosition;
                }
                else
                {
                    Vector3 up = _leanPivot.up;
                    eye = _leanPivot.position + up * (_motor.EyeHeight - _pivotHeight);
                    Vector3 aim = _motor.AimDirection;
                    if (Vector3.Cross(aim, up).sqrMagnitude < 1e-6f)
                        aim = transform.forward;
                    look = Quaternion.LookRotation(aim, up);
                    gunRotation = look * _view.RestTurn;
                    if (_view.ReloadPose > 0f)
                    {
                        gunLocal += _view.ReloadOffset;
                        gunRotation *= _view.ReloadRotation;
                    }
                    Vector3 gunPosition = eye + look * gunLocal;
                    wrist = gunPosition + gunRotation * _gripPosition + look * (Vector3.forward * _profile.BodyGunForward);
                }

                if (!afterRagdoll)
                {
                    _cachedEye = eye;
                    _cachedLook = look;
                    _cachedGunLocal = gunLocal;
                    _cachedGunRotation = gunRotation;
                    _cachedWrist = wrist;
                    _cachedPoseFrame = Time.frameCount;
                }
            }

            if (afterRagdoll)
            {
                // Where the ragdoll left the hand and the gun, measured from the aimed pose.
                // The weapon rode the ragdoll's arm as a child of the hand, so its turn now is
                // where that arm carried the muzzle.
                Vector3 offset = Quaternion.Inverse(look) * (_grip.Hand.position - wrist);
                Quaternion turn = Quaternion.Inverse(gunRotation) * _gun.rotation;

                // Followed slowly: what stays put (the sag) collects here, what moves does not.
                float follow = 1f - Mathf.Exp(-Time.deltaTime / _profile.BodySwingSettleSeconds);
                _restOffset = Vector3.Lerp(_restOffset, offset, follow);
                _restTurn = Quaternion.Slerp(_restTurn, turn, follow);

                if (inBodyView)
                {
                    float swing = _profile.BodyViewArmSwing;
                    Vector3 rawPos = (offset - _restOffset) * swing;
                    Vector3 targetSwing = new Vector3(
                        SoftClamp(rawPos.x, BodyViewSwingMin.x, BodyViewSwingMax.x),
                        SoftClamp(rawPos.y, BodyViewSwingMin.y, BodyViewSwingMax.y),
                        SoftClamp(rawPos.z, BodyViewSwingMin.z, BodyViewSwingMax.z));

                    (Quaternion.Inverse(_restTurn) * turn).ToAngleAxis(out float thrown, out Vector3 about);
                    if (thrown > 180f)
                        thrown -= 360f;
                    Quaternion targetSwingTurn = !float.IsNaN(about.x) && !float.IsInfinity(about.x)
                        ? Quaternion.AngleAxis(SoftClamp(thrown * swing, -BodyViewMaxTurn, BodyViewMaxTurn), about)
                        : Quaternion.identity;

                    float smooth = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(_profile.BodyViewSwingSmooth, 0.001f));
                    _bodyViewSwing = Vector3.Lerp(_bodyViewSwing, targetSwing, smooth);
                    _bodyViewSwingTurn = Quaternion.Slerp(_bodyViewSwingTurn, targetSwingTurn, smooth);

                    gunLocal += _bodyViewSwing;
                    // A reload brings the gun up toward the middle on purpose, so the keep-out lets go for it.
                    float reloadPose = _view.ReloadPose;
                    gunLocal.x = SoftFloor(gunLocal.x, _profile.BodyViewKeepOutRight * (1f - _view.TwoHandBlend) * (1f - reloadPose), BodyViewCushion);
                    gunLocal.y = Mathf.Lerp(SoftCeiling(gunLocal.y, -_profile.BodyViewKeepOutDown, BodyViewCushion), gunLocal.y, reloadPose);
                    // A gun whose own hold sits closer than the limit (a rifle at the shoulder) is let in as far as that hold.
                    float nearest = Mathf.Min(_profile.BodyViewMinForward, _view.RestPosition.z + _profile.BodyViewGunShift.z - BodyViewCushion);
                    gunLocal.z = SoftFloor(gunLocal.z, nearest, BodyViewCushion);

                    gunRotation *= _bodyViewSwingTurn;
                    Vector3 gunPosition = eye + look * gunLocal;
                    wrist = gunPosition + gunRotation * _gripPosition;
                }
                else
                {
                    float swing = _profile.BodyArmSwing;
                    Vector3 thrownBy = (offset - _restOffset) * swing;
                    thrownBy.x = Mathf.Clamp(thrownBy.x, -MaxSwing.x, MaxSwing.x);
                    thrownBy.y = Mathf.Clamp(thrownBy.y, -MaxSwing.y, MaxSwing.y);
                    thrownBy.z = Mathf.Clamp(thrownBy.z, -MaxSwing.z, MaxSwing.z);
                    wrist += look * thrownBy;
                    (Quaternion.Inverse(_restTurn) * turn).ToAngleAxis(out float thrown, out Vector3 about);
                    // ToAngleAxis gives 0 to 360; past 180 it is the short way round the other side.
                    if (thrown > 180f)
                        thrown -= 360f;
                    if (!float.IsNaN(about.x) && !float.IsInfinity(about.x))
                        gunRotation *= Quaternion.AngleAxis(Mathf.Clamp(thrown * swing, -MaxTurn, MaxTurn), about);
                }
            }

            bool curlFingers = false;
            if (afterRagdoll)
            {
                if (inBodyView)
                {
                    curlFingers = true;
                }
                else
                {
                    PlayerCamera cam = PlayerCamera.Instance;
                    curlFingers = cam == null || (transform.position - cam.transform.position).sqrMagnitude <= RemoteCurlDistance * RemoteCurlDistance;
                }
            }

            Vector3 elbowHint = inBodyView ? BodyViewElbowSide : ElbowSide;
            float reloadHand = _leftArm && _held.Magazine != null ? _view.ReloadHand : 0f;
            if (!inBodyView && reloadHand > 0f && _view.ReloadRackBlend > 0f && _slide != null)
            {
                Vector3 grip = wrist + gunRotation * (_rackGripPoint * _gun.lossyScale.x - _gripPosition);
                Vector3 supportWrist = grip + gunRotation * _rackGripRotation * RackWristOffset();
                wrist += _support.ReachCorrection(supportWrist, SupportStretchBody) * (_view.ReloadRackBlend * reloadHand);
            }
            Quaternion gripTurn = gunRotation * _gripRotation;
            Vector3 gripElbow = look * elbowHint;
            if (_view.ReloadRackBlend > 0f)
                gripElbow = Vector3.Lerp(gripElbow, gripTurn * Vector3.back, _view.ReloadRackBlend * _view.ReloadPose);
            _grip.Reach(wrist, gripTurn, gripElbow, curlFingers);

            // Seat the weapon on the actual hand transform so it never floats if steep pitch exceeds arm reach.
            _gun.SetPositionAndRotation(_grip.Hand.position - gunRotation * _gripPosition, gunRotation);

            // After the gun is placed: the thrown magazine falls toward the floor, not along wherever the hand bone was.
            AnimateMagazine();

            bool onSupport = _hasSupport && _view.TwoHanded;
            if (onSupport)
            {
                Vector3 leftElbow = look * new Vector3(-elbowHint.x, elbowHint.y, elbowHint.z);
                _support.Reach(_gun.position + gunRotation * _supportPosition, gunRotation * _supportRotation, leftElbow, curlFingers,
                    inBodyView ? SupportStretchView : SupportStretchBody);
            }
            else
            {
                _support.Relax();
                if (inBodyView && afterRagdoll && _leftArm)
                    KeepLeftArmClear(eye, look);
            }

            ShowSupportHand(onSupport && reloadHand < SupportHandLeavesAt);
            // The arm keeps the reach it had on the gun, or it would snap short the moment the hand lets go.
            if (reloadHand > 0f)
                ReachForMagazine(reloadHand, gunRotation, look * new Vector3(-elbowHint.x, elbowHint.y, elbowHint.z),
                    onSupport || _view.ReloadRackBlend > 0f ? (inBodyView ? SupportStretchView : SupportStretchBody) : 1f);
        }

        /// <summary>
        /// A model with a left hand modelled round it shows that hand while the left hand is on the gun, and the
        /// body's own left hand (a mitten that cannot wrap a handguard) is folded away into its wrist. When the
        /// hand leaves the gun, for a reload, the body's own hand comes back and the modelled one goes.
        /// </summary>
        void ShowSupportHand(bool show)
        {
            if (_supportHand == null)
            {
                if (_ownLeftHandFolded)
                    FoldOwnLeftHand(false);
                return;
            }

            if (_supportHand.gameObject.activeSelf != show)
                _supportHand.gameObject.SetActive(show);
            // Every pass: the ragdoll puts each bone's size back every frame.
            if (show || _ownLeftHandFolded)
                FoldOwnLeftHand(show);
        }

        void FoldOwnLeftHand(bool fold)
        {
            if (_support.Hand == null)
                return;

            _support.Hand.localScale = fold ? _leftHandScale * FoldedHandScale : _leftHandScale;
            _ownLeftHandFolded = fold;
        }

        /// <summary>Brings the left hand, palm up, under the grip to push the new magazine home.</summary>
        void ReachForMagazine(float weight, Quaternion gunRotation, Vector3 elbow, float maxStretch)
        {
            Vector3 up = gunRotation * MagazineAxis();
            Vector3 palm = _gun.TransformPoint(_held.MagazineWell) - up * (_view.ReloadHandBelow + ReloadPalmBelow);

            // The palm faces the bottom of the grip and the fingers carry on the line of the arm, so the hand
            // comes in from its own shoulder whichever way the gun is turned.
            Vector3 fingers = Vector3.ProjectOnPlane(palm - _support.UpperArm.position, up);
            if (fingers.sqrMagnitude < 1e-6f)
                fingers = gunRotation * Vector3.right;
            fingers.Normalize();
            Vector3 wrist = palm - fingers * ReloadPalmLength;

            Quaternion palmUp = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, up));
            float rack = _view.ReloadRackBlend;
            if (rack > 0f && _slide != null)
            {
                Vector3 back = _slide.parent.TransformVector(Vector3.back * _rackPalmOffset);
                Quaternion palmDown = _rackPalm.rotation;
                wrist = Vector3.Lerp(wrist, _rackPalm.position + back + palmDown * RackWristOffset(), rack);
                palmUp = Quaternion.Slerp(palmUp, palmDown, rack);
            }

            Quaternion before = _support.Hand.rotation;
            _support.Reach(Vector3.Lerp(_support.Hand.position, wrist, weight), palmUp, elbow, false, maxStretch);
            _support.Hand.rotation = Quaternion.Slerp(before, _support.Hand.rotation, weight);
        }

        Vector3 RackWristOffset() => _rackHandShown
            ? -(RackPalmContact + Vector3.forward * SupportWristBack) * _gun.lossyScale.x
            : Vector3.back * ReloadPalmLength;

        void KeepLeftArmClear(Vector3 eye, Quaternion look)
        {
            Vector3 leftLocal = Quaternion.Inverse(look) * (_support.Hand.position - eye);
            if (leftLocal.z <= 0f || leftLocal.x <= -LeftArmClearX || leftLocal.y <= -LeftArmClearY)
                return;

            float front = Mathf.SmoothStep(0f, LeftArmFrontFade, leftLocal.z);
            float pushLeft = leftLocal.x - (-LeftArmClearX);
            float pushDown = leftLocal.y - (-LeftArmClearY);
            Vector3 deflected = leftLocal;
            if (pushLeft < pushDown)
                deflected.x = Mathf.Lerp(leftLocal.x, -LeftArmClearX, front);
            else
                deflected.y = Mathf.Lerp(leftLocal.y, -LeftArmClearY, front);

            Vector3 leftElbow = look * new Vector3(-BodyViewElbowSide.x, BodyViewElbowSide.y, BodyViewElbowSide.z);
            _support.ReachArm(eye + look * deflected, leftElbow);
        }

        static float SoftClamp(float value, float min, float max)
        {
            if (value < 0f && min < 0f)
                return min * (float)System.Math.Tanh(value / min);
            if (value > 0f && max > 0f)
                return max * (float)System.Math.Tanh(value / max);
            return value;
        }

        static float SoftFloor(float value, float floor, float margin)
        {
            float above = value - floor;
            if (above >= margin)
                return value;
            return floor + margin * Mathf.Exp((above - margin) / margin);
        }

        static float SoftCeiling(float value, float ceiling, float margin)
        {
            return -SoftFloor(-value, -ceiling, margin);
        }
    }
}
