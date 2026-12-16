using CloseTheDeal.MatchMode;
using CloseTheDeal.Net;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QueueState = CloseTheDeal.Net.SteamMatchmakingService.QueueState;

namespace CloseTheDeal.UI
{
    /// <summary>Pre-game party lobby and matchmaking screen rendered over the title screen's sky backdrop.</summary>
    [AddComponentMenu("Seal the Deal/UI/Party Lobby Screen")]
    public sealed class PartyLobbyScreen : UiScreen
    {
        public override CloseTheDeal.UI.Title.UiTransitionKind? Through => CloseTheDeal.UI.Title.UiTransitionKind.CloudWipe;

        [Header("Header")]
        [SerializeField] TMP_Text _caption;
        [SerializeField] TMP_Text _mode;
        [SerializeField] TMP_Text _partyCodeText;
        [SerializeField] UiButton _copyCode;
        [SerializeField] TMP_Text _countText;

        [Header("Actions")]
        [SerializeField] UiButton _findMatch;
        [SerializeField] UiButton _customMatch;
        [SerializeField] UiButton _inviteFriends;
        [SerializeField] UiButton _leaveParty;

        [Header("Queue & Staging")]
        [SerializeField] GameObject _queueGroup;
        [SerializeField] UiStatusLine _queueStatus;
        [SerializeField] Graphic[] _chevrons = new Graphic[0];
        [SerializeField] UiButton _cancelQueue;
        [SerializeField] UiButton _startNowLocal;

        [Header("Roster")]
        [SerializeField] GameObject _partyRosterGroup;
        [SerializeField] TMP_Text[] _partyRowNames = new TMP_Text[8];
        [SerializeField] TMP_Text[] _partyRowTags = new TMP_Text[8];
        [SerializeField] GameObject _matchRosterGroup;
        [SerializeField] TMP_Text[] _firmARows = new TMP_Text[4];
        [SerializeField] TMP_Text[] _firmBRows = new TMP_Text[4];

        [Header("Timing")]
        [Tooltip("Seconds between chevron step highlights while searching for a match.")]
        [Min(0.1f)] [SerializeField] float _chevronStep = 0.4f;

        const float CopiedFeedbackSeconds = 1.5f;

        readonly Selectable[] _navOrder = new Selectable[7];

        SteamLobby _lobby;
        TitleScreen _title;
        SteamPartyService _party;
        SteamMatchmakingService _mm;
        MatchmakingSession _session;
        bool _showing;
        bool _refusalShown;
        string _refusalText;
        float _copiedUntil;
        float _clock;
        int _lit = -1;
        int _shownSecond = -1;

        internal void Bind(SteamLobby lobby, TitleScreen title = null)
        {
            _lobby = lobby;
            _title = title;
        }

        protected override void Awake()
        {
            base.Awake();
            _firstFocus = _findMatch;
            if (_leaveParty != null)
                _leaveParty.ConfirmSound = UiSoundEvent.Back;
            if (_cancelQueue != null)
                _cancelQueue.ConfirmSound = UiSoundEvent.Back;
        }

        void OnEnable()
        {
            SyncSubscriptions();
            if (_lobby != null)
                _lobby.OnChanged += Refresh;

            if (_findMatch != null)
                _findMatch.Clicked += OnFindMatch;
            if (_customMatch != null)
                _customMatch.Clicked += OnCustomMatch;
            if (_inviteFriends != null)
                _inviteFriends.Clicked += OnInviteFriends;
            if (_leaveParty != null)
                _leaveParty.Clicked += OnLeaveParty;
            if (_copyCode != null)
                _copyCode.Clicked += OnCopyCode;
            if (_cancelQueue != null)
                _cancelQueue.Clicked += OnCancelQueue;
            if (_startNowLocal != null)
                _startNowLocal.Clicked += OnStartNowLocal;

            UiControlEvents.Focused += OnFocused;
            UiControlEvents.Refused += OnRefused;
            Refresh();
        }

        protected override void OnDisable()
        {
            UnsubscribeDynamic();
            if (_lobby != null)
                _lobby.OnChanged -= Refresh;

            if (_findMatch != null)
                _findMatch.Clicked -= OnFindMatch;
            if (_customMatch != null)
                _customMatch.Clicked -= OnCustomMatch;
            if (_inviteFriends != null)
                _inviteFriends.Clicked -= OnInviteFriends;
            if (_leaveParty != null)
                _leaveParty.Clicked -= OnLeaveParty;
            if (_copyCode != null)
                _copyCode.Clicked -= OnCopyCode;
            if (_cancelQueue != null)
                _cancelQueue.Clicked -= OnCancelQueue;
            if (_startNowLocal != null)
                _startNowLocal.Clicked -= OnStartNowLocal;

            UiControlEvents.Focused -= OnFocused;
            UiControlEvents.Refused -= OnRefused;
            base.OnDisable();
        }

        protected override void OnShowing()
        {
            _showing = true;
            _refusalShown = false;
            _copiedUntil = 0f;
            _clock = 0f;
            _lit = -1;
            _shownSecond = -1;
            if (_title != null)
                _title.MakeRoom(true);
            Refresh();
            WakeMotion();
        }

        protected override void OnHiding()
        {
            _showing = false;
            if (_title != null)
                _title.MakeRoom(false);
        }

        public override void OnCancel()
        {
            SteamMatchmakingService mm = SteamMatchmakingService.Instance;
            if (mm != null && mm.State != QueueState.Idle)
            {
                UiSound.Play(UiSoundEvent.Back);
                mm.CancelMatchmaking();
                return;
            }

            UiSound.Play(UiSoundEvent.Back);
            OnLeaveParty();
        }

        void OnPartyStatus(string _) => Refresh();

        void OnFindMatch()
        {
            _refusalShown = false;
            SteamMatchmakingService.Instance?.StartMatchmaking();
        }

        void OnCustomMatch()
        {
            _refusalShown = false;
            SteamMatchmakingService.Instance?.LaunchCustomMatch();
        }

        void OnInviteFriends()
        {
            _refusalShown = false;
            SteamPartyService.Instance?.InviteFriends();
        }

        void OnLeaveParty()
        {
            SteamMatchmakingService mm = SteamMatchmakingService.Instance;
            if (mm != null && mm.State != QueueState.Idle)
                mm.CancelMatchmaking();
            SteamPartyService.Instance?.LeaveParty();
        }

        void OnCopyCode()
        {
            SteamPartyService.Instance?.CopyPartyCode();
            _copiedUntil = Time.unscaledTime + CopiedFeedbackSeconds;
            _refusalShown = false;
            RefreshQueueAndStatus();
            WakeMotion();
        }

        void OnCancelQueue() => SteamMatchmakingService.Instance?.CancelMatchmaking();

        void OnStartNowLocal() => MatchmakingSession.Instance?.HostForceStartNow();

        void OnFocused(Selectable control, string _)
        {
            if (control == null || !control.transform.IsChildOf(transform))
                return;
            if (_refusalShown)
            {
                _refusalShown = false;
                RefreshQueueAndStatus();
            }
        }

        void OnRefused(Selectable control, string reason)
        {
            if (control == null || !control.transform.IsChildOf(transform) || string.IsNullOrEmpty(reason))
                return;
            _refusalShown = true;
            _refusalText = reason;
            RefreshQueueAndStatus();
        }

        void SyncSubscriptions()
        {
            SteamPartyService party = SteamPartyService.Instance;
            if (_party != party)
            {
                if (_party != null)
                {
                    _party.OnPartyChanged -= Refresh;
                    _party.OnPartyStatus -= OnPartyStatus;
                }
                _party = party;
                if (_party != null)
                {
                    _party.OnPartyChanged += Refresh;
                    _party.OnPartyStatus += OnPartyStatus;
                }
            }

            SteamMatchmakingService mm = SteamMatchmakingService.Instance;
            if (_mm != mm)
            {
                if (_mm != null)
                    _mm.OnChanged -= Refresh;
                _mm = mm;
                if (_mm != null)
                    _mm.OnChanged += Refresh;
            }

            MatchmakingSession session = MatchmakingSession.Instance;
            if (_session != session)
            {
                if (_session != null)
                    _session.OnChanged -= Refresh;
                _session = session;
                if (_session != null)
                    _session.OnChanged += Refresh;
            }
        }

        void UnsubscribeDynamic()
        {
            if (_party != null)
            {
                _party.OnPartyChanged -= Refresh;
                _party.OnPartyStatus -= OnPartyStatus;
                _party = null;
            }

            if (_mm != null)
            {
                _mm.OnChanged -= Refresh;
                _mm = null;
            }

            if (_session != null)
            {
                _session.OnChanged -= Refresh;
                _session = null;
            }
        }

        /// <summary>Refreshes header, action buttons, queue strip, and player rosters from party/matchmaking state.</summary>
        public void Refresh()
        {
            SyncSubscriptions();
            SteamPartyService party = _party;
            SteamMatchmakingService mm = _mm;
            MatchmakingSession session = _session;

            bool local = party != null ? party.LocalMode : (_lobby != null && _lobby.LocalMode);
            bool inParty = party != null && party.InParty;
            bool isLeader = party == null || party.IsLeader;
            int memberCount = party != null ? party.MemberCount : 1;
            int maxParty = mm != null ? mm.MaxMatchmakingPartySize : 4;
            int maxMatch = mm != null ? mm.MaxMatchPlayers : 8;
            QueueState qState = mm != null ? mm.State : QueueState.Idle;
            bool queueActive = qState != QueueState.Idle;
            bool isStaging = qState == QueueState.Staging || qState == QueueState.Launching
                || (session != null && session.IsPreMatchStaging);

            if (_caption != null)
                _caption.text = isStaging ? "§ MATCH STAGING" : "§ PARTY LOBBY";
            if (_mode != null)
                _mode.text = local ? (SteamService.IsReady ? "local mode" : "offline") : "online";
            if (_partyCodeText != null)
                _partyCodeText.text = party != null && !string.IsNullOrEmpty(party.PartyCode) ? party.PartyCode : "------";
            if (_copyCode != null)
                _copyCode.gameObject.SetActive(inParty && !local && party != null && !string.IsNullOrEmpty(party.PartyCode));
            if (_countText != null)
                _countText.text = memberCount + " / " + maxMatch;

            if (_findMatch != null)
            {
                bool canQueue = isLeader && memberCount <= maxParty && !queueActive;
                _findMatch.interactable = canQueue;
                _findMatch.Description = "Queue with your party for a 4v4 Matchmaking game.";
                if (!isLeader)
                    _findMatch.RefusalReason = "Only the party leader can start matchmaking.";
                else if (memberCount > maxParty)
                    _findMatch.RefusalReason = "Matchmaking supports parties up to 4. Use Custom Match for up to 8.";
                else
                    _findMatch.RefusalReason = "Already in matchmaking.";
            }

            if (_customMatch != null)
            {
                _customMatch.interactable = isLeader && !queueActive;
                _customMatch.Description = "Start a private match with everyone currently in your party (up to 8).";
                _customMatch.RefusalReason = !isLeader
                    ? "Only the party leader can start a Custom Match."
                    : "Cancel matchmaking before starting a Custom Match.";
            }

            if (_inviteFriends != null)
            {
                _inviteFriends.gameObject.SetActive(!local);
                bool overlayOk = _lobby != null ? _lobby.CanOpenFriends : SteamService.IsReady && SteamUtils.IsOverlayEnabled();
                _inviteFriends.interactable = inParty && overlayOk;
                _inviteFriends.Description = "Invite Steam friends to join your party.";
                _inviteFriends.RefusalReason = "Steam's overlay is off. Share your party code instead.";
            }

            if (_leaveParty != null)
            {
                _leaveParty.interactable = true;
                _leaveParty.Description = "Leave the party and return to the title screen.";
            }

            if (_startNowLocal != null)
                _startNowLocal.gameObject.SetActive(local && isStaging && isLeader);

            _shownSecond = -1;
            RefreshQueueAndStatus();
            RefreshRosters(party, session, isStaging);
            LinkNavigation();

            if (_showing && queueActive)
                WakeMotion();
        }

        void RefreshQueueAndStatus()
        {
            SteamPartyService party = _party ?? SteamPartyService.Instance;
            SteamMatchmakingService mm = _mm ?? SteamMatchmakingService.Instance;
            MatchmakingSession session = _session ?? MatchmakingSession.Instance;
            QueueState qState = mm != null ? mm.State : QueueState.Idle;
            bool queueActive = qState != QueueState.Idle;
            bool isStaging = qState == QueueState.Staging || qState == QueueState.Launching
                || (session != null && session.IsPreMatchStaging);

            if (_queueGroup != null)
                _queueGroup.SetActive(queueActive || isStaging);

            if (_queueStatus == null)
                return;

            if (_refusalShown)
            {
                _queueStatus.gameObject.SetActive(true);
                _queueStatus.Set(_refusalText, UiStatusKind.Refusal);
                return;
            }

            if (_copiedUntil > 0f && Time.unscaledTime < _copiedUntil)
            {
                _queueStatus.gameObject.SetActive(true);
                _queueStatus.Set("COPIED", UiStatusKind.Info);
                return;
            }

            if (isStaging && session != null && session.IsPreMatchStaging)
            {
                int sec = Mathf.CeilToInt(session.CountdownSecondsRemaining());
                _shownSecond = sec;
                _queueStatus.gameObject.SetActive(true);
                _queueStatus.Set(sec > 0 ? "Match starting in " + sec + " s" : "Launching match...", UiStatusKind.Busy);
                return;
            }

            if (queueActive && mm != null)
            {
                _queueStatus.gameObject.SetActive(true);
                if (qState == QueueState.Searching)
                {
                    int sec = Mathf.FloorToInt(mm.SearchElapsed);
                    _shownSecond = sec;
                    string baseText = string.IsNullOrEmpty(mm.StatusText) ? "Searching for match" : mm.StatusText;
                    _queueStatus.Set(baseText + " · " + sec + " s", UiStatusKind.Busy);
                }
                else
                {
                    _queueStatus.Set(string.IsNullOrEmpty(mm.StatusText) ? "Joining match..." : mm.StatusText, UiStatusKind.Busy);
                }
                return;
            }

            string partyStatus = party != null ? party.StatusText : string.Empty;
            if (!string.IsNullOrEmpty(partyStatus))
            {
                _queueStatus.gameObject.SetActive(true);
                _queueStatus.Set(partyStatus, UiStatusKind.Info);
            }
            else
            {
                _queueStatus.gameObject.SetActive(false);
            }
        }

        void RefreshRosters(SteamPartyService party, MatchmakingSession session, bool isStaging)
        {
            if (_partyRosterGroup != null)
                _partyRosterGroup.SetActive(!isStaging);
            if (_matchRosterGroup != null)
                _matchRosterGroup.SetActive(isStaging);

            if (!isStaging)
            {
                var members = party != null ? party.Members : null;
                int count = members != null ? members.Count : 0;
                for (int i = 0; i < _partyRowNames.Length; i++)
                {
                    if (i < count)
                    {
                        var member = members[i];
                        if (_partyRowNames[i] != null)
                            _partyRowNames[i].text = member.Name;
                        if (i < _partyRowTags.Length && _partyRowTags[i] != null)
                            _partyRowTags[i].text = member.IsLeader ? "LEADER" : (member.IsLocal ? "YOU" : string.Empty);
                    }
                    else
                    {
                        if (_partyRowNames[i] != null)
                            _partyRowNames[i].text = "—";
                        if (i < _partyRowTags.Length && _partyRowTags[i] != null)
                            _partyRowTags[i].text = string.Empty;
                    }
                }
                return;
            }

            int a = 0;
            int b = 0;
            var slots = session != null ? session.Slots : null;
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    if (slot.Firm == 0 && a < _firmARows.Length)
                    {
                        if (_firmARows[a] != null)
                            _firmARows[a].text = slot.Name;
                        a++;
                    }
                    else if (slot.Firm == 1 && b < _firmBRows.Length)
                    {
                        if (_firmBRows[b] != null)
                            _firmBRows[b].text = slot.Name;
                        b++;
                    }
                }
            }

            for (; a < _firmARows.Length; a++)
            {
                if (_firmARows[a] != null)
                    _firmARows[a].text = "—";
            }

            for (; b < _firmBRows.Length; b++)
            {
                if (_firmBRows[b] != null)
                    _firmBRows[b].text = "—";
            }
        }

        protected override bool TickExtra(float dt)
        {
            if (!gameObject.activeInHierarchy)
                return false;

            if (_copiedUntil > 0f && Time.unscaledTime >= _copiedUntil)
            {
                _copiedUntil = 0f;
                RefreshQueueAndStatus();
            }

            SteamMatchmakingService mm = _mm ?? SteamMatchmakingService.Instance;
            MatchmakingSession session = _session ?? MatchmakingSession.Instance;
            QueueState qState = mm != null ? mm.State : QueueState.Idle;
            bool queueActive = qState != QueueState.Idle;
            bool isStaging = qState == QueueState.Staging || qState == QueueState.Launching
                || (session != null && session.IsPreMatchStaging);

            if (queueActive || isStaging)
            {
                _clock += dt;
                StepChevrons();

                if (isStaging && session != null && session.IsPreMatchStaging)
                {
                    int sec = Mathf.CeilToInt(session.CountdownSecondsRemaining());
                    if (sec != _shownSecond)
                    {
                        _shownSecond = sec;
                        if (_queueStatus != null && !_refusalShown && _copiedUntil <= 0f)
                        {
                            _queueStatus.gameObject.SetActive(true);
                            _queueStatus.Set(sec > 0 ? "Match starting in " + sec + " s" : "Launching match...", UiStatusKind.Busy);
                        }
                    }
                }
                else if (qState == QueueState.Searching && mm != null)
                {
                    int sec = Mathf.FloorToInt(mm.SearchElapsed);
                    if (sec != _shownSecond)
                    {
                        _shownSecond = sec;
                        if (_queueStatus != null && !_refusalShown && _copiedUntil <= 0f)
                        {
                            string baseText = string.IsNullOrEmpty(mm.StatusText) ? "Searching for match" : mm.StatusText;
                            _queueStatus.gameObject.SetActive(true);
                            _queueStatus.Set(baseText + " · " + sec + " s", UiStatusKind.Busy);
                        }
                    }
                }
            }

            return _showing && (queueActive || isStaging || _copiedUntil > 0f);
        }

        void StepChevrons()
        {
            if (_chevrons.Length == 0 || _tokens == null)
                return;
            int lit = UiMotion.Reduced ? -2 : (int)(_clock / _chevronStep) % _chevrons.Length;
            if (lit == _lit)
                return;
            _lit = lit;
            for (int i = 0; i < _chevrons.Length; i++)
            {
                if (_chevrons[i] != null)
                    _chevrons[i].color = lit == -2 ? _tokens.Ink3 : i == lit ? _tokens.Cobalt : _tokens.Hair;
            }
        }

        void LinkNavigation()
        {
            _navOrder[0] = _copyCode;
            _navOrder[1] = _findMatch;
            _navOrder[2] = _customMatch;
            _navOrder[3] = _inviteFriends;
            _navOrder[4] = _leaveParty;
            _navOrder[5] = _cancelQueue;
            _navOrder[6] = _startNowLocal;

            Selectable previous = null;
            for (int i = 0; i < _navOrder.Length; i++)
            {
                Selectable current = _navOrder[i];
                if (current == null || !current.gameObject.activeInHierarchy || !current.IsInteractable())
                    continue;
                var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = previous };
                current.navigation = nav;
                if (previous != null)
                {
                    Navigation prevNav = previous.navigation;
                    prevNav.selectOnDown = current;
                    previous.navigation = prevNav;
                }

                previous = current;
            }
        }
    }
}
