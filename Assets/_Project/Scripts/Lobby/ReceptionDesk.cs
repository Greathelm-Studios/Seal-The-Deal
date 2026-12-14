using UnityEngine;

namespace CloseTheDeal.Lobby
{
    /// <summary>Reception desk interactable handling single-press ready toggles and host launch triggers. Design: docs/systems/LOBBY.md.</summary>
    public sealed class ReceptionDesk : LobbyInteractable
    {
        [Tooltip("The desk bell or button that dips when used. Optional; a child made for this, never a placed part of the desk.")]
        [SerializeField] Transform _bell;

        [Tooltip("How far the bell dips when pressed, in metres.")]
        [Range(0f, 0.05f)] [SerializeField] float _bellDip = 0.012f;

        /// <summary>Legacy short-handed confirm event retained for listeners.</summary>
        public static event System.Action<StartBlock> OnConfirmArmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnConfirmArmed = null;
        }

        enum Mode
        {
            None = 0,
            Ready = 1,
            Unready = 2,
            HostStart = 3,
            HostStartAnyway = 4,
            HostCancelLaunch = 5,
            LaunchingClient = 6,
            RunStarted = 7
        }

        const float BellSeconds = 0.12f;

        // Prompts are fixed strings so nothing is built per frame.
        static readonly string[] KeyPrompts =
        {
            null,
            "F   Ready up",
            "F   Cancel ready   (waiting for host)",
            "F   Start match",
            "F   Start match anyway",
            "F   Cancel launch",
            "Match starting...",
            "The run has started"
        };

        static readonly string[] PadPrompts =
        {
            null,
            "Y   Ready up",
            "Y   Cancel ready   (waiting for host)",
            "Y   Start match",
            "Y   Start match anyway",
            "Y   Cancel launch",
            "Match starting...",
            "The run has started"
        };

        float _bellTime = -1f;
        Vector3 _bellRest;

        void Awake()
        {
            if (_bell != null)
                _bellRest = _bell.localPosition;
        }

        Mode Current()
        {
            LobbyRoster roster = LobbyRoster.Instance;
            if (roster == null || !roster.TryGetLocal(out LobbyMember me))
                return Mode.None;
            if (roster.RunInProgress)
                return Mode.RunStarted;
            if (me.State == MemberState.Fitting)
                return Mode.None;
            if (roster.Launching)
                return roster.IsLocalHost ? Mode.HostCancelLaunch : Mode.LaunchingClient;
            if (roster.IsLocalHost && roster.Count == 1)
                return Mode.HostStart;
            if (me.State != MemberState.Ready)
                return Mode.Ready;
            if (!roster.IsLocalHost)
                return Mode.Unready;
            return roster.ReadyCount >= roster.Count ? Mode.HostStart : Mode.HostStartAnyway;
        }

        public override string Prompt(bool gamepad) => (gamepad ? PadPrompts : KeyPrompts)[(int)Current()];

        public override float HoldProgress => -1f;

        public override void OnPress()
        {
            LobbyRoster roster = LobbyRoster.Instance;
            if (roster == null)
                return;

            switch (Current())
            {
                case Mode.Ready:
                    roster.RequestReady(true);
                    Ring();
                    break;
                case Mode.Unready:
                    roster.RequestReady(false);
                    Ring();
                    break;
                case Mode.HostStart:
                case Mode.HostStartAnyway:
                    roster.RequestLaunch();
                    Ring();
                    break;
                case Mode.HostCancelLaunch:
                    roster.RequestCancelLaunch();
                    Ring();
                    break;
            }
        }

        public override void OnHold(float heldSeconds) { }

        public override void OnRelease(float heldSeconds) { }

        public override void OnLost() { }

        void Ring()
        {
            if (_bell != null)
                _bellTime = 0f;
        }

        void Update()
        {
            if (_bellTime < 0f)
                return;

            _bellTime += Time.deltaTime;
            float t = Mathf.Clamp01(_bellTime / BellSeconds);
            _bell.localPosition = _bellRest + Vector3.down * (_bellDip * Mathf.Sin(t * Mathf.PI));
            if (t >= 1f)
            {
                _bellTime = -1f;
                _bell.localPosition = _bellRest;
            }
        }
    }
}
