using System;
using Steamworks;
using UnityEngine;

namespace CloseTheDeal.Net
{
    /// <summary>Drives Steam matchmaking queue search, lobby fallback creation, and party-follow launch.</summary>
    [DisallowMultipleComponent]
    public sealed class SteamMatchmakingService : MonoBehaviour
    {
        /// <summary>Current stage of the matchmaking queue or staging flow.</summary>
        public enum QueueState : byte
        {
            Idle = 0,
            Searching = 1,
            Joining = 2,
            Staging = 3,
            Launching = 4
        }

        public static SteamMatchmakingService Instance { get; private set; }

        [Header("Profile")]
        [Tooltip("Optional matchmaking capacity and timing profile. Uses safe built-in defaults (8 max players, 4 max party, 2 min start, 5 s / 3 s countdown, 4 s retry, 8 s create fallback) if left empty.")]
        [SerializeField] MatchmakingProfile _profile;

        public QueueState State { get; private set; }
        public float SearchElapsed { get; private set; }
        public string StatusText { get; private set; } = string.Empty;
        public MatchmakingProfile Profile => _profile;

        public int MaxMatchPlayers => _profile != null ? Mathf.Clamp(_profile.MaxMatchPlayers, 2, 8) : 8;
        public int MaxMatchmakingPartySize => _profile != null ? Mathf.Clamp(_profile.MaxMatchmakingPartySize, 1, 4) : 4;
        public int MinPlayersToStart => _profile != null ? Mathf.Clamp(_profile.MinPlayersToStart, 2, MaxMatchPlayers) : 2;
        public float StartCountdownSeconds => _profile != null ? Mathf.Max(1f, _profile.StartCountdownSeconds) : 5f;
        public float FullLobbyCountdownSeconds => _profile != null ? Mathf.Max(1f, _profile.FullLobbyCountdownSeconds) : 3f;

        float SearchRetrySeconds => _profile != null ? Mathf.Max(1f, _profile.SearchRetrySeconds) : 4f;
        float CreateFallbackSeconds => _profile != null ? Mathf.Max(1f, _profile.CreateFallbackSeconds) : 8f;

        /// <summary>Raised whenever queue state, search status, or staging state changes.</summary>
        public event Action OnChanged;

        SteamLobby _lobby;
        SteamPartyService _party;
        CallResult<LobbyMatchList_t> _lobbySearchResult;
        bool _searchInFlight;
        bool _awaitingHostedMatchmaking;
        bool _awaitingHostedCustom;
        float _nextSearchTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        void Start()
        {
            ResolveDependencies();
            if (_lobby != null)
            {
                _lobby.OnGameLobbyHosted += OnGameLobbyHosted;
                _lobby.OnReturnedToParty += OnReturnedToParty;
                _lobby.OnChanged += OnLobbyChanged;
            }
            if (_party != null)
            {
                _party.OnFollowTarget += OnFollowTarget;
                _party.OnPartyChanged += OnPartyChanged;
            }

            if (SteamService.IsReady)
                _lobbySearchResult = CallResult<LobbyMatchList_t>.Create();
        }

        void Update()
        {
            if (State != QueueState.Searching)
                return;

            SearchElapsed += Time.unscaledDeltaTime;
            if (_searchInFlight)
                return;

            if (SearchElapsed >= CreateFallbackSeconds)
            {
                BeginHostFallback();
                return;
            }

            if (Time.unscaledTime >= _nextSearchTime)
                RequestLobbySearch();
        }

        void OnDestroy()
        {
            if (_lobby != null)
            {
                _lobby.OnGameLobbyHosted -= OnGameLobbyHosted;
                _lobby.OnReturnedToParty -= OnReturnedToParty;
                _lobby.OnChanged -= OnLobbyChanged;
            }
            if (_party != null)
            {
                _party.OnFollowTarget -= OnFollowTarget;
                _party.OnPartyChanged -= OnPartyChanged;
            }

            _lobbySearchResult?.Cancel();
            _lobbySearchResult?.Dispose();
            _lobbySearchResult = null;
            _searchInFlight = false;
            _awaitingHostedMatchmaking = false;
            _awaitingHostedCustom = false;

            if (Instance == this)
                Instance = null;
        }

        /// <summary>Starts matchmaking for the local party if the local player is party leader and within party size limits.</summary>
        public bool StartMatchmaking()
        {
            ResolveDependencies();
            if (_lobby == null || !_lobby.Ready || _lobby.IsActive || State != QueueState.Idle)
                return false;

            if (_party == null || !_party.InParty || !_party.IsLeader)
                return false;

            if (_party.MemberCount > MaxMatchmakingPartySize)
            {
                StatusText = $"Party too large for matchmaking (max {MaxMatchmakingPartySize}).";
                OnChanged?.Invoke();
                return false;
            }

            if (_party.LocalMode || _lobby.LocalMode)
            {
                State = QueueState.Staging;
                SearchElapsed = 0f;
                _awaitingHostedMatchmaking = true;
                StatusText = "Staging local match...";
                OnChanged?.Invoke();
                _lobby.HostMatchmaking(MaxMatchPlayers);
                return true;
            }

            if (!SteamService.IsReady)
                return false;

            if (_lobbySearchResult == null)
                _lobbySearchResult = CallResult<LobbyMatchList_t>.Create();

            _party.SetPartyState(LobbyMetadataKeys.PartyStateSearching);
            State = QueueState.Searching;
            SearchElapsed = 0f;
            _nextSearchTime = 0f;
            StatusText = "Searching for a match...";
            OnChanged?.Invoke();
            RequestLobbySearch();
            return true;
        }

        /// <summary>Cancels an active search or leaves a matchmaking staging lobby back to the persistent party.</summary>
        public void CancelMatchmaking()
        {
            ResolveDependencies();
            _lobbySearchResult?.Cancel();
            _searchInFlight = false;
            _awaitingHostedMatchmaking = false;

            bool shouldReturn = State == QueueState.Joining || State == QueueState.Staging || State == QueueState.Launching;
            State = QueueState.Idle;
            SearchElapsed = 0f;
            StatusText = string.Empty;

            if (shouldReturn && _lobby != null && _lobby.IsActive)
                _lobby.ReturnToParty();

            _party?.SetPartyState(LobbyMetadataKeys.PartyStateIdle);
            OnChanged?.Invoke();
        }

        /// <summary>Launches a custom match as party leader and pulls party members into the 3D reception.</summary>
        public bool LaunchCustomMatch()
        {
            ResolveDependencies();
            if (_lobby == null || !_lobby.Ready || _lobby.IsActive)
                return false;

            if (_party != null && _party.InParty && !_party.IsLeader)
                return false;

            _awaitingHostedCustom = true;
            _lobby.HostCustomMatch();
            return true;
        }

        void RequestLobbySearch()
        {
            if (_searchInFlight || !SteamService.IsReady)
                return;

            if (_lobbySearchResult == null)
                _lobbySearchResult = CallResult<LobbyMatchList_t>.Create();

            _searchInFlight = true;
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyMetadataKeys.GameKey, LobbyMetadataKeys.GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(SteamLobby.VersionKey, SteamLobby.GameVersion, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyMetadataKeys.KindKey, LobbyMetadataKeys.KindMatchmaking, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyMetadataKeys.MatchStateKey, LobbyMetadataKeys.MatchStateOpen, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(20);
            _lobbySearchResult.Set(SteamMatchmaking.RequestLobbyList(), OnLobbyListReceived);
        }

        void OnLobbyListReceived(LobbyMatchList_t cb, bool ioFailure)
        {
            _searchInFlight = false;
            if (State != QueueState.Searching)
                return;

            if (!ioFailure)
            {
                int partySize = _party != null ? Mathf.Max(1, _party.MemberCount) : 1;
                CSteamID partyLobbyId = _party != null ? _party.PartyLobbyId : CSteamID.Nil;
                int maxPlayers = MaxMatchPlayers;

                for (int i = 0; i < cb.m_nLobbiesMatching; i++)
                {
                    CSteamID candidate = SteamMatchmaking.GetLobbyByIndex(i);
                    if (!candidate.IsValid() || candidate == partyLobbyId)
                        continue;

                    int numMembers = SteamMatchmaking.GetNumLobbyMembers(candidate);
                    if (numMembers + partySize <= maxPlayers)
                    {
                        State = QueueState.Joining;
                        StatusText = "Match found. Joining...";
                        OnChanged?.Invoke();
                        _lobby.JoinMatchmakingLobby(candidate);
                        _party?.PublishTargetLobby(candidate, SessionMode.Matchmaking);
                        return;
                    }
                }
            }

            if (SearchElapsed >= CreateFallbackSeconds)
            {
                BeginHostFallback();
                return;
            }

            _nextSearchTime = Time.unscaledTime + SearchRetrySeconds;
        }

        void BeginHostFallback()
        {
            State = QueueState.Staging;
            _awaitingHostedMatchmaking = true;
            StatusText = "Opening a new match lobby...";
            OnChanged?.Invoke();
            _lobby.HostMatchmaking(MaxMatchPlayers);
        }

        void OnGameLobbyHosted(CSteamID lobbyId, SessionMode mode)
        {
            if (mode == SessionMode.Matchmaking)
            {
                if (!_awaitingHostedMatchmaking && State == QueueState.Idle)
                    return;

                _awaitingHostedMatchmaking = false;
                State = QueueState.Staging;
                StatusText = "Waiting for players...";
                _party?.PublishTargetLobby(lobbyId, SessionMode.Matchmaking);
                OnChanged?.Invoke();
                return;
            }

            if (mode == SessionMode.CustomMatch && _awaitingHostedCustom)
            {
                _awaitingHostedCustom = false;
                _party?.PublishTargetLobby(lobbyId, SessionMode.CustomMatch);
                OnChanged?.Invoke();
            }
        }

        void OnReturnedToParty()
        {
            _lobbySearchResult?.Cancel();
            _searchInFlight = false;
            _awaitingHostedMatchmaking = false;
            _awaitingHostedCustom = false;
            State = QueueState.Idle;
            SearchElapsed = 0f;
            StatusText = string.Empty;
            _party?.SetPartyState(LobbyMetadataKeys.PartyStateIdle);
            OnChanged?.Invoke();
        }

        void OnLobbyChanged()
        {
            if (_lobby == null)
                return;

            if (State == QueueState.Joining)
            {
                if (_lobby.ActiveMode == SessionMode.Matchmaking && (_lobby.Stage == LobbyStage.Connected || _lobby.Stage == LobbyStage.Hosting))
                {
                    State = QueueState.Staging;
                    StatusText = "In matchmaking lobby.";
                    OnChanged?.Invoke();
                }
                else if (!_lobby.IsActive && _lobby.Problem != LobbyProblem.None)
                {
                    State = QueueState.Idle;
                    SearchElapsed = 0f;
                    StatusText = string.Empty;
                    _party?.SetPartyState(LobbyMetadataKeys.PartyStateIdle);
                    OnChanged?.Invoke();
                }
                return;
            }

            if ((State == QueueState.Staging || State == QueueState.Launching) && !_lobby.IsActive)
            {
                State = QueueState.Idle;
                SearchElapsed = 0f;
                StatusText = string.Empty;
                _party?.SetPartyState(LobbyMetadataKeys.PartyStateIdle);
                OnChanged?.Invoke();
            }
        }

        void OnPartyChanged()
        {
            if (_party == null || _party.IsLeader)
                return;

            if (_party.PartyState == LobbyMetadataKeys.PartyStateIdle
                && (State == QueueState.Joining || State == QueueState.Staging))
            {
                if (_lobby != null && _lobby.IsActive)
                    _lobby.ReturnToParty();
                else
                    OnReturnedToParty();
            }
        }

        void OnFollowTarget(CSteamID targetLobby, SessionMode mode)
        {
            ResolveDependencies();
            if (_lobby == null || !_lobby.Ready || !targetLobby.IsValid())
                return;

            if (mode == SessionMode.Matchmaking)
            {
                State = QueueState.Joining;
                StatusText = "Following party into match...";
                OnChanged?.Invoke();
                _lobby.JoinMatchmakingLobby(targetLobby);
            }
            else
            {
                _lobby.JoinCustomLobby(targetLobby);
            }
        }

        void ResolveDependencies()
        {
            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();
            if (_party == null)
                _party = SteamPartyService.Instance != null ? SteamPartyService.Instance : FindAnyObjectByType<SteamPartyService>();
        }
    }
}
