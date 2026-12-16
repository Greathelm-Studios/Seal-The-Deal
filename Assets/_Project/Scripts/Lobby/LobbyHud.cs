using System.Text;
using CloseTheDeal.Net;
using CloseTheDeal.Player;
using CloseTheDeal.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CloseTheDeal.Lobby
{
    /// <summary>Reception overlay showing the ready board, interactable prompt, and secretary subtitles. Design: docs/systems/LOBBY.md.</summary>
    public sealed class LobbyHud : MonoBehaviour
    {
        [Header("Board")]
        [SerializeField] CanvasGroup _board;
        [SerializeField] TMP_Text[] _firmNames = new TMP_Text[2];
        [SerializeField] TMP_Text[] _firmLists = new TMP_Text[2];
        [SerializeField] Image[] _firmMarks = new Image[2];
        [SerializeField] TMP_Text _status;
        [SerializeField] TMP_Text _inviteLine;

        [Header("Prompt")]
        [SerializeField] CanvasGroup _prompt;
        [SerializeField] TMP_Text _promptKey;
        [SerializeField] TMP_Text _promptText;
        [SerializeField] Image _holdFill;

        [Header("Subtitle")]
        [SerializeField] CanvasGroup _subtitle;
        [SerializeField] TMP_Text _subtitleText;

        [Header("Kit")]
        [Tooltip("The UI kit's tokens: fade timings and colours come from here.")]
        [SerializeField] UiTokens _tokens;

        [Header("Look")]
        [Tooltip("Colour of the 'Ready' mark on the board.")]
        [SerializeField] Color _readyColour = new(0.157f, 0.475f, 0.937f, 1f);

        [Tooltip("Colour of secondary board text.")]
        [SerializeField] Color _mutedColour = new(0.263f, 0.294f, 0.380f, 1f);


        LobbyRoster _roster;
        LobbyInteractor _interactor;
        SteamLobby _lobby;
        readonly StringBuilder _builder = new(256);
        readonly StringBuilder _names = new(96);
        string _shownPrompt;
        string _interactKey;
        float _shownFill = -2f;
        float _subtitleUntil = -1f;
        string _inviteFeedback;
        float _inviteFeedbackUntil = -1f;
        bool _boardDirty = true;
        bool _wasInReception;
        float _quickReadyAfter;
        int _shownCountdown = -1;
        string _readyHex;
        string _mutedHex;

        const string RebuildHint = "Run Seal the Deal > Lanes > Set Up Lobby (or Set Up Integration) to rebuild it.";

        void Awake()
        {
            // A scene built before the UI kit revamp lacks these. One clear error and stand down:
            // never throw per frame, never get in the way of a player spawning.
            if (_tokens == null || _board == null || _prompt == null || _subtitle == null || _promptKey == null
                || _promptText == null || _holdFill == null || _status == null || _subtitleText == null)
            {
                Debug.LogError($"[Lobby] {name}: the reception HUD is from an older build and is missing its UI kit wiring, so the ready board, prompt and subtitles are off. {RebuildHint}", this);
                enabled = false;
                return;
            }

            _readyHex = ColorUtility.ToHtmlStringRGB(_readyColour);
            _mutedHex = ColorUtility.ToHtmlStringRGB(_mutedColour);
            _board.alpha = 0f;
            _prompt.alpha = 0f;
            _subtitle.alpha = 0f;
        }

        void OnEnable()
        {
            Secretary.LineSpoken += OnLine;
            UiGlyphs.Changed += RefreshInput;
            RefreshInput();
        }

        void OnDisable()
        {
            Secretary.LineSpoken -= OnLine;
            UiGlyphs.Changed -= RefreshInput;
        }

        void RefreshInput()
        {
            _interactKey = LobbyInput.Interact == null ? null : UiGlyphs.For(LobbyInput.Interact, UiGlyphs.Current);
            _shownPrompt = null;
            _boardDirty = true;
        }

        void Update()
        {
            if (_interactKey == null && LobbyInput.Interact != null)
                RefreshInput();
            Hook();
            bool inReception = _roster != null && !_roster.RunInProgress && PlayerMotor.Local != null && LobbyInput.Captured
                && (_interactor == null || !_interactor.Blocked);

            if (inReception && !_wasInReception)
                _quickReadyAfter = Time.unscaledTime + 0.25f;

            int countdown = _roster != null && _roster.Launching ? _roster.LaunchCountdownInt : 0;
            if (countdown != _shownCountdown)
            {
                if (countdown > 0 && inReception)
                    UiSound.Play(UiSoundEvent.Focus);
                _shownCountdown = countdown;
                _boardDirty = true;
            }

            if (!string.IsNullOrEmpty(_inviteFeedback) && Time.unscaledTime >= _inviteFeedbackUntil)
            {
                _inviteFeedback = null;
                _inviteFeedbackUntil = -1f;
                _boardDirty = true;
            }

            if (inReception && _wasInReception && Time.unscaledTime >= _quickReadyAfter && _roster != null)
            {
                if (LobbyInput.QuickReady != null && LobbyInput.QuickReady.WasPressedThisFrame())
                    HandleQuickReady();
            }

            if (inReception && _lobby != null)
            {
                if (LobbyInput.Invite != null && LobbyInput.Invite.WasPressedThisFrame() && !_lobby.LocalMode)
                {
                    if (_lobby.CanInviteViaOverlay)
                        _lobby.Invite();
                    else if (_lobby.CopyRoomCode())
                    {
                        _inviteFeedback = "Room code " + _lobby.RoomCode + " copied.";
                        _inviteFeedbackUntil = Time.unscaledTime + 3.5f;
                        _boardDirty = true;
                    }
                }
                else if (LobbyInput.CopyCode != null && LobbyInput.CopyCode.WasPressedThisFrame() && _lobby.CopyRoomCode())
                {
                    _inviteFeedback = "Room code " + _lobby.RoomCode + " copied.";
                    _inviteFeedbackUntil = Time.unscaledTime + 3.5f;
                    _boardDirty = true;
                }
            }

            _wasInReception = inReception;

            if (_boardDirty && _roster != null)
                RebuildBoard();

            Fade(_board, inReception);
            UpdatePrompt(inReception);
            Fade(_subtitle, Time.unscaledTime < _subtitleUntil && PlayerMotor.Local != null);
        }

        void HandleQuickReady()
        {
            if (!_roster.TryGetLocal(out LobbyMember me) || me.State == MemberState.Fitting)
                return;

            if (_roster.Launching)
            {
                if (_roster.IsLocalHost)
                {
                    _roster.RequestCancelLaunch();
                    UiSound.Play(UiSoundEvent.Back);
                }
                return;
            }

            if (_roster.IsLocalHost)
            {
                if (_roster.Count == 1 || me.State == MemberState.Ready || _roster.ReadyCount >= _roster.Count)
                {
                    _roster.RequestLaunch();
                    UiSound.Play(UiSoundEvent.Confirm);
                }
                else
                {
                    _roster.RequestReady(true);
                    UiSound.Play(UiSoundEvent.Confirm);
                }
                return;
            }

            bool nextReady = me.State != MemberState.Ready;
            _roster.RequestReady(nextReady);
            UiSound.Play(nextReady ? UiSoundEvent.Confirm : UiSoundEvent.Back);
        }

        void Hook()
        {
            if (_interactor == null)
                _interactor = LobbyInteractor.Instance;

            if (_lobby == null)
            {
                _lobby = FindAnyObjectByType<SteamLobby>();
                if (_lobby != null)
                {
                    _lobby.OnChanged += MarkDirty;
                    _boardDirty = true;
                }
            }

            LobbyRoster roster = LobbyRoster.Instance;
            if (roster == _roster)
                return;
            if (_roster != null)
                _roster.OnChanged -= MarkDirty;
            _roster = roster;
            if (_roster != null)
                _roster.OnChanged += MarkDirty;
            _boardDirty = true;
        }

        void OnDestroy()
        {
            if (_roster != null)
                _roster.OnChanged -= MarkDirty;
            if (_lobby != null)
                _lobby.OnChanged -= MarkDirty;
        }

        void MarkDirty() => _boardDirty = true;

        void RebuildBoard()
        {
            _boardDirty = false;
            LobbyRules rules = _roster.Rules;
            bool haveMe = _roster.TryGetLocal(out LobbyMember me);

            for (int firm = 0; firm < 2; firm++)
            {
                _firmNames[firm].text = rules.FirmName(firm) + "   " + _roster.FirmSize(firm);
                _firmMarks[firm].color = rules.FirmColour(firm);

                _builder.Clear();
                for (int i = 0; i < _roster.Count; i++)
                {
                    LobbyMember member = _roster[i];
                    if (member.Firm != firm)
                        continue;
                    AppendRow(member, haveMe && member.ClientId == me.ClientId);
                }

                if (_builder.Length == 0)
                    _builder.Append("<color=#").Append(_mutedHex).Append(">Nobody yet</color>");
                _firmLists[firm].text = _builder.ToString();
            }

            _status.text = StatusLine(rules, haveMe, me);
            if (_inviteLine != null)
                _inviteLine.text = InviteLine();
        }

        string InviteLine()
        {
            if (!string.IsNullOrEmpty(_inviteFeedback))
                return _inviteFeedback;
            if (_lobby == null || _lobby.LocalMode)
                return string.Empty;
            if (!string.IsNullOrEmpty(_lobby.RoomCode))
            {
                return _lobby.CanInviteViaOverlay
                    ? "ROOM CODE  <b>" + _lobby.RoomCode + "</b>   ·   [I] Invite   ·   [K] Copy"
                    : "ROOM CODE  <b>" + _lobby.RoomCode + "</b>   ·   [K] Copy code";
            }

            return _lobby.CanInviteViaOverlay
                ? "[I] Invite friends via Steam"
                : "Friends can join from your name in Steam.";
        }

        void AppendRow(LobbyMember member, bool isMe)
        {
            if (_builder.Length > 0)
                _builder.Append('\n');
            if (isMe)
                _builder.Append("<b>");
            _builder.Append(member.Name);
            if (isMe)
                _builder.Append(" (you)</b>");

            switch (member.State)
            {
                case MemberState.Ready:
                    _builder.Append("   <color=#").Append(_readyHex).Append("><b>Ready</b></color>");
                    break;
                case MemberState.Fitting:
                    _builder.Append("   <color=#").Append(_mutedHex).Append(">In the fitting room</color>");
                    break;
            }
        }

        string StatusLine(LobbyRules rules, bool haveMe, LobbyMember me)
        {
            if (!haveMe)
                return "Joining reception.";

            string key = UiGlyphs.OnPad ? "X" : "Enter";
            string deskKey = string.IsNullOrEmpty(_interactKey) ? "F" : _interactKey;

            if (_roster.Launching)
            {
                return _roster.IsLocalHost
                    ? "<b><color=#" + _readyHex + ">STARTING IN " + _roster.LaunchCountdownInt + "...</color></b>   [" + key + "] Cancel"
                    : "<b><color=#" + _readyHex + ">STARTING IN " + _roster.LaunchCountdownInt + "...</color></b>   Get ready for Floor 1.";
            }

            if (me.State == MemberState.Fitting)
                return "You are in the fitting room. Keep the outfit or put it back to continue.";
            if (_roster.IsLocalHost && _roster.Count == 1)
                return "<b>[" + key + "] Start match</b>   or press [" + deskKey + "] at the reception desk.";
            if (me.State != MemberState.Ready)
                return "<b>[" + key + "] Ready up</b>   or [" + deskKey + "] at the desk. Use a stand to switch firm.";
            if (_roster.IsLocalHost)
            {
                return _roster.ReadyCount >= _roster.Count
                    ? "Everyone is ready.   <b>[" + key + "] Start match</b>   (or [" + deskKey + "] at desk)"
                    : "Ready. Waiting for " + NotReadyNames() + ".   <b>[" + key + "] Start anyway</b>";
            }

            return _roster.ReadyCount >= _roster.Count
                ? "Everyone is ready. Waiting for host to start.   [" + key + "] Unready"
                : "Ready. Waiting for " + NotReadyNames() + ".   [" + key + "] Unready";
        }

        string NotReadyNames()
        {
            _names.Clear();
            for (int i = 0; i < _roster.Count; i++)
            {
                if (_roster[i].State != MemberState.Ready)
                {
                    if (_names.Length > 0)
                        _names.Append(", ");
                    _names.Append(_roster[i].Name);
                }
            }

            return _names.Length > 0 ? _names.ToString() : "the others";
        }

        void UpdatePrompt(bool inReception)
        {
            LobbyInteractable target = inReception && _interactor != null ? _interactor.Target : null;
            string line = target != null ? target.Prompt(UiGlyphs.OnPad) : null;
            Fade(_prompt, line != null);

            if (line != null && !ReferenceEquals(line, _shownPrompt))
            {
                _shownPrompt = line;
                int gap = line.IndexOf("   ", System.StringComparison.Ordinal);
                _promptKey.text = gap > 0 ? _interactKey : string.Empty;
                _promptText.text = gap > 0 ? line.Substring(gap + 3) : line;
                _promptKey.transform.parent.gameObject.SetActive(gap > 0);
            }

            float fill = target != null ? target.HoldProgress : -1f;
            if (!Mathf.Approximately(fill, _shownFill))
            {
                _shownFill = fill;
                _holdFill.enabled = fill >= 0f;
                _holdFill.fillAmount = Mathf.Max(0f, fill);
            }
        }

        void OnLine(SecretaryMoment moment, string text, float seconds)
        {
            _subtitleText.text = text;
            _subtitleUntil = Time.unscaledTime + seconds;
        }

        void Fade(CanvasGroup group, bool show)
        {
            float target = show ? 1f : 0f;
            if (Mathf.Approximately(group.alpha, target))
                return;
            // The kit's panel timings: in a little slower than out. Reduce motion makes both the short fade.
            float seconds = UiMotion.Reduced ? _tokens.ReducedFade : show ? _tokens.PanelIn : _tokens.PanelOut;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
        }
    }
}
