using CloseTheDeal.Integration;
using CloseTheDeal.Lobby;
using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CloseTheDeal.MatchMode
{
    /// <summary>Game-menu section showing match status, result summary, and host start/rematch controls. Design: docs/systems/MATCH.md.</summary>
    public sealed class MatchMenuPanel : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] MatchDirector _match;
        [SerializeField] GameMenu _menu;
        [SerializeField] UiTokens _tokens;
        [SerializeField] GameObject _section;
        [SerializeField] TMP_Text _headline;
        [SerializeField] UiStatusLine _reason;
        [SerializeField] UiButton _action;
        [SerializeField] TMP_Text _actionLabel;

        [Header("Words")]
        [Tooltip("The host's button before the first match. In a scene where the lobby desk starts the match, say that this skips the desk.")]
        [SerializeField] string _startLabel = "Start the match";
        [Tooltip("The host's button after a result.")]
        [SerializeField] string _rematchLabel = "Rematch";
        [Tooltip("What everyone else reads while waiting for the first match.")]
        [SerializeField] string _waitingForStart = "The host starts the match.";
        [Tooltip("What everyone else reads after a result.")]
        [SerializeField] string _waitingForRematch = "The host can start a rematch.";

        // An empty slot means the scene's menu section predates this script: say so once and stand down.
        // Switching off from Awake runs OnDisable at once, before anything was subscribed.
        void Awake() => _wired = MatchWiring.Complete(this);

        bool _wired;

        void OnEnable()
        {
            // Switched back on by something else while still unwired: stay off.
            if (!_wired)
            {
                enabled = false;
                return;
            }

            _match.OnStarted += OnStarted;
            _match.OnClosed += Refresh;
            _match.OnPhaseChanged += OnPhaseChanged;
            _match.OnCountdownChanged += OnSecondPassed;
            FirmMember.OnRosterChanged += Refresh;
            FirmMember.OnLocalChanged += Refresh;
            _action.Clicked += OnAction;
            Refresh();
        }

        void OnDisable()
        {
            if (!_wired)
                return;

            _match.OnStarted -= OnStarted;
            _match.OnClosed -= Refresh;
            _match.OnPhaseChanged -= OnPhaseChanged;
            _match.OnCountdownChanged -= OnSecondPassed;
            FirmMember.OnRosterChanged -= Refresh;
            FirmMember.OnLocalChanged -= Refresh;
            _action.Clicked -= OnAction;
        }

        void OnStarted()
        {
            Refresh();
            if (_match.Phase == MatchPhase.Ended)
                _menu.Open();
        }

        void OnAction()
        {
            if (_match.CanHostStart)
            {
                if (LobbyRoster.Instance != null && !LobbyRoster.Instance.RunInProgress)
                    LobbyRoster.Instance.RequestLaunch();
                else
                    _match.HostStart();
            }
            else if (_match.CanHostRematch)
                _match.HostRematch();
            else
                return;

            // The round is starting: hand the player back their mouse and their body.
            _menu.Resume();
        }

        void OnPhaseChanged(MatchPhase previous, MatchPhase next)
        {
            if (this == null || _menu == null || _match == null)
                return;

            Refresh();
            if (previous == MatchPhase.Ended && next == MatchPhase.Waiting)
            {
                _menu.Resume();
                return;
            }
            if (next != MatchPhase.Ended)
                return;
            if (LobbyRoom.Instance != null)
                return;

            _menu.Open();
            if (EventSystem.current != null && _match.IsServerStarted && _action.interactable)
                EventSystem.current.SetSelectedGameObject(_action.gameObject);
        }

        void OnSecondPassed(int secondsLeft)
        {
            if (_section.activeInHierarchy)
                Refresh();
        }

        void Refresh()
        {
            if (this == null || _section == null || _match == null)
                return;

            bool live = _match.IsLive && FirmMember.Local != null;
            _section.SetActive(live);
            if (!live)
                return;

            MatchPhase phase = _match.Phase;
            bool host = _match.IsServerStarted;
            bool action = phase == MatchPhase.Waiting || phase == MatchPhase.Ended;
            int own = FirmMember.Local.Firm;

            _headline.text = Headline(phase);
            _reason.Set(Detail(phase, own), phase == MatchPhase.Ended ? UiStatusKind.Info : UiStatusKind.Busy);

            // Shown to everyone while there is something to start; only the host can press it,
            // and anyone else who tries is told why (the kit's refusal plate and line).
            _action.gameObject.SetActive(action);
            _actionLabel.text = phase == MatchPhase.Ended ? _rematchLabel : _startLabel;
            _action.interactable = host && (_match.CanHostStart || _match.CanHostRematch);
            _action.Description = phase == MatchPhase.Ended
                ? (host ? "Start a new match right away." : _waitingForRematch)
                : (host ? "Start the 3-second launch countdown from reception." : _waitingForStart);
            _action.RefusalReason = host ? "The floor is still being built." : phase == MatchPhase.Ended ? _waitingForRematch : _waitingForStart;
        }

        string Headline(MatchPhase phase)
        {
            switch (phase)
            {
                case MatchPhase.Waiting:
                    return "WAITING FOR THE HOST";
                case MatchPhase.Countdown:
                    return "STARTING";
                case MatchPhase.Running:
                    return MatchDirector.Ruleset != null ? "FLOOR " + MatchDirector.Ruleset.CurrentFloor : "MATCH RUNNING";
                default:
                    MatchSnapshot result = _match.Snapshot;
                    return result.Winner == MatchDirector.NoFirm ? "NO DEAL" : _match.FirmName(result.Winner).ToUpperInvariant() + " SEALED THE DEAL";
            }
        }

        string Detail(MatchPhase phase, int own)
        {
            if (phase == MatchPhase.Ended)
                return _match.ReasonLine(_match.Snapshot, own);

            string firms = $"You are with {_match.FirmName(own)}.  {FirmMember.CountIn(own)} v {FirmMember.CountIn(1 - own)}";
            if (phase == MatchPhase.Waiting && !_match.IsServerStarted)
                return firms + "  " + _waitingForStart;
            return firms;
        }
    }
}
