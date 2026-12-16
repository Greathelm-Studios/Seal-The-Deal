using System;
using System.Collections.Generic;
using CloseTheDeal.Net;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace CloseTheDeal.MatchMode
{
    /// <summary>Lifecycle phase of a matchmaking session before, during, and after a match.</summary>
    public enum MatchmakingPhase : byte
    {
        Idle = 0,
        WaitingForPlayers = 1,
        Countdown = 2,
        InMatch = 3,
        ReturningToParty = 4
    }

    /// <summary>Host-synced matchmaking state snapshot.</summary>
    public struct MatchmakingSnapshot : IEquatable<MatchmakingSnapshot>
    {
        public SessionMode Mode;
        public MatchmakingPhase Phase;
        public uint CountdownEndTick;
        public byte MinPlayers;
        public byte MaxPlayers;

        public bool Equals(MatchmakingSnapshot other)
        {
            return Mode == other.Mode
                && Phase == other.Phase
                && CountdownEndTick == other.CountdownEndTick
                && MinPlayers == other.MinPlayers
                && MaxPlayers == other.MaxPlayers;
        }

        public override bool Equals(object obj) => obj is MatchmakingSnapshot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((byte)Mode, (byte)Phase, CountdownEndTick, MinPlayers, MaxPlayers);

        public static bool operator ==(MatchmakingSnapshot left, MatchmakingSnapshot right) => left.Equals(right);
        public static bool operator !=(MatchmakingSnapshot left, MatchmakingSnapshot right) => !left.Equals(right);
    }

    /// <summary>One player seated in the pre-match matchmaking staging list.</summary>
    public struct MatchmakingSlot : IEquatable<MatchmakingSlot>
    {
        public int ClientId;
        public string Name;
        public byte Firm;
        public ulong PartyHash;

        public bool Equals(MatchmakingSlot other)
        {
            return ClientId == other.ClientId
                && string.Equals(Name, other.Name, StringComparison.Ordinal)
                && Firm == other.Firm
                && PartyHash == other.PartyHash;
        }

        public override bool Equals(object obj) => obj is MatchmakingSlot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ClientId, StringComparer.Ordinal.GetHashCode(Name ?? string.Empty), Firm, PartyHash);

        public static bool operator ==(MatchmakingSlot left, MatchmakingSlot right) => left.Equals(right);
        public static bool operator !=(MatchmakingSlot left, MatchmakingSlot right) => !left.Equals(right);
    }

    /// <summary>Host-authoritative pre-match staging, firm assignment, countdown, and party return for matchmaking sessions.</summary>
    [DisallowMultipleComponent]
    public sealed class MatchmakingSession : NetworkBehaviour
    {
        const int MaxPerFirm = 4;
        const byte DefaultMinPlayers = 2;
        const byte DefaultMaxPlayers = 8;
        const float DefaultStartCountdownSeconds = 20f;
        const float DefaultFullLobbyCountdownSeconds = 10f;
        const float HostReturnDelaySeconds = 0.25f;

        public static MatchmakingSession Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        readonly SyncVar<MatchmakingSnapshot> _snapshot = new();
        readonly SyncList<MatchmakingSlot> _slots = new();
        readonly Dictionary<int, int> _firmMapBuffer = new(8);
        readonly Dictionary<int, string> _pendingNames = new(8);

        SteamLobby _lobby;
        LobbyAuthenticator _auth;
        bool _clientSubscribed;
        bool _serverSubscribed;
        float _hostReturnAt = -1f;

        /// <summary>Raised on clients whenever the snapshot or slot list changes.</summary>
        public event Action OnChanged;

        /// <summary>Raised on each machine right as it returns to its party lobby.</summary>
        public event Action OnReturningToParty;

        public bool IsMatchmakingActive => _snapshot.Value.Mode == SessionMode.Matchmaking && _snapshot.Value.Phase != MatchmakingPhase.Idle;

        public bool IsPreMatchStaging => IsMatchmakingActive && (_snapshot.Value.Phase == MatchmakingPhase.WaitingForPlayers || _snapshot.Value.Phase == MatchmakingPhase.Countdown);

        public MatchmakingSnapshot Snapshot => _snapshot.Value;

        public IReadOnlyList<MatchmakingSlot> Slots => _slots;

        /// <summary>Seconds remaining in the pre-match countdown, computed locally from tick delta.</summary>
        public float CountdownSecondsRemaining()
        {
            MatchmakingSnapshot snap = _snapshot.Value;
            if (snap.Phase != MatchmakingPhase.Countdown || TimeManager == null)
                return 0f;
            return snap.CountdownEndTick > TimeManager.Tick
                ? (float)((snap.CountdownEndTick - TimeManager.Tick) * TimeManager.TickDelta)
                : 0f;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            UnsubscribeClient();
            UnsubscribeServer();
            if (Instance == this)
                Instance = null;
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            Instance = this;
            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            if (Instance == this)
                Instance = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();
            if (NetworkManager != null)
                _auth = NetworkManager.ServerManager.GetAuthenticator() as LobbyAuthenticator ?? FindAnyObjectByType<LobbyAuthenticator>();

            _pendingNames.Clear();
            _hostReturnAt = -1f;

            if (_lobby == null || _lobby.ActiveMode != SessionMode.Matchmaking)
            {
                _snapshot.Value = new MatchmakingSnapshot { Mode = SessionMode.CustomMatch, Phase = MatchmakingPhase.Idle };
                _slots.Clear();
                return;
            }

            SteamMatchmakingService mm = SteamMatchmakingService.Instance;
            byte minPlayers = mm != null ? (byte)Mathf.Clamp(mm.MinPlayersToStart, 1, DefaultMaxPlayers) : DefaultMinPlayers;
            byte maxPlayers = mm != null ? (byte)Mathf.Clamp(mm.MaxMatchPlayers, minPlayers, DefaultMaxPlayers) : DefaultMaxPlayers;

            _slots.Clear();
            _snapshot.Value = new MatchmakingSnapshot
            {
                Mode = SessionMode.Matchmaking,
                Phase = MatchmakingPhase.WaitingForPlayers,
                MinPlayers = minPlayers,
                MaxPlayers = maxPlayers
            };

            SubscribeServer();

            foreach (NetworkConnection conn in ServerManager.Clients.Values)
            {
                if (conn.IsAuthenticated)
                    ServerAddSlot(conn);
            }
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            UnsubscribeServer();
            _pendingNames.Clear();
            _hostReturnAt = -1f;
            _slots.Clear();
            _snapshot.Value = default;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();

            SubscribeClient();
            _lobby?.SetPreMatchUi(IsPreMatchStaging);

            string localName = SteamService.IsReady ? SteamService.LocalName : string.Empty;
            CmdRegisterName(localName);
            OnChanged?.Invoke();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            UnsubscribeClient();
            _lobby?.SetPreMatchUi(false);
        }

        void SubscribeServer()
        {
            if (_serverSubscribed || ServerManager == null)
                return;
            _serverSubscribed = true;
            ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            ServerManager.OnAuthenticationResult += OnAuthenticationResult;
        }

        void UnsubscribeServer()
        {
            if (!_serverSubscribed)
                return;
            _serverSubscribed = false;
            if (ServerManager != null)
            {
                ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
                ServerManager.OnAuthenticationResult -= OnAuthenticationResult;
            }
        }

        void SubscribeClient()
        {
            if (_clientSubscribed)
                return;
            _clientSubscribed = true;
            _snapshot.OnChange += OnSnapshotChanged;
            _slots.OnChange += OnSlotsChanged;
        }

        void UnsubscribeClient()
        {
            if (!_clientSubscribed)
                return;
            _clientSubscribed = false;
            _snapshot.OnChange -= OnSnapshotChanged;
            _slots.OnChange -= OnSlotsChanged;
        }

        void OnSnapshotChanged(MatchmakingSnapshot previous, MatchmakingSnapshot next, bool asServer)
        {
            if (asServer)
                return;
            _lobby?.SetPreMatchUi(IsPreMatchStaging);
            OnChanged?.Invoke();
        }

        void OnSlotsChanged(SyncListOperation op, int index, MatchmakingSlot oldItem, MatchmakingSlot newItem, bool asServer)
        {
            if (asServer)
                return;
            OnChanged?.Invoke();
        }

        void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Started)
            {
                if (conn.IsAuthenticated)
                    ServerAddSlot(conn);
                return;
            }

            if (args.ConnectionState == RemoteConnectionState.Stopped && conn != null)
            {
                _pendingNames.Remove(conn.ClientId);
                ServerRemoveSlot(conn.ClientId);
            }
        }

        void OnAuthenticationResult(NetworkConnection conn, bool passed)
        {
            if (passed)
                ServerAddSlot(conn);
        }

        void ServerAddSlot(NetworkConnection conn)
        {
            if (conn == null || !conn.IsValid || !conn.IsAuthenticated || IndexOf(conn.ClientId) >= 0)
                return;

            ulong partyHash = 0;
            if (_auth != null)
                _auth.TryGetPartyHash(conn.ClientId, out partyHash);

            byte firm = AssignFirm(partyHash);
            string displayName = _pendingNames.Remove(conn.ClientId, out string pending) && !string.IsNullOrWhiteSpace(pending)
                ? pending
                : "Player " + conn.ClientId;

            _slots.Add(new MatchmakingSlot
            {
                ClientId = conn.ClientId,
                Name = displayName,
                Firm = firm,
                PartyHash = partyHash
            });
        }

        void ServerRemoveSlot(int clientId)
        {
            int index = IndexOf(clientId);
            if (index >= 0)
                _slots.RemoveAt(index);
        }

        int IndexOf(int clientId)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].ClientId == clientId)
                    return i;
            }
            return -1;
        }

        byte AssignFirm(ulong partyHash)
        {
            int firm0 = 0;
            int firm1 = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Firm == 0)
                    firm0++;
                else if (_slots[i].Firm == 1)
                    firm1++;
            }

            if (partyHash != 0)
            {
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].PartyHash != partyHash)
                        continue;
                    byte partyFirm = _slots[i].Firm;
                    int count = partyFirm == 0 ? firm0 : firm1;
                    if (count < MaxPerFirm)
                        return partyFirm;
                    break;
                }
            }

            return firm0 <= firm1 ? (byte)0 : (byte)1;
        }

        [ServerRpc(RequireOwnership = false)]
        void CmdRegisterName(string displayName, NetworkConnection sender = null)
        {
            if (sender == null || !sender.IsValid || !sender.IsAuthenticated)
                return;

            string resolved = string.IsNullOrWhiteSpace(displayName) ? "Player " + sender.ClientId : displayName.Trim();
            int index = IndexOf(sender.ClientId);
            if (index < 0)
            {
                _pendingNames[sender.ClientId] = resolved;
                return;
            }

            MatchmakingSlot slot = _slots[index];
            if (string.Equals(slot.Name, resolved, StringComparison.Ordinal))
                return;
            slot.Name = resolved;
            _slots[index] = slot;
        }

        void Update()
        {
            if (!IsServerStarted)
                return;

            if (_hostReturnAt >= 0f && Time.unscaledTime >= _hostReturnAt)
            {
                _hostReturnAt = -1f;
                FinishHostReturnToParty();
                return;
            }

            MatchmakingSnapshot snap = _snapshot.Value;
            if (snap.Mode != SessionMode.Matchmaking || TimeManager == null)
                return;

            if (snap.Phase == MatchmakingPhase.WaitingForPlayers)
            {
                if (_slots.Count >= snap.MinPlayers)
                {
                    float seconds = GetCountdownSeconds(_slots.Count >= snap.MaxPlayers);
                    snap.Phase = MatchmakingPhase.Countdown;
                    snap.CountdownEndTick = TimeManager.Tick + SecondsToTicks(seconds);
                    _snapshot.Value = snap;
                }
                return;
            }

            if (snap.Phase != MatchmakingPhase.Countdown)
                return;

            if (_slots.Count < snap.MinPlayers)
            {
                snap.Phase = MatchmakingPhase.WaitingForPlayers;
                snap.CountdownEndTick = 0;
                _snapshot.Value = snap;
                return;
            }

            if (_slots.Count >= snap.MaxPlayers)
            {
                uint cappedEndTick = TimeManager.Tick + SecondsToTicks(GetCountdownSeconds(true));
                if (snap.CountdownEndTick > cappedEndTick)
                {
                    snap.CountdownEndTick = cappedEndTick;
                    _snapshot.Value = snap;
                }
            }

            if (TimeManager.Tick >= snap.CountdownEndTick)
                ServerLaunchMatch();
        }

        static float GetCountdownSeconds(bool fullLobby)
        {
            SteamMatchmakingService mm = SteamMatchmakingService.Instance;
            if (mm == null)
                return fullLobby ? DefaultFullLobbyCountdownSeconds : DefaultStartCountdownSeconds;
            return fullLobby ? mm.FullLobbyCountdownSeconds : mm.StartCountdownSeconds;
        }

        uint SecondsToTicks(float seconds)
        {
            return (uint)Mathf.Max(1, Mathf.RoundToInt(seconds / (float)TimeManager.TickDelta));
        }

        /// <summary>Host only. Starts the match immediately in local test mode.</summary>
        public void HostForceStartNow()
        {
            if (!IsServerStarted || _lobby == null || !_lobby.LocalMode || !IsPreMatchStaging)
                return;

            ServerLaunchMatch();
        }

        void ServerLaunchMatch()
        {
            if (!IsServerStarted || _slots.Count == 0 || MatchDirector.Instance == null)
                return;

            _firmMapBuffer.Clear();
            for (int i = 0; i < _slots.Count; i++)
                _firmMapBuffer[_slots[i].ClientId] = _slots[i].Firm;

            _lobby?.SetMatchLobbyState(LobbyMetadataKeys.MatchStateInMatch, false);

            MatchmakingSnapshot snap = _snapshot.Value;
            snap.Phase = MatchmakingPhase.InMatch;
            snap.CountdownEndTick = 0;
            _snapshot.Value = snap;

            MatchDirector.Instance.HostStartRun(_firmMapBuffer);
        }

        /// <summary>Host only. Transitions matchmaking to ReturningToParty and instructs clients to return to their party.</summary>
        public void ServerReturnPlayersToParty()
        {
            if (!IsServerStarted || !IsMatchmakingActive)
                return;

            MatchmakingSnapshot snap = _snapshot.Value;
            snap.Phase = MatchmakingPhase.ReturningToParty;
            snap.CountdownEndTick = 0;
            _snapshot.Value = snap;

            ObserversReturnToParty();
            _hostReturnAt = Time.unscaledTime + HostReturnDelaySeconds;
        }

        [ObserversRpc]
        void ObserversReturnToParty()
        {
            if (IsServerStarted)
                return;

            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();
            _lobby?.ReturnToParty();
            OnReturningToParty?.Invoke();
        }

        void FinishHostReturnToParty()
        {
            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();
            _lobby?.ReturnToParty();
            OnReturningToParty?.Invoke();
        }
    }
}
