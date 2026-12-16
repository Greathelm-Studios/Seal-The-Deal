using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using FishNet;
using FishNet.Authenticating;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using Steamworks;
using UnityEngine;

namespace CloseTheDeal.Net
{
    /// <summary>Why hosting, joining or a game ended badly. Kept until the player acts on it (LobbyProblem.None = nothing wrong).</summary>
    public enum LobbyProblem
    {
        None = 0,
        /// <summary>The scene's network setup is broken: nothing can be hosted or joined.</summary>
        NetworkBroken,
        /// <summary>Steam would not create a lobby (detail: Steam's result code).</summary>
        LobbyCreateFailed,
        /// <summary>The lobby no longer exists.</summary>
        GameClosed,
        /// <summary>The lobby is friends-only and the host isn't a friend.</summary>
        FriendsOnly,
        /// <summary>Every seat is taken.</summary>
        Full,
        /// <summary>Steam refused entry for another reason (detail: Steam's response).</summary>
        Refused,
        /// <summary>The host runs another version (detail: theirs).</summary>
        VersionMismatch,
        /// <summary>The host's game could not be reached, or never answered within 15 s.</summary>
        Unreachable,
        /// <summary>The host left or closed the game.</summary>
        HostClosed,
        /// <summary>The host dropped out of the lobby.</summary>
        HostDropped,
        /// <summary>Our link to the host was lost mid-game.</summary>
        ConnectionLost
    }

    /// <summary>Where hosting or joining has got to, for the UI's waiting screen.</summary>
    public enum LobbyStage
    {
        /// <summary>Not hosting or joining.</summary>
        Idle = 0,
        /// <summary>Asking Steam for a lobby.</summary>
        CreatingLobby,
        /// <summary>Hosting (server up).</summary>
        Hosting,
        /// <summary>Entering a friend's Steam lobby.</summary>
        JoiningSteam,
        /// <summary>Connecting to the host's game (the 15 s clock runs).</summary>
        Connecting,
        /// <summary>Connected to the host; waiting for the game to put us in.</summary>
        Connected
    }

    /// <summary>A Steam friend's active Seal the Deal lobby.</summary>
    public readonly struct FriendLobby
    {
        public readonly CSteamID LobbyId;
        public readonly CSteamID FriendId;
        public readonly string FriendName;

        public FriendLobby(CSteamID lobbyId, CSteamID friendId, string friendName)
        {
            LobbyId = lobbyId;
            FriendId = friendId;
            FriendName = string.IsNullOrEmpty(friendName) ? "Friend" : friendName;
        }
    }

    /// <summary>Manages Steam lobbies, rich presence, and FishNet Multipass transport selection.</summary>
    [DisallowMultipleComponent]
    public sealed class SteamLobby : MonoBehaviour
    {
        [Tooltip("How many players one lobby holds, host included. 8 = two teams of up to 4.")]
        [SerializeField] int _maxPlayers = 8;

        [Tooltip("Tick to ignore Steam and connect directly on this PC, for testing an editor against a build. Off for anything a friend joins.")]
        [SerializeField] bool _forceLocalTestMode;

        /// <summary>Human-readable state for the menu. Raised only when something changes.</summary>
        public event Action<string> OnStatus;

        /// <summary>Raised whenever the lobby's membership or our connection changes, so UI can re-read state.</summary>
        public event Action OnChanged;

        /// <summary>Raised when a room code lookup fails (invalid length, not found, or Steam IO failure).</summary>
        public event Action<string> OnCodeSearchFailed;

        /// <summary>Raised when a custom or matchmaking game lobby is hosted (CSteamID.Nil in local mode).</summary>
        public event Action<CSteamID, SessionMode> OnGameLobbyHosted;

        /// <summary>Raised when leaving a match lobby back to the persistent party.</summary>
        public event Action OnReturnedToParty;

        public SessionMode ActiveMode { get; private set; }

        public bool InPreMatchUi { get; private set; }

        public CSteamID LobbyId { get; private set; } = CSteamID.Nil;

        public string RoomCode { get; private set; } = string.Empty;

        public bool SearchingCode { get; private set; }

        /// <summary>True when connecting directly on this PC instead of through Steam.</summary>
        public bool LocalMode { get; private set; }

        /// <summary>False until Start has decided the mode, or if the network setup is broken.</summary>
        public bool Ready { get; private set; }

        /// <summary>Game version string shared across lobby metadata and connection authentication.</summary>
        public static string GameVersion => Application.version;

        public bool InLobby => LobbyId.IsValid();

        /// <summary>True when hosting, joining, or joined via either transport.</summary>
        public bool IsActive => _creatingLobby || _joiningSteam || _joined || InLobby
            || (_net != null && (_net.ServerManager.Started || _net.ClientManager.Started));

        public bool IsHosting => _net != null && _net.ServerManager.Started;

        public bool IsLobbyOwner => InLobby && SteamMatchmaking.GetLobbyOwner(LobbyId) == SteamService.LocalId;

        public int MaxPlayers => _maxPlayers;

        /// <summary>Players in the Steam lobby or connected to this session.</summary>
        public int PlayerCount
        {
            get
            {
                if (InLobby)
                    return SteamMatchmaking.GetNumLobbyMembers(LobbyId);
                if (IsHosting)
                    return _net.ServerManager.Clients.Count;
                return _net != null && _net.ClientManager.Started ? _net.ClientManager.Clients.Count : 0;
            }
        }

        /// <summary>What went wrong last, kept until the player acts on it (ClearProblem) or starts something new.</summary>
        public LobbyProblem Problem { get; private set; }

        /// <summary>The words that go with the problem (Steam's code, the host's version); may be empty.</summary>
        public string ProblemDetail { get; private set; } = string.Empty;

        /// <summary>The host's name as it was when the problem happened ("the host" when unknown).</summary>
        public string ProblemHost { get; private set; } = "the host";

        /// <summary>Where hosting or joining has got to.</summary>
        public LobbyStage Stage
        {
            get
            {
                if (_creatingLobby)
                    return LobbyStage.CreatingLobby;
                if (IsHosting)
                    return LobbyStage.Hosting;
                if (_joined)
                    return _connected ? LobbyStage.Connected : LobbyStage.Connecting;
                return _joiningSteam ? LobbyStage.JoiningSteam : LobbyStage.Idle;
            }
        }

        /// <summary>While connecting: seconds since it started and how long it waits before giving up (honest progress).</summary>
        public float ConnectElapsed => _connectDeadline < 0f ? 0f : ConnectTimeoutSeconds - (_connectDeadline - Time.unscaledTime);

        public float ConnectTimeout => ConnectTimeoutSeconds;

        /// <summary>The host's name for the waiting screen ("the host" when unknown, the PC's game in local mode).</summary>
        public string HostDisplayName => HostName();

        /// <summary>True when Try again can repeat the last join (a lobby we tried, or the game on this PC).</summary>
        public bool CanRetryJoin => Ready && !IsActive && (LocalMode ? _lastJoinLocal : _lastLobby.IsValid());

        /// <summary>True when Steam's overlay can open the friends list (not in the Editor or a build started outside Steam).</summary>
        public bool CanOpenFriends => !LocalMode && SteamService.IsReady && SteamUtils.IsOverlayEnabled();

        /// <summary>True when Steam's overlay invite dialog is available.</summary>
        public bool CanInviteViaOverlay => !LocalMode && InLobby && SteamService.IsReady && SteamUtils.IsOverlayEnabled();

        const string HostKey = "host";
        const string HostNameKey = "host_name";
        public const string VersionKey = "ver";
        const string CodeKey = "code";
        const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        const int RoomCodeLength = 6;
        const string ConnectLobbyArg = "+connect_lobby";
        const string LocalArg = "-local";
        const string LocalAddress = "localhost";

        const string ConnectKey = "connect";
        const string GroupKey = "steam_player_group";
        const string GroupSizeKey = "steam_player_group_size";
        const string PresenceStatusKey = "status";

        const float ConnectTimeoutSeconds = 15f;
        const float LocalTimeoutSeconds = 10f;

        NetworkManager _net;
        Multipass _multipass;
        int _transportIndex = -1;
        CSteamID _hostId = CSteamID.Nil;
        float _connectDeadline = -1f;
        bool _joined;
        bool _connected;
        bool _leaving;

        int _matchmakingMaxPlayers = 8;
        bool _creatingLobby;
        CSteamID _abandonedLobby = CSteamID.Nil;
        CSteamID _lastLobby = CSteamID.Nil;
        bool _lastJoinLocal;
        bool _joiningSteam;
        bool _hostClosedLink;
        bool _removedByHost;
        LobbyAuthenticator _auth;
        AuthRejectReason _authRejectReason;
        string _authRejectVersion = string.Empty;
        CallResult<LobbyCreated_t> _lobbyCreateResult;
        CallResult<LobbyEnter_t> _lobbyEnterResult;
        Callback<GameLobbyJoinRequested_t> _joinRequested;
        Callback<GameRichPresenceJoinRequested_t> _presenceJoinRequested;
        Callback<LobbyChatUpdate_t> _lobbyChanged;
        Callback<SteamNetConnectionStatusChangedCallback_t> _linkChanged;
        CallResult<LobbyMatchList_t> _codeSearch;

        void Start()
        {
            _net = InstanceFinder.NetworkManager;
            _multipass = _net != null ? _net.TransportManager.Transport as Multipass : null;
            if (_multipass == null)
            {
                Debug.LogError("[Lobby] The NetworkManager needs a Multipass transport holding FishySteamworks and Tugboat. Run Seal the Deal > Floor Race > Build Scene.");
                SetProblem(LobbyProblem.NetworkBroken, "Multipass");
                Status(BrokenNetworkLine("Network setup is out of date. Run Seal the Deal > Floor Race > Build Scene."));
                return;
            }

            _net.ClientManager.OnClientConnectionState += OnClientConnectionState;
            _net.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            CloseTheDeal.Lobby.LobbyRoster.LocalRemovedByHost += OnRemovedByHost;

            LocalMode = _forceLocalTestMode || HasArg(LocalArg) || !SteamService.IsReady;
            if (!UseTransport(LocalMode))
                return;

            EnsureAuthenticator();
            Ready = true;
            if (LocalMode)
            {
                Status("Ready. Host a game, or join one running on this PC.");
                return;
            }

            _lobbyCreateResult = CallResult<LobbyCreated_t>.Create();
            _lobbyEnterResult = CallResult<LobbyEnter_t>.Create();
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            _presenceJoinRequested = Callback<GameRichPresenceJoinRequested_t>.Create(OnPresenceJoinRequested);
            _lobbyChanged = Callback<LobbyChatUpdate_t>.Create(OnLobbyChanged);
            _linkChanged = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnLinkChanged);
            _codeSearch = CallResult<LobbyMatchList_t>.Create();

            Status("Ready. Host a game, or join a friend from Steam.");
            JoinFromCommandLine();
        }

        void Update()
        {
            if (_connectDeadline < 0f || Time.unscaledTime < _connectDeadline)
                return;

            _connectDeadline = -1f;
            Fail(LobbyProblem.Unreachable, string.Empty, UnreachableReason(HostName()));
        }

        void OnApplicationFocus(bool focused) => SyncBackgroundHost(focused);

        void SyncBackgroundHost(bool focused)
        {
            CloseTheDeal.UI.UiVideo.SetBackgroundHost(IsHosting && !focused);
        }

        void OnApplicationQuit()
        {
            if (!SteamService.IsReady)
                return;

            if (InLobby)
            {
                SteamMatchmaking.LeaveLobby(LobbyId);
                LobbyId = CSteamID.Nil;
            }
            RoomCode = string.Empty;
            CancelCodeSearch();
            SteamFriends.ClearRichPresence();
        }

        void OnDestroy()
        {
            if (SteamService.IsReady && InLobby)
            {
                SteamMatchmaking.LeaveLobby(LobbyId);
                SteamFriends.ClearRichPresence();
                LobbyId = CSteamID.Nil;
            }

            if (_net != null)
            {
                _net.ClientManager.OnClientConnectionState -= OnClientConnectionState;
                _net.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            }
            CloseTheDeal.Lobby.LobbyRoster.LocalRemovedByHost -= OnRemovedByHost;
            if (_auth != null)
            {
                _auth.OnRejected -= OnAuthRejected;
                _auth = null;
            }

            _lobbyCreateResult?.Dispose();
            _lobbyEnterResult?.Dispose();
            _joinRequested?.Dispose();
            _presenceJoinRequested?.Dispose();
            _lobbyChanged?.Dispose();
            _linkChanged?.Dispose();
            _codeSearch?.Dispose();
            RoomCode = string.Empty;
            SearchingCode = false;
            CloseTheDeal.UI.UiVideo.SetBackgroundHost(false);
        }

        public void SetPreMatchUi(bool value)
        {
            if (InPreMatchUi == value)
                return;
            InPreMatchUi = value;
            OnChanged?.Invoke();
        }

        public void Host() => HostCustomMatch();

        /// <summary>Hosts a custom match lobby (opens directly into the 3D reception).</summary>
        public void HostCustomMatch()
        {
            if (!Ready || IsActive)
                return;

            ClearProblem();
            ActiveMode = SessionMode.CustomMatch;
            InPreMatchUi = false;
            if (LocalMode)
            {
                StartHosting();
                Status(HostingStatus());
                OnGameLobbyHosted?.Invoke(CSteamID.Nil, SessionMode.CustomMatch);
                return;
            }

            Status("Opening a lobby on Steam...");
            _creatingLobby = true;
            OnChanged?.Invoke();
            if (_lobbyCreateResult == null)
                _lobbyCreateResult = CallResult<LobbyCreated_t>.Create();
            _lobbyCreateResult.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, _maxPlayers), OnLobbyCreated);
        }

        /// <summary>Hosts a matchmaking staging lobby (enters pre-match UI before launching into the building).</summary>
        public void HostMatchmaking(int maxPlayers = 8)
        {
            if (!Ready || IsActive)
                return;

            ClearProblem();
            ActiveMode = SessionMode.Matchmaking;
            _matchmakingMaxPlayers = Mathf.Clamp(maxPlayers, 2, _maxPlayers);
            InPreMatchUi = true;
            if (LocalMode)
            {
                StartHosting();
                Status(HostingStatus());
                OnGameLobbyHosted?.Invoke(CSteamID.Nil, SessionMode.Matchmaking);
                return;
            }

            Status("Opening a matchmaking lobby on Steam...");
            _creatingLobby = true;
            OnChanged?.Invoke();
            if (_lobbyCreateResult == null)
                _lobbyCreateResult = CallResult<LobbyCreated_t>.Create();
            _lobbyCreateResult.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, _matchmakingMaxPlayers), OnLobbyCreated);
        }

        /// <summary>Updates the active matchmaking lobby's open/in_match state and joinability.</summary>
        public void SetMatchLobbyState(string state, bool joinable)
        {
            if (!IsHosting || LocalMode || !InLobby)
                return;

            SteamMatchmaking.SetLobbyData(LobbyId, LobbyMetadataKeys.MatchStateKey, state ?? string.Empty);
            SteamMatchmaking.SetLobbyJoinable(LobbyId, joinable);
        }

        /// <summary>Drops the current match connection and match lobby while keeping the persistent party alive.</summary>
        public void ReturnToParty()
        {
            Drop("Returned to party.");
            OnReturnedToParty?.Invoke();
        }

        /// <summary>Uppercase ASCII letters/digits only, trimmed to the 6-character room code length.</summary>
        public static string NormalizeRoomCode(string raw)
        {
            if (string.IsNullOrEmpty(raw))
                return string.Empty;

            var buffer = new char[RoomCodeLength];
            int count = 0;
            for (int i = 0; i < raw.Length && count < RoomCodeLength; i++)
            {
                char ch = char.ToUpperInvariant(raw[i]);
                bool ok = (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9');
                if (ok)
                    buffer[count++] = ch;
            }
            return count == 0 ? string.Empty : new string(buffer, 0, count);
        }

        /// <summary>Copies the current lobby's 6-character room code to the system clipboard.</summary>
        public bool CopyRoomCode()
        {
            if (string.IsNullOrEmpty(RoomCode))
                return false;
            GUIUtility.systemCopyBuffer = RoomCode;
            return true;
        }

        /// <summary>Lists Steam friends currently hosting/playing in a valid Seal the Deal lobby.</summary>
        public void GetFriendLobbies(List<FriendLobby> results)
        {
            results.Clear();
            if (LocalMode || !SteamService.IsReady)
                return;

            AppId_t appId = SteamUtils.GetAppID();
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            var seenLobbies = new HashSet<ulong>();
            for (int i = 0; i < count; i++)
            {
                CSteamID friend = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (!SteamFriends.GetFriendGamePlayed(friend, out FriendGameInfo_t info))
                    continue;
                if (info.m_gameID.AppID() != appId || !info.m_steamIDLobby.IsValid())
                    continue;
                if (!seenLobbies.Add(info.m_steamIDLobby.m_SteamID))
                    continue;
                results.Add(new FriendLobby(info.m_steamIDLobby, friend, SteamFriends.GetFriendPersonaName(friend)));
            }
        }

        /// <summary>Joins a specific Steam lobby (e.g. from the in-game friends list).</summary>
        public void JoinSteamLobby(CSteamID lobby)
        {
            if (!Ready || LocalMode || !lobby.IsValid())
                return;
            JoinLobby(lobby);
        }

        /// <summary>Joins a matchmaking Steam lobby and enters pre-match UI.</summary>
        public void JoinMatchmakingLobby(CSteamID lobby)
        {
            if (!Ready || LocalMode || !lobby.IsValid())
                return;
            JoinLobby(lobby, SessionMode.Matchmaking, preMatchUi: true);
        }

        /// <summary>Joins a custom match Steam lobby directly into the 3D reception.</summary>
        public void JoinCustomLobby(CSteamID lobby)
        {
            if (!Ready || LocalMode || !lobby.IsValid())
                return;
            JoinLobby(lobby, SessionMode.CustomMatch, preMatchUi: false);
        }

        /// <summary>Looks up an open Steam lobby by 6-character room code and joins it.</summary>
        public void JoinByCode(string rawCode)
        {
            if (!Ready || LocalMode || IsActive || SearchingCode)
                return;

            string code = NormalizeRoomCode(rawCode);
            if (code.Length != RoomCodeLength)
            {
                OnCodeSearchFailed?.Invoke("Enter the 6-character room code from the host.");
                return;
            }

            if (_codeSearch == null)
                _codeSearch = CallResult<LobbyMatchList_t>.Create();

            SearchingCode = true;
            OnChanged?.Invoke();
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListStringFilter(LobbyMetadataKeys.GameKey, LobbyMetadataKeys.GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(CodeKey, code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(1);
            _codeSearch.Set(SteamMatchmaking.RequestLobbyList(), OnCodeSearchComplete);
        }

        /// <summary>Cancels any in-flight room code lookup.</summary>
        public void CancelCodeSearch()
        {
            if (!SearchingCode)
                return;
            SearchingCode = false;
            _codeSearch?.Cancel();
            OnChanged?.Invoke();
        }

        /// <summary>Local test mode: join the host running on this PC.</summary>
        public void JoinLocal()
        {
            if (!Ready || !LocalMode || IsActive)
                return;

            ClearProblem();
            _lastJoinLocal = true;
            StartClient(LocalAddress);
            Status("Joining the game on this PC...");
        }

        public void Invite()
        {
            if (CanInviteViaOverlay)
                SteamFriends.ActivateGameOverlayInviteDialog(LobbyId);
        }

        public void Leave() => Drop("You left the game.");

        /// <summary>Repeats the last join: the same Steam lobby, or the game on this PC. Refused (false) when there is none.</summary>
        public bool RetryJoin()
        {
            if (!CanRetryJoin)
                return false;
            if (LocalMode)
                JoinLocal();
            else
                JoinLobby(_lastLobby);
            return true;
        }

        /// <summary>The player has read the problem (Back): it is forgotten, and the title's status says the game is ready.</summary>
        public void ClearProblem()
        {
            _authRejectReason = AuthRejectReason.None;
            _authRejectVersion = string.Empty;
            if (Problem == LobbyProblem.None || Problem == LobbyProblem.NetworkBroken)
                return;
            Problem = LobbyProblem.None;
            ProblemDetail = string.Empty;
            OnChanged?.Invoke();
        }

        /// <summary>Opens Steam's friends list in the overlay (to add the host as a friend, or join one).</summary>
        public void OpenFriends()
        {
            if (CanOpenFriends)
                SteamFriends.ActivateGameOverlay("friends");
        }

        void SetProblem(LobbyProblem problem, string detail)
        {
            Problem = problem;
            ProblemDetail = detail ?? string.Empty;
            ProblemHost = HostName();
        }

        void Fail(LobbyProblem problem, string detail, string status)
        {
            SetProblem(problem, detail);
            Drop(status);
        }

        void Drop(string status)
        {
            if (_net == null)
                return;

            _leaving = true;
            _creatingLobby = false;
            _lobbyCreateResult?.Cancel();
            _lobbyEnterResult?.Cancel();
            InPreMatchUi = false;
            _connectDeadline = -1f;
            _joined = false;
            _connected = false;
            _authRejectReason = AuthRejectReason.None;
            _authRejectVersion = string.Empty;
            if (_joiningSteam && _lastLobby.IsValid() && !InLobby)
                _abandonedLobby = _lastLobby; // Steam may still answer the join: that answer is ignored (and left)
            _joiningSteam = false;

            // Started is false while still connecting, and that attempt must stop too.
            if (_net.ClientManager.Started || (_multipass != null && _multipass.GetConnectionState(false) != LocalConnectionState.Stopped))
                _net.ClientManager.StopConnection();
            if (_net.ServerManager.Started)
                _multipass.StopServerConnection(true, _transportIndex);

            if (InLobby)
                SteamMatchmaking.LeaveLobby(LobbyId);
            if (SteamService.IsReady)
                SteamFriends.ClearRichPresence();

            LobbyId = CSteamID.Nil;
            RoomCode = string.Empty;
            _hostId = CSteamID.Nil;
            CancelCodeSearch();
            SyncBackgroundHost(Application.isFocused);
            _leaving = false;
            Status(status);
            OnChanged?.Invoke();
        }

        bool UseTransport(bool local)
        {
            Transport transport = local
                ? _multipass.GetTransport<FishNet.Transporting.Tugboat.Tugboat>()
                : _multipass.GetTransport<global::FishySteamworks.FishySteamworks>();

            if (transport == null)
            {
                string missing = local ? "Tugboat" : "FishySteamworks";
                Debug.LogError($"[Lobby] Multipass has no {missing}. Run Seal the Deal > Floor Race > Build Scene.");
                SetProblem(LobbyProblem.NetworkBroken, missing);
                Status(BrokenNetworkLine($"Network setup is missing {missing}. Run Seal the Deal > Floor Race > Build Scene."));
                return false;
            }

            if (transport is FishNet.Transporting.Tugboat.Tugboat tugboat)
            {
                tugboat.SetTimeout(LocalTimeoutSeconds, asServer: true);
                tugboat.SetTimeout(LocalTimeoutSeconds, asServer: false);
            }
            _transportIndex = transport.Index;
            _multipass.SetClientTransport(_transportIndex);
            return true;
        }

        void OnRemovedByHost() => _removedByHost = true;

        void StartHosting()
        {
            EnsureAuthenticator();
            _removedByHost = false;
            _multipass.StartConnection(true, _transportIndex);
            // FishySteamworks excludes the host client from its cap; Tugboat includes it.
            int cap = ActiveMode == SessionMode.Matchmaking ? Mathf.Clamp(_matchmakingMaxPlayers, 2, _maxPlayers) : _maxPlayers;
            _multipass.SetMaximumClients(LocalMode ? cap : cap - 1, _transportIndex);
            _net.ClientManager.StartConnection();
            SyncBackgroundHost(Application.isFocused);
            OnChanged?.Invoke();
        }

        void StartClient(string address)
        {
            EnsureAuthenticator();
            _joined = true;
            _connected = false;
            _hostClosedLink = false;
            _removedByHost = false;
            _authRejectReason = AuthRejectReason.None;
            _authRejectVersion = string.Empty;
            _connectDeadline = Time.unscaledTime + ConnectTimeoutSeconds;
            _multipass.SetClientAddress(address, _transportIndex);
            _net.ClientManager.StartConnection();
            SyncBackgroundHost(Application.isFocused);
            OnChanged?.Invoke();
        }

        void EnsureAuthenticator()
        {
            if (_net == null)
                return;

            Authenticator existing = _net.ServerManager.GetAuthenticator();
            if (existing != null)
            {
                if (existing is LobbyAuthenticator lobbyAuth)
                    BindAuthenticator(lobbyAuth);
                return;
            }

            LobbyAuthenticator auth = _net.GetComponent<LobbyAuthenticator>();
            if (auth == null)
                auth = _net.gameObject.AddComponent<LobbyAuthenticator>();

            BindAuthenticator(auth);
            _net.ServerManager.SetAuthenticator(auth);
        }

        void BindAuthenticator(LobbyAuthenticator auth)
        {
            if (_auth == auth)
            {
                auth.Bind(this);
                return;
            }

            if (_auth != null)
                _auth.OnRejected -= OnAuthRejected;

            _auth = auth;
            _auth.Bind(this);
            _auth.OnRejected += OnAuthRejected;
        }

        void OnAuthRejected(AuthRejectReason reason, string hostVersion)
        {
            _authRejectReason = reason;
            _authRejectVersion = hostVersion ?? string.Empty;
        }

        void OnLobbyCreated(LobbyCreated_t cb, bool ioFailure)
        {
            // False when the player left while Steam was still creating it: leave that lobby.
            bool wanted = _creatingLobby;
            _creatingLobby = false;
            if (ioFailure || cb.m_eResult != EResult.k_EResultOK)
            {
                if (wanted)
                {
                    string detail = ioFailure ? "IOFailure" : cb.m_eResult.ToString();
                    SetProblem(LobbyProblem.LobbyCreateFailed, detail);
                    Status("Steam could not open a lobby. Check that Steam is online, then host again.");
                }
                OnChanged?.Invoke();
                return;
            }

            if (!wanted)
            {
                _abandonedLobby = new CSteamID(cb.m_ulSteamIDLobby);
                SteamMatchmaking.LeaveLobby(_abandonedLobby);
                // Steam may have delivered this lobby's enter callback first.
                if (LobbyId == _abandonedLobby)
                {
                    LobbyId = CSteamID.Nil;
                    _hostId = CSteamID.Nil;
                    SteamFriends.ClearRichPresence();
                    OnChanged?.Invoke();
                }
                return;
            }

            LobbyId = new CSteamID(cb.m_ulSteamIDLobby);
            RoomCode = GenerateRoomCode();
            SteamMatchmaking.SetLobbyData(LobbyId, HostKey, SteamService.LocalId.ToString());
            SteamMatchmaking.SetLobbyData(LobbyId, HostNameKey, SteamService.LocalName);
            SteamMatchmaking.SetLobbyData(LobbyId, VersionKey, GameVersion);
            SteamMatchmaking.SetLobbyData(LobbyId, CodeKey, RoomCode);
            SteamMatchmaking.SetLobbyData(LobbyId, LobbyMetadataKeys.GameKey, LobbyMetadataKeys.GameValue);
            if (ActiveMode == SessionMode.Matchmaking)
            {
                SteamMatchmaking.SetLobbyData(LobbyId, LobbyMetadataKeys.KindKey, LobbyMetadataKeys.KindMatchmaking);
                SteamMatchmaking.SetLobbyData(LobbyId, LobbyMetadataKeys.MatchStateKey, LobbyMetadataKeys.MatchStateOpen);
            }
            else
            {
                SteamMatchmaking.SetLobbyData(LobbyId, LobbyMetadataKeys.KindKey, LobbyMetadataKeys.KindCustom);
            }

            StartHosting();
            Status(HostingStatus());
            OnGameLobbyHosted?.Invoke(LobbyId, ActiveMode);
        }

        static string GenerateRoomCode()
        {
            byte[] bytes = new byte[RoomCodeLength];
            RandomNumberGenerator.Fill(bytes);
            var chars = new char[RoomCodeLength];
            for (int i = 0; i < RoomCodeLength; i++)
                chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
            return new string(chars);
        }

        void OnCodeSearchComplete(LobbyMatchList_t cb, bool ioFailure)
        {
            SearchingCode = false;
            if (ioFailure)
            {
                OnChanged?.Invoke();
                OnCodeSearchFailed?.Invoke("Couldn't reach Steam to look up that code. Try again.");
                return;
            }

            if (cb.m_nLobbiesMatching == 0)
            {
                OnChanged?.Invoke();
                OnCodeSearchFailed?.Invoke("No open game matches that code. Check the letters and try again.");
                return;
            }

            CSteamID found = SteamMatchmaking.GetLobbyByIndex(0);
            OnChanged?.Invoke();
            JoinLobby(found);
        }

        void OnLobbyEntered(LobbyEnter_t cb, bool ioFailure)
        {
            if (cb.m_ulSteamIDLobby == _abandonedLobby.m_SteamID)
            {
                if (!ioFailure && (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                    SteamMatchmaking.LeaveLobby(_abandonedLobby);
                return;
            }

            var response = (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse;
            if (ioFailure || response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                _joiningSteam = false;
                _hostId = CSteamID.Nil;
                SetProblem(ioFailure ? LobbyProblem.Refused : ProblemFor(response), ioFailure ? "IOFailure" : response.ToString());
                Status(ioFailure ? "Unable to join. Steam did not respond." : JoinFailureReason(response));
                OnChanged?.Invoke();
                return;
            }

            CSteamID enteredId = new CSteamID(cb.m_ulSteamIDLobby);
            string kind = SteamMatchmaking.GetLobbyData(enteredId, LobbyMetadataKeys.KindKey);
            if (kind == LobbyMetadataKeys.KindParty)
            {
                // Party lobbies stay owned by SteamPartyService without starting a FishNet match connection.
                _joiningSteam = false;
                SteamPartyService.Instance?.AdoptEnteredPartyLobby(enteredId);
                OnChanged?.Invoke();
                return;
            }

            if (kind == LobbyMetadataKeys.KindMatchmaking)
            {
                ActiveMode = SessionMode.Matchmaking;
                InPreMatchUi = true;
            }
            else
            {
                ActiveMode = SessionMode.CustomMatch;
                InPreMatchUi = false;
            }

            LobbyId = enteredId;
            _hostId = ReadHostId();
            string code = SteamMatchmaking.GetLobbyData(LobbyId, CodeKey);
            if (!string.IsNullOrEmpty(code))
                RoomCode = code;

            // Steam raises this for the host as well; the host is already connected to itself.
            if (IsLobbyOwner)
            {
                PublishPresence();
                OnChanged?.Invoke();
                return;
            }

            string theirs = SteamMatchmaking.GetLobbyData(LobbyId, VersionKey);
            if (theirs != GameVersion)
            {
                string host = HostName();
                SteamMatchmaking.LeaveLobby(LobbyId);
                LobbyId = CSteamID.Nil;
                SetProblem(LobbyProblem.VersionMismatch, theirs ?? string.Empty);
                ProblemHost = host;
                _hostId = CSteamID.Nil;
                _joiningSteam = false;
                Status(VersionMismatchReason(host, theirs));
                OnChanged?.Invoke();
                return;
            }

            PublishPresence();
            _joiningSteam = false;
            StartClient(_hostId.m_SteamID.ToString());
            Status($"Connecting to {HostName()}'s game...");
        }

        void OnJoinRequested(GameLobbyJoinRequested_t cb)
        {
            JoinLobby(cb.m_steamIDLobby);
        }

        void OnPresenceJoinRequested(GameRichPresenceJoinRequested_t cb)
        {
            if (TryParseConnectLobby(cb.m_rgchConnect.Split(' '), out CSteamID lobby))
                JoinLobby(lobby);
        }

        void JoinLobby(CSteamID lobby) => JoinLobby(lobby, SessionMode.CustomMatch, preMatchUi: false);

        void JoinLobby(CSteamID lobby, SessionMode mode, bool preMatchUi)
        {
            if (IsActive)
                Leave();

            ClearProblem();
            ActiveMode = mode;
            InPreMatchUi = preMatchUi;
            if (_abandonedLobby == lobby)
                _abandonedLobby = CSteamID.Nil; // joining it again on purpose
            _lastLobby = lobby;
            _lastJoinLocal = false;
            _joiningSteam = true;
            Status("Joining from Steam...");
            OnChanged?.Invoke();
            if (_lobbyEnterResult == null)
                _lobbyEnterResult = CallResult<LobbyEnter_t>.Create();
            _lobbyEnterResult.Set(SteamMatchmaking.JoinLobby(lobby), OnLobbyEntered);
        }

        void OnLobbyChanged(LobbyChatUpdate_t cb)
        {
            if (cb.m_ulSteamIDLobby != LobbyId.m_SteamID)
                return;

            uint change = cb.m_rgfChatMemberStateChange;
            bool hostGone = !IsHosting
                && cb.m_ulSteamIDUserChanged == _hostId.m_SteamID
                && (change & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) == 0;
            if (hostGone)
            {
                bool closed = (change & (uint)EChatMemberStateChange.k_EChatMemberStateChangeLeft) != 0;
                string host = HostName();
                if (closed)
                    Fail(LobbyProblem.HostClosed, string.Empty, $"{host} closed the game. The run has ended.");
                else
                    Fail(LobbyProblem.HostDropped, string.Empty, $"Lost {host}'s game. Their connection dropped.");
                return;
            }

            PublishPresence();
            OnChanged?.Invoke();
        }

        void OnLinkChanged(SteamNetConnectionStatusChangedCallback_t cb)
        {
            if (IsHosting)
                return;
            if (!_hostId.IsValid() || cb.m_info.m_identityRemote.GetSteamID() != _hostId)
                return;

            ESteamNetworkingConnectionState state = cb.m_info.m_eState;
            if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer)
                _hostClosedLink = true;
            else if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
                _hostClosedLink = false;
        }

        CSteamID ReadHostId()
        {
            string hostId = SteamMatchmaking.GetLobbyData(LobbyId, HostKey);
            if (ulong.TryParse(hostId, out ulong id))
                return new CSteamID(id);
            return SteamMatchmaking.GetLobbyOwner(LobbyId);
        }

        void PublishPresence()
        {
            if (!InLobby || LocalMode)
                return;

            string lobby = LobbyId.m_SteamID.ToString();
            SteamFriends.SetRichPresence(ConnectKey, ConnectLobbyArg + " " + lobby);
            SteamFriends.SetRichPresence(GroupKey, lobby);
            SteamFriends.SetRichPresence(GroupSizeKey, PlayerCount.ToString());
            SteamFriends.SetRichPresence(PresenceStatusKey, $"In {HostName()}'s lobby ({PlayerCount}/{_maxPlayers})");
        }

        static string JoinFailureReason(EChatRoomEnterResponse response)
        {
            switch (response)
            {
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist:
                    return "Unable to join. That game has closed.";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed:
                    return "Unable to join. The lobby is friends-only: add the host as a Steam friend first.";
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseFull:
                    return "Unable to join. The game is full.";
                default:
                    return $"Unable to join. Steam refused the request ({response}). Try again.";
            }
        }

        static LobbyProblem ProblemFor(EChatRoomEnterResponse response)
        {
            switch (response)
            {
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist: return LobbyProblem.GameClosed;
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed: return LobbyProblem.FriendsOnly;
                case EChatRoomEnterResponse.k_EChatRoomEnterResponseFull: return LobbyProblem.Full;
                default: return LobbyProblem.Refused;
            }
        }

        static string BrokenNetworkLine(string forTeam) =>
            Application.isEditor || Debug.isDebugBuild ? forTeam : "Unable to start the network. Restart the game.";

        static string VersionMismatchReason(string host, string theirs)
        {
            string theirVersion = string.IsNullOrEmpty(theirs) ? "an older version" : "version " + theirs;
            return $"Unable to join. {host} is on {theirVersion}, you are on version {GameVersion}. Whoever is behind needs to update.";
        }

        static string UnreachableReason(string host)
        {
            return $"Unable to reach {host}'s game. They may have left. Try joining again.";
        }

        void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Started:
                    _connected = true;
                    _connectDeadline = -1f;
                    Status(ConnectedStatus());
                    break;
                case LocalConnectionState.Stopped:
                    // Our own Leave stops the client too; only an uninvited stop is news.
                    if (!_leaving && _joined && !_net.ServerManager.Started)
                    {
                        if (_removedByHost)
                        {
                            _removedByHost = false;
                            ClearProblem();
                            Drop("The host removed you from the lobby.");
                            return;
                        }
                        string host = HostName();
                        if (_authRejectReason != AuthRejectReason.None)
                        {
                            AuthRejectReason reason = _authRejectReason;
                            string hostVersion = _authRejectVersion;
                            _authRejectReason = AuthRejectReason.None;
                            _authRejectVersion = string.Empty;
                            HandleAuthRejection(host, reason, hostVersion);
                            return;
                        }
                        Fail(StoppedProblem(), string.Empty, StoppedReason(host));
                        return;
                    }
                    break;
            }

            OnChanged?.Invoke();
        }

        void HandleAuthRejection(string host, AuthRejectReason reason, string hostVersion)
        {
            switch (reason)
            {
                case AuthRejectReason.VersionMismatch:
                    Fail(LobbyProblem.VersionMismatch, hostVersion, VersionMismatchReason(host, hostVersion));
                    break;
                case AuthRejectReason.NotInLobby:
                    Fail(LobbyProblem.Refused, "Not in lobby", $"Unable to join {host}'s game. You are not in their Steam lobby.");
                    break;
                case AuthRejectReason.TimedOut:
                    Fail(LobbyProblem.Unreachable, string.Empty, UnreachableReason(host));
                    break;
                default:
                    Fail(LobbyProblem.Refused, reason.ToString(), $"Unable to join {host}'s game.");
                    break;
            }
        }

        void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            OnChanged?.Invoke();
        }

        string StoppedReason(string host)
        {
            if (!_connected)
                return UnreachableReason(host);
            if (_hostClosedLink)
                return $"{host} closed the game. The run has ended.";
            return $"Lost the connection to {host}'s game.";
        }

        LobbyProblem StoppedProblem()
        {
            if (!_connected)
                return LobbyProblem.Unreachable;
            return _hostClosedLink ? LobbyProblem.HostClosed : LobbyProblem.ConnectionLost;
        }

        string ConnectedStatus()
        {
            if (_net.ServerManager.Started)
                return HostingStatus();

            return LocalMode ? "Connected to the game on this PC." : $"Connected to {HostName()}'s game.";
        }

        string HostingStatus()
        {
            return LocalMode
                ? "Hosting on this PC. Start a second copy and choose Join on this PC."
                : "Hosting. Invite friends, or they can choose Join Game on your name in Steam.";
        }

        void JoinFromCommandLine()
        {
            if (TryParseConnectLobby(Environment.GetCommandLineArgs(), out CSteamID lobby))
                JoinLobby(lobby);
        }

        static bool TryParseConnectLobby(string[] args, out CSteamID lobby)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != ConnectLobbyArg || !ulong.TryParse(args[i + 1], out ulong id))
                    continue;

                lobby = new CSteamID(id);
                return true;
            }

            lobby = CSteamID.Nil;
            return false;
        }

        static bool HasArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        string HostName()
        {
            if (!_hostId.IsValid())
                return "the host";

            return SteamFriends.GetFriendPersonaName(_hostId);
        }

        /// <summary>The last status line, for UI that opens after it was said.</summary>
        public string StatusText { get; private set; } = string.Empty;

        void Status(string text)
        {
            StatusText = text;
            Debug.Log("[Lobby] " + text);
            OnStatus?.Invoke(text);
        }
    }
}
