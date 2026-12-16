using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using FishNet.Authenticating;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using Steamworks;
using UnityEngine;

namespace CloseTheDeal.Net
{
    /// <summary>Why the host refused an incoming connection during authentication.</summary>
    public enum AuthRejectReason : byte
    {
        None = 0,
        VersionMismatch = 1,
        NotInLobby = 2,
        TimedOut = 3
    }

    /// <summary>Sent once by a connecting client after transport connect so the host can verify version and host identity.</summary>
    public struct AuthRequestBroadcast : IBroadcast
    {
        public string Version;
        public string HostToken;
        public ulong PartyHash;
    }

    /// <summary>Sent by the host back to a connecting client with the authentication outcome and host version on mismatch.</summary>
    public struct AuthResultBroadcast : IBroadcast
    {
        public bool Accepted;
        public AuthRejectReason Reason;
        public string HostVersion;
    }

    /// <summary>Host-authoritative FishNet authenticator enforcing game version and Steam lobby membership.</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyAuthenticator : Authenticator
    {
        [Header("Authentication")]
        [Tooltip("How many seconds a connecting player has to prove their game version before the host drops them. Higher values tolerate slower connections; lower values clear stalled handshakes sooner. Clamped to at least 1 second.")]
        [SerializeField] float _authTimeoutSeconds = 5f;

        /// <summary>Raised by the host once a connection is accepted or rejected.</summary>
        public override event Action<NetworkConnection, bool> OnAuthenticationResult;

        /// <summary>Raised on a connecting client when the host rejects authentication, carrying the reason and host version.</summary>
        public event Action<AuthRejectReason, string> OnRejected;

        readonly struct PendingAuth
        {
            public readonly NetworkConnection Connection;
            public readonly float Deadline;

            public PendingAuth(NetworkConnection connection, float deadline)
            {
                Connection = connection;
                Deadline = deadline;
            }
        }

        readonly List<PendingAuth> _pendingAuth = new();
        readonly Dictionary<int, ulong> _clientPartyHashes = new();
        SteamLobby _lobby;
        string _hostToken = string.Empty;

        /// <summary>Binds the active SteamLobby so the host can check local test mode and Steam lobby membership.</summary>
        public void Bind(SteamLobby lobby) => _lobby = lobby;

        /// <summary>Reads the authenticated party hash for a connected client (0 when solo or local).</summary>
        public bool TryGetPartyHash(int clientId, out ulong partyHash) =>
            _clientPartyHashes.TryGetValue(clientId, out partyHash);

        public override void InitializeOnce(NetworkManager networkManager)
        {
            base.InitializeOnce(networkManager);

            if (_lobby == null)
                _lobby = FindAnyObjectByType<SteamLobby>();

            NetworkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            NetworkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            NetworkManager.ServerManager.RegisterBroadcast<AuthRequestBroadcast>(OnAuthRequestBroadcast, requireAuthentication: false);
            NetworkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
            NetworkManager.ClientManager.RegisterBroadcast<AuthResultBroadcast>(OnAuthResultBroadcast);
        }

        void OnDestroy()
        {
            if (Initialized && NetworkManager != null)
            {
                if (NetworkManager.ServerManager != null)
                {
                    NetworkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
                    NetworkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
                    NetworkManager.ServerManager.UnregisterBroadcast<AuthRequestBroadcast>(OnAuthRequestBroadcast);
                }

                if (NetworkManager.ClientManager != null)
                {
                    NetworkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
                    NetworkManager.ClientManager.UnregisterBroadcast<AuthResultBroadcast>(OnAuthResultBroadcast);
                }
            }

            _pendingAuth.Clear();
            _clientPartyHashes.Clear();
            _hostToken = string.Empty;
        }

        void Update()
        {
            if (!Initialized || NetworkManager == null || !NetworkManager.IsServerStarted || _pendingAuth.Count == 0)
                return;

            float now = Time.unscaledTime;
            for (int i = _pendingAuth.Count - 1; i >= 0; i--)
            {
                if (now < _pendingAuth[i].Deadline)
                    continue;

                NetworkConnection conn = _pendingAuth[i].Connection;
                _pendingAuth.RemoveAt(i);
                if (conn != null && conn.IsValid && !conn.IsAuthenticated && !conn.Disconnecting)
                    Reject(conn, AuthRejectReason.TimedOut);
            }
        }

        public override void OnRemoteConnection(NetworkConnection connection)
        {
            if (connection == null || !connection.IsValid || connection.IsAuthenticated || connection.Disconnecting)
                return;

            if (connection.IsLocalClient)
            {
                _clientPartyHashes[connection.ClientId] = SteamPartyService.Instance != null ? SteamPartyService.Instance.PartyHash : 0UL;
                Accept(connection);
                return;
            }

            // Reject non-lobby Steam peers immediately instead of waiting for their auth broadcast.
            if (RequiresSteamLobbyCheck()
                && TryGetRemoteSteamId(connection, out CSteamID steamId)
                && steamId != SteamService.LocalId
                && !IsLobbyMember(steamId))
            {
                Reject(connection, AuthRejectReason.NotInLobby);
                return;
            }

            TrackPending(connection, Time.unscaledTime + Mathf.Max(1f, _authTimeoutSeconds));
        }

        void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                _hostToken = GenerateHostToken();
                _pendingAuth.Clear();
                _clientPartyHashes.Clear();
            }
            else if (args.ConnectionState == LocalConnectionState.Stopped && !NetworkManager.IsServerStarted)
            {
                _hostToken = string.Empty;
                _pendingAuth.Clear();
                _clientPartyHashes.Clear();
            }
        }

        void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped)
            {
                RemovePending(conn);
                if (conn != null)
                    _clientPartyHashes.Remove(conn.ClientId);
            }
        }

        void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Started)
                return;

            // ClientManager.Connection is still EmptyConnection before auth, so ClientHost proves locality with _hostToken.
            var request = new AuthRequestBroadcast
            {
                Version = SteamLobby.GameVersion,
                HostToken = NetworkManager.IsServerStarted ? _hostToken : string.Empty,
                PartyHash = SteamPartyService.Instance != null ? SteamPartyService.Instance.PartyHash : 0UL
            };
            NetworkManager.ClientManager.Broadcast(request);
        }

        void OnAuthRequestBroadcast(NetworkConnection conn, AuthRequestBroadcast msg, Channel channel)
        {
            if (conn == null || !conn.IsValid || conn.Disconnecting)
                return;

            if (conn.IsAuthenticated)
            {
                conn.Disconnect(true);
                return;
            }

            RemovePending(conn);

            if (conn.IsLocalClient || (!string.IsNullOrEmpty(_hostToken) && string.Equals(msg.HostToken, _hostToken, StringComparison.Ordinal)))
            {
                _clientPartyHashes[conn.ClientId] = msg.PartyHash;
                Accept(conn);
                return;
            }

            string expectedVersion = SteamLobby.GameVersion;
            if (string.IsNullOrEmpty(msg.Version) || !string.Equals(msg.Version, expectedVersion, StringComparison.Ordinal))
            {
                Reject(conn, AuthRejectReason.VersionMismatch, expectedVersion);
                return;
            }

            if (RequiresSteamLobbyCheck())
            {
                if (!TryGetRemoteSteamId(conn, out CSteamID remoteId) || !IsLobbyMember(remoteId))
                {
                    Reject(conn, AuthRejectReason.NotInLobby);
                    return;
                }
            }

            _clientPartyHashes[conn.ClientId] = msg.PartyHash;
            Accept(conn);
        }

        void OnAuthResultBroadcast(AuthResultBroadcast msg, Channel channel)
        {
            if (msg.Accepted)
                return;

            OnRejected?.Invoke(msg.Reason, msg.HostVersion ?? string.Empty);
        }

        void Accept(NetworkConnection conn)
        {
            var result = new AuthResultBroadcast
            {
                Accepted = true,
                Reason = AuthRejectReason.None,
                HostVersion = string.Empty
            };
            NetworkManager.ServerManager.Broadcast(conn, result, requireAuthenticated: false);
            OnAuthenticationResult?.Invoke(conn, true);
        }

        void Reject(NetworkConnection conn, AuthRejectReason reason, string hostVersion = "")
        {
            Debug.LogWarning($"[Auth] Rejected connection {conn.ClientId} ({conn.GetAddress()}): {reason}.");
            var result = new AuthResultBroadcast
            {
                Accepted = false,
                Reason = reason,
                HostVersion = hostVersion ?? string.Empty
            };
            NetworkManager.ServerManager.Broadcast(conn, result, requireAuthenticated: false);
            OnAuthenticationResult?.Invoke(conn, false);
        }

        bool RequiresSteamLobbyCheck()
        {
            return _lobby != null && !_lobby.LocalMode && SteamService.IsReady;
        }

        bool IsLobbyMember(CSteamID remoteId)
        {
            if (_lobby == null || !_lobby.InLobby || !remoteId.IsValid())
                return false;

            CSteamID lobbyId = _lobby.LobbyId;
            int count = SteamMatchmaking.GetNumLobbyMembers(lobbyId);
            for (int i = 0; i < count; i++)
            {
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobbyId, i) == remoteId)
                    return true;
            }

            return false;
        }

        static bool TryGetRemoteSteamId(NetworkConnection conn, out CSteamID steamId)
        {
            string address = conn.GetAddress();
            if (ulong.TryParse(address, out ulong rawId))
            {
                steamId = new CSteamID(rawId);
                return steamId.IsValid();
            }

            steamId = CSteamID.Nil;
            return false;
        }

        void TrackPending(NetworkConnection conn, float deadline)
        {
            for (int i = 0; i < _pendingAuth.Count; i++)
            {
                if (_pendingAuth[i].Connection == conn)
                    return;
            }

            _pendingAuth.Add(new PendingAuth(conn, deadline));
        }

        void RemovePending(NetworkConnection conn)
        {
            for (int i = _pendingAuth.Count - 1; i >= 0; i--)
            {
                if (_pendingAuth[i].Connection == conn)
                    _pendingAuth.RemoveAt(i);
            }
        }

        static string GenerateHostToken()
        {
            byte[] bytes = new byte[16];
            RandomNumberGenerator.Fill(bytes);
            return Convert.ToBase64String(bytes);
        }
    }
}
