using System;
using System.Collections.Generic;
using CloseTheDeal.Core;
using CloseTheDeal.MatchMode;
using CloseTheDeal.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace CloseTheDeal.Combat
{
    /// <summary>One hit as every machine hears about it. Shove is the throw the host gave the body, zero for none.</summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly int AttackerClientId;
        public readonly Vector3 Shove;
        public readonly bool Fatal;

        public DamageInfo(float amount, Vector3 point, Vector3 direction, int attackerClientId, Vector3 shove, bool fatal)
        {
            Amount = amount;
            Point = point;
            Direction = direction;
            AttackerClientId = attackerClientId;
            Shove = shove;
            Fatal = fatal;
        }
    }

    /// <summary>One knockout event as every machine hears about it.</summary>
    public readonly struct KnockoutInfo
    {
        public readonly Vector3 Point;
        public readonly Vector3 Shove;
        public readonly float Duration;

        public KnockoutInfo(Vector3 point, Vector3 shove, float duration)
        {
            Point = point;
            Shove = shove;
            Duration = duration;
        }
    }

    /// <summary>Host-authoritative health, death/respawn timer, knockout stun, position rewind history, and local hit flash/flinch visuals.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class Health : NetworkBehaviour, IDamageable
    {
        [Header("Health")]
        [Tooltip("Hit points at full health. The pistol takes 34 a shot by default, so 100 is three pistol hits.")]
        [Min(1f)] [SerializeField] float _maxHealth = 100f;

        [Tooltip("How long a dead player waits before coming back on the floor they died on, in seconds. The GDD says 5.")]
        [Min(0f)] [SerializeField] float _respawnSeconds = 5f;

        [Tooltip("How fast the body is thrown when something other than a gun kills it (a fall trigger, a script), in metres per second.")]
        [Min(0f)] [SerializeField] float _defaultKillShove = 6f;

        [Header("Regeneration")]
        [Tooltip("How long after the last hit before health starts coming back, in seconds. Any new hit restarts the wait. Higher = a wounded player stays weak for longer.")]
        [Min(0f)] [SerializeField] float _regenDelaySeconds = 5f;

        [Tooltip("How much health comes back each second once the wait is over, up to full. 0 = no regeneration. At 10, a player on 1 health is full again about 10 seconds later.")]
        [Min(0f)] [SerializeField] float _regenPerSecond = 10f;

        [Header("Knocked out")]
        [Tooltip("How long a knocked-out player stays ragdolled and stunned before getting back up, in seconds. Higher = longer stun.")]
        [Min(0.1f)] [SerializeField] float _defaultKnockoutSeconds = 2f;

        [Tooltip("A non-fatal shove or blast at least this fast knocks the player out, in metres per second. 0 = shoves never knock players out automatically.")]
        [Min(0f)] [SerializeField] float _knockoutShoveSpeed = 8f;

        [Header("Hit reaction")]
        [Tooltip("The colour the body flashes when hit.")]
        [SerializeField] Color _flashColour = new(1f, 0.25f, 0.2f, 1f);

        [Tooltip("How long the hit flash lasts, in seconds. Long enough to read from across the street, short enough that an automatic burst still flickers.")]
        [Range(0.02f, 0.5f)] [SerializeField] float _flashSeconds = 0.12f;

        [Tooltip("The part of the body that falls flat while dead and stands back up on respawn. Leave empty and a dead body only stops moving.")]
        [SerializeField] Transform _tipPivot;

        [Tooltip("How long the body takes to fall over or stand back up, in seconds.")]
        [Range(0.05f, 1f)] [SerializeField] float _tipSeconds = 0.25f;

        [Tooltip("How far the body rocks away from a hit, in degrees per point of damage. Uses the same part as falling over; 0 = no flinch.")]
        [Range(0f, 2f)] [SerializeField] float _flinchPerDamage = 0.35f;

        [Tooltip("The most one hit can rock the body, in degrees.")]
        [Range(0f, 45f)] [SerializeField] float _maxFlinch = 20f;

        [Tooltip("How long the body takes to stand straight again after a flinch, in seconds.")]
        [Range(0.05f, 1f)] [SerializeField] float _flinchSeconds = 0.3f;

        /// <summary>This body took a hit. Raised on the host and on every client.</summary>
        public event Action<Health, DamageInfo> Damaged;

        /// <summary>This body died. The info's Shove is the ragdoll impulse. Raised on the host and on every client.</summary>
        public event Action<Health, DamageInfo> Died;

        /// <summary>This body is back. Raised on the host and on every client.</summary>
        public event Action<Health> Respawned;

        /// <summary>This body was knocked out and stunned. Raised on the host and on every client.</summary>
        public event Action<Health, KnockoutInfo> KnockedOut;

        /// <summary>This body recovered from being knocked out. Raised on the host and on every client.</summary>
        public event Action<Health> Recovered;

        /// <summary>Health moved, with current and maximum. For a health bar; raised wherever the synced value lands.</summary>
        public event Action<float, float> HealthChanged;

        /// <summary>The same events, for anything that listens to every body at once (kill feed, the secretary).</summary>
        public static event Action<Health, DamageInfo> AnyDamaged;
        public static event Action<Health, DamageInfo> AnyDied;
        public static event Action<Health> AnyRespawned;
        public static event Action<Health, KnockoutInfo> AnyKnockedOut;
        public static event Action<Health> AnyRecovered;

        const int HistoryLength = 64;
        const int SafeGroundEveryTicks = 15;
        const float RespawnControlLossSeconds = 0.1f;
        const float HeldKnockSeconds = 1f;
        const float KillLift = 0.35f;
        static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");

        /// <summary>Every body that exists on this machine. Shots are tested against these, never against their colliders.</summary>
        public static readonly List<Health> All = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            RespawnsHeld = false;
        }

        /// <summary>Every machine. While true a dead body stays down until the host calls ServerRespawnAt: a game mode decides when players come back.</summary>
        public static bool RespawnsHeld;

        readonly SyncVar<float> _health = new(new SyncTypeSettings(0f));
        readonly SyncVar<int> _lastAttacker = new(-1, new SyncTypeSettings(0f));
        readonly SyncVar<bool> _dead = new(new SyncTypeSettings(0f));
        readonly SyncVar<bool> _knockedOut = new(new SyncTypeSettings(0f));

        readonly Vector3[] _history = new Vector3[HistoryLength];
        readonly uint[] _historyTicks = new uint[HistoryLength];

        CapsuleCollider _capsule;
        float _capsuleRadius;
        float _capsuleHeight;
        Vector3 _capsuleCenter;
        Rigidbody _rigidbody;
        PlayerMotor _motor;
        PlayerRagdoll _ragdoll;
        Renderer[] _renderers;
        MaterialPropertyBlock _block;
        Color[] _savedColours;
        bool[] _hadBlock;
        bool _flashShown;

        uint _respawnTick;
        uint _recoverTick;
        uint _regenFromTick;
        float _regenOwed;
        Vector3 _safePosition;
        bool _hasRespawnOverride;
        Vector3 _respawnOverride;
        float _flashLeft;
        float _respawnAt;
        float _recoverAt;
        uint _aliveFromTick;
        float _tip;
        Quaternion _tipRest;
        DecayingImpulse _flinch;
        Vector3 _flinchAxis = Vector3.right;
        float _flinchAngle;
        static readonly AnimationCurve FlinchCurve = DecayingImpulse.DefaultCurve(0.1f);

        public float Current => _health.Value;

        /// <summary>How long a death lasts before the respawn, in seconds.</summary>
        public float RespawnSeconds => _respawnSeconds;

        /// <summary>Seconds until this body comes back, counted on this machine from the moment it heard the death; 0 when alive, and 0 for a death that happened before this machine joined.</summary>
        public float SecondsUntilRespawn => IsDead && !RespawnsHeld ? Mathf.Max(0f, _respawnAt - Time.time) : 0f;

        /// <summary>Seconds until this body recovers from being knocked out; 0 when not knocked out.</summary>
        public float SecondsUntilRecovery => IsKnockedOut ? Mathf.Max(0f, _recoverAt - Time.time) : 0f;

        /// <summary>Default duration of a knockout stun, in seconds.</summary>
        public float DefaultKnockoutSeconds => _defaultKnockoutSeconds;

        /// <summary>Minimum non-fatal shove speed that automatically knocks this body out, in metres per second. 0 disables automatic shove knockouts.</summary>
        public float KnockoutShoveSpeed => _knockoutShoveSpeed;

        public float Max => _maxHealth;
        public bool IsDead => _dead.Value;
        public bool IsKnockedOut => _knockedOut.Value && !_dead.Value;
        public bool IsIncapacitated => _dead.Value || _knockedOut.Value;

        /// <summary>Client id of whoever hit this body last, or -1 for the world or nobody yet.</summary>
        public int LastAttackerClientId => _lastAttacker.Value;

        bool HasActiveRagdoll => _ragdoll != null && _ragdoll.Running;

        void Awake()
        {
            _capsule = GetComponent<CapsuleCollider>();
            _capsuleRadius = _capsule.radius;
            _capsuleHeight = _capsule.height;
            _capsuleCenter = _capsule.center;
            _rigidbody = GetComponent<Rigidbody>();
            _motor = GetComponent<PlayerMotor>();
            _ragdoll = GetComponentInChildren<PlayerRagdoll>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _savedColours = new Color[_renderers.Length];
            _hadBlock = new bool[_renderers.Length];
            _block = new MaterialPropertyBlock();
            if (_tipPivot != null)
                _tipRest = _tipPivot.localRotation;

            _health.OnChange += OnHealthChanged;
        }

        void OnDestroy()
        {
            _health.OnChange -= OnHealthChanged;
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            All.Add(this);
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            All.Remove(this);
            _flashLeft = 0f;
            ApplyFlash(false);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _health.Value = _maxHealth;
            _dead.Value = false;
            _knockedOut.Value = false;
            _recoverTick = 0;
            _lastAttacker.Value = -1;
            _safePosition = transform.position;
            _hasRespawnOverride = false;
            _aliveFromTick = TimeManager.Tick;
            Array.Clear(_historyTicks, 0, HistoryLength);
            TimeManager.OnPostTick += HostPostTick;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            TimeManager.OnPostTick -= HostPostTick;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            // A late joiner sees a body that is already down as down, without the fall.
            _tip = IsDead && !HasActiveRagdoll ? 1f : 0f;
            ApplyTip();
        }

        /// <summary>Host only. Plain damage with no shove unless it kills.</summary>
        public void ApplyDamage(float amount, Vector3 point, Vector3 direction, int attackerClientId)
        {
            Vector3 killShove = Knockback.ShoveVelocity(direction, _defaultKillShove, KillLift);
            ApplyHit(amount, point, direction, attackerClientId, Vector3.zero, killShove, 0f);
        }

        /// <summary>True when attacker and victim are distinct players belonging to the same firm.</summary>
        public static bool IsFriendlyFire(int attackerClientId, GameObject victim)
        {
            if (attackerClientId < 0 || victim == null)
                return false;

            FirmMember target = victim.GetComponent<FirmMember>();
            if (target == null || target.OwnerId == attackerClientId)
                return false;

            IReadOnlyList<FirmMember> members = FirmMember.All;
            for (int i = 0; i < members.Count; i++)
            {
                FirmMember attacker = members[i];
                if (attacker != null && attacker.OwnerId == attackerClientId)
                    return attacker.Firm == target.Firm;
            }

            return false;
        }

        /// <summary>
        /// Host only. Damage plus the throw that goes with it: shove if the body survives,
        /// killShove if this is the hit that kills it. Returns false when nothing happened
        /// (not the host, or already dead).
        /// </summary>
        public bool ApplyHit(float amount, Vector3 point, Vector3 direction, int attackerClientId, Vector3 shove, Vector3 killShove, float controlLossSeconds)
        {
            if (!IsServerStarted || _dead.Value || IsFriendlyFire(attackerClientId, gameObject))
                return false;

            float left = Mathf.Max(0f, _health.Value - Mathf.Max(0f, amount));
            bool fatal = left <= 0f;
            _health.Value = left;
            _lastAttacker.Value = attackerClientId;
            DelayRegen();

            var info = new DamageInfo(amount, point, direction, attackerClientId, fatal ? killShove : shove, fatal);
            if (fatal)
            {
                Die(info);
                return true;
            }

            if (_knockoutShoveSpeed > 0f && shove.sqrMagnitude >= _knockoutShoveSpeed * _knockoutShoveSpeed)
                KnockOut(shove, Mathf.Max(_defaultKnockoutSeconds, controlLossSeconds), point);
            else if (_motor != null && shove != Vector3.zero)
                _motor.ApplyKnockback(shove, controlLossSeconds);

            RaiseDamaged(info);
            sbyte packedAttacker = (sbyte)(attackerClientId < 0 ? -1 : Math.Min(attackerClientId, (int)sbyte.MaxValue));
            RpcDamaged(amount, point, ShotResolver.PackDirection(direction), packedAttacker);
            return true;
        }

        /// <summary>Host only. Knocks this player out: ragdolls and stuns them until the duration passes, then they get back up.</summary>
        public bool KnockOut(Vector3 shove, float durationSeconds = -1f, Vector3? hitPoint = null)
        {
            if (!IsServerStarted || _dead.Value)
                return false;

            float duration = durationSeconds > 0f ? durationSeconds : _defaultKnockoutSeconds;
            uint now = TimeManager.Tick;
            uint targetTick = now + TimeManager.TimeToTicks(duration);
            if (_knockedOut.Value)
                _recoverTick = Math.Max(_recoverTick, targetTick);
            else
            {
                _knockedOut.Value = true;
                _recoverTick = targetTick;
            }

            float remaining = (float)TimeManager.TicksToTime(_recoverTick - now);
            if (_motor != null)
                _motor.ApplyKnockback(shove, remaining + RespawnControlLossSeconds);

            Vector3 point = hitPoint ?? (transform.position + Vector3.up * 0.9f);
            var info = new KnockoutInfo(point, shove, remaining);
            RaiseKnockedOut(info);
            RpcKnockedOut(point, shove, remaining);
            return true;
        }

        /// <summary>Host only. Back to full health, if alive. For healing pickups, checkpoints and tests.</summary>
        public void Restore()
        {
            if (IsServerStarted && !_dead.Value)
                _health.Value = _maxHealth;
        }

        /// <summary>Host only. Where this body comes back next time it dies, instead of the last safe ground. One use.</summary>
        public void OverrideNextRespawn(Vector3 position)
        {
            if (!IsServerStarted)
                return;

            _hasRespawnOverride = true;
            _respawnOverride = position;
        }

        /// <summary>Host only. Brings a dead body back at this position now. Returns false when it is alive.</summary>
        public bool ServerRespawnAt(Vector3 position)
        {
            if (!IsServerStarted || !_dead.Value)
                return false;

            _hasRespawnOverride = true;
            _respawnOverride = position;
            Respawn();
            return true;
        }

        void Die(DamageInfo info)
        {
            _knockedOut.Value = false;
            _recoverTick = 0;
            _dead.Value = true;
            _respawnTick = TimeManager.Tick + TimeManager.TimeToTicks(_respawnSeconds);

            // Knocked for the whole wait: the body flies with the kill and its owner can't steer it.
            if (_motor != null)
                _motor.ApplyKnockback(info.Shove, _respawnSeconds + RespawnControlLossSeconds);

            RaiseDamaged(info);
            RaiseDied(info);
            RpcDied(info.Amount, info.Point, info.Direction, info.AttackerClientId, info.Shove);
        }

        void Respawn()
        {
            Vector3 position = _hasRespawnOverride ? _respawnOverride : _safePosition;
            _hasRespawnOverride = false;

            if (_motor != null && IsServerStarted)
            {
                _motor.NotifyServerTeleport(position);
            }
            else if (_rigidbody != null)
            {
                _rigidbody.position = position;
                _rigidbody.linearVelocity = Vector3.zero;
                transform.position = position;
            }

            _health.Value = _maxHealth;
            _dead.Value = false;
            _knockedOut.Value = false;
            _recoverTick = 0;
            // Positions from before now belong to the corpse; a rewound shot must not find the new body there.
            _aliveFromTick = TimeManager.Tick;
            if (_motor != null)
                _motor.ApplyKnockback(Vector3.zero, RespawnControlLossSeconds);

            RaiseRespawned();
            RpcRespawned();
        }

        void Recover()
        {
            _knockedOut.Value = false;
            _recoverTick = 0;
            RaiseRecovered();
            RpcRecovered();
        }

        /// <summary>Host, once per tick after physics: position history for lag allowance, the respawn countdown, the last safe ground.</summary>
        void HostPostTick()
        {
            uint tick = TimeManager.Tick;
            int slot = (int)(tick % HistoryLength);
            _history[slot] = transform.position;
            _historyTicks[slot] = tick;

            if (_dead.Value)
            {
                DeadTick(tick);
                return;
            }

            if (_knockedOut.Value)
            {
                KnockedOutTick(tick);
                return;
            }

            if (_motor != null && tick % SafeGroundEveryTicks == 0 && _motor.State == MoveState.Grounded)
                _safePosition = transform.position;

            RegenTick(tick);
        }

        void DelayRegen()
        {
            _regenFromTick = TimeManager.Tick + TimeManager.TimeToTicks(_regenDelaySeconds);
            _regenOwed = 0f;
        }

        void RegenTick(uint tick)
        {
            float current = _health.Value;
            if (_regenPerSecond <= 0f || current >= _maxHealth || tick < _regenFromTick)
                return;

            // Whole points only, so a healing player costs the network about ten updates a second rather than one every tick.
            _regenOwed += _regenPerSecond * (float)TimeManager.TickDelta;
            if (_regenOwed < 1f)
                return;

            float whole = Mathf.Floor(_regenOwed);
            _regenOwed -= whole;
            _health.Value = Mathf.Min(_maxHealth, current + whole);
        }

        void DeadTick(uint tick)
        {
            if (!RespawnsHeld && tick >= _respawnTick)
            {
                Respawn();
                return;
            }

            // A blast on the body restarts the motor's own short control loss; a dead player still must not steer.
            if (_motor != null && _motor.State != MoveState.Knocked)
                _motor.ApplyKnockback(Vector3.zero, tick < _respawnTick ? (float)TimeManager.TicksToTime(_respawnTick - tick) : HeldKnockSeconds);
        }

        void KnockedOutTick(uint tick)
        {
            if (tick >= _recoverTick)
            {
                Recover();
                return;
            }

            if (_motor != null && _motor.State != MoveState.Knocked)
                _motor.ApplyKnockback(Vector3.zero, (float)TimeManager.TicksToTime(_recoverTick - tick));
        }

        /// <summary>Host only. Where this body's feet were on a past tick; now, if that tick is no longer remembered.</summary>
        public Vector3 PositionAt(uint tick)
        {
            if (tick == 0)
                return transform.position;
            int slot = (int)(tick % HistoryLength);
            // A tick not remembered (the future, or too long ago) reads as now.
            return _historyTicks[slot] == tick ? _history[slot] : transform.position;
        }

        /// <summary>Host only. Whether this body was alive at a past tick, since its last spawn. A shot rewound to before a respawn can't hit it.</summary>
        public bool WasAliveAt(uint tick) => tick != uint.MaxValue && tick >= _aliveFromTick;

        /// <summary>The body's capsule as a segment and a radius, standing at the given feet position.</summary>
        public void CapsuleAt(Vector3 feet, out Vector3 bottom, out Vector3 top, out float radius)
        {
            radius = _capsuleRadius;
            float height = _capsuleHeight;
            Vector3 localCenter = _capsuleCenter;
            if (_motor != null && _motor.Crouch > 0f && _motor.Profile != null)
            {
                float crouched = Mathf.Clamp(_motor.Profile.CrouchHeight, radius * 2f, _capsuleHeight);
                height = Mathf.Lerp(_capsuleHeight, crouched, _motor.Crouch);
                localCenter = new Vector3(0f, height * 0.5f, 0f);
            }

            float half = Mathf.Max(0f, height * 0.5f - radius);
            Vector3 centre = feet + localCenter;
            bottom = centre - Vector3.up * half;
            top = centre + Vector3.up * half;
        }

        [ObserversRpc(ExcludeServer = true)]
        void RpcDamaged(float amount, Vector3 point, uint packedDirection, sbyte attackerClientId, Channel channel = Channel.Unreliable)
        {
            RaiseDamaged(new DamageInfo(amount, point, ShotResolver.UnpackDirection(packedDirection), attackerClientId, Vector3.zero, false));
        }

        [ObserversRpc(ExcludeServer = true)]
        void RpcDied(float amount, Vector3 point, Vector3 direction, int attackerClientId, Vector3 shove)
        {
            var info = new DamageInfo(amount, point, direction, attackerClientId, shove, true);
            RaiseDamaged(info);
            RaiseDied(info);
        }

        [ObserversRpc(ExcludeServer = true)]
        void RpcRespawned()
        {
            RaiseRespawned();
        }

        [ObserversRpc(ExcludeServer = true)]
        void RpcKnockedOut(Vector3 point, Vector3 shove, float duration)
        {
            RaiseKnockedOut(new KnockoutInfo(point, shove, duration));
        }

        [ObserversRpc(ExcludeServer = true)]
        void RpcRecovered()
        {
            RaiseRecovered();
        }

        void RaiseDamaged(DamageInfo info)
        {
            _flashLeft = _flashSeconds;
            Flinch(info);
            Damaged?.Invoke(this, info);
            AnyDamaged?.Invoke(this, info);
            HitFeed.Raise(new HitInfo
            {
                Point = info.Point,
                Direction = info.Direction,
                Impulse = info.Amount,
                Type = HitType.Bullet
            }, transform);
        }

        void RaiseDied(DamageInfo info)
        {
            _respawnAt = Time.time + _respawnSeconds;
            _recoverAt = 0f;
            Died?.Invoke(this, info);
            AnyDied?.Invoke(this, info);
        }

        void RaiseRespawned()
        {
            _recoverAt = 0f;
            Respawned?.Invoke(this);
            AnyRespawned?.Invoke(this);
        }

        void RaiseKnockedOut(KnockoutInfo info)
        {
            _recoverAt = Time.time + info.Duration;
            KnockedOut?.Invoke(this, info);
            AnyKnockedOut?.Invoke(this, info);
        }

        void RaiseRecovered()
        {
            _recoverAt = 0f;
            Recovered?.Invoke(this);
            AnyRecovered?.Invoke(this);
        }

        void OnHealthChanged(float previous, float next, bool asServer)
        {
            // The host hears its own change as the server; skip its second, client-side echo.
            if (asServer || !IsServerStarted)
                HealthChanged?.Invoke(next, _maxHealth);
        }

        void Update()
        {
            float tipTarget = IsDead && !HasActiveRagdoll ? 1f : 0f;
            if (_flashLeft <= 0f && _tip == tipTarget && !_flinch.IsActive && _flinchAngle == 0f)
                return;

            bool tipDirty = false;
            if (_flinch.IsActive || _flinchAngle != 0f)
            {
                float prevFlinch = _flinchAngle;
                _flinchAngle = _flinch.Step(Time.deltaTime, FlinchCurve);
                if (_flinchAngle != prevFlinch)
                    tipDirty = true;
            }

            if (_flashLeft > 0f)
            {
                _flashLeft -= Time.deltaTime;
                ApplyFlash(_flashLeft > 0f);
            }

            if (_tip != tipTarget)
            {
                _tip = Mathf.MoveTowards(_tip, tipTarget, Time.deltaTime / _tipSeconds);
                tipDirty = true;
            }

            if (tipDirty)
                ApplyTip();
        }

        /// <summary>Rocks the body away from the hit around the axis across the shot. Local looks only.</summary>
        void Flinch(DamageInfo info)
        {
            if (_tipPivot == null || _flinchPerDamage <= 0f || info.Fatal)
                return;

            Vector3 away = Vector3.ProjectOnPlane(info.Direction, Vector3.up);
            if (away.sqrMagnitude < 0.0001f)
                return;

            Transform parent = _tipPivot.parent != null ? _tipPivot.parent : transform;
            _flinchAxis = parent.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
            _flinch.Add(Mathf.Min(_maxFlinch, info.Amount * _flinchPerDamage), _flinchSeconds, FlinchCurve);
        }

        /// <summary>
        /// Tints every body renderer, keeping whatever else other code has put in its property
        /// block (the character's eyes use one); ending the flash puts the material's own colour back
        /// and clears the block when none was set so URP SRP Batcher eligibility is restored.
        /// </summary>
        void ApplyFlash(bool on)
        {
            if (on == _flashShown)
                return;

            _flashShown = on;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null)
                    continue;

                if (!on && !_hadBlock[i])
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                _block.Clear();
                r.GetPropertyBlock(_block);
                if (on)
                {
                    _hadBlock[i] = !_block.isEmpty;
                    // Remember the colour in force now (another script's, or the material's) to put back after.
                    Material material = r.sharedMaterial;
                    _savedColours[i] = _block.HasColor(BaseColourId) ? _block.GetColor(BaseColourId)
                        : material != null && material.HasColor(BaseColourId) ? material.GetColor(BaseColourId) : Color.white;
                }

                _block.SetColor(BaseColourId, on ? _flashColour : _savedColours[i]);
                r.SetPropertyBlock(_block);
            }
        }

        void ApplyTip()
        {
            if (_tipPivot != null)
                _tipPivot.localRotation = Quaternion.AngleAxis(_flinchAngle, _flinchAxis) * _tipRest * Quaternion.Euler(-90f * _tip, 0f, 0f);
        }
    }
}
