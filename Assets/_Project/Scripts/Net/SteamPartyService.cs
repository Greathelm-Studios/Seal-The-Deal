using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Steamworks;
using UnityEngine;

namespace CloseTheDeal.Net
{
    /// <summary>Maintains a persistent friend party lobby across matchmaking and custom match runs.</summary>
    [DisallowMultipleComponent]
    public sealed class SteamPartyService : MonoBehaviour
    {
        public static SteamPartyService Instance { get; private set; }

        /// <summary>Snapshot of one member inside the active party.</summary>
        public readonly struct PartyMember
        {
            public readonly CSteamID SteamId;
            public readonly string Name;
            public readonly bool IsLeader;
            public readonly bool IsLocal;

            public PartyMember(CSteamID steamId, string name, bool isLeader, bool isLocal)
            {
                SteamId = steamId;
                Name = string.IsNullOrEmpty(name) ? "Player" : name;
                IsLeader = isLeader;
                IsLocal = isLocal;
            }
        }

        const int MaxPartySize = 8;
        const int PartyCodeLength = 6;
        const string CodeKey = "code";
        const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        const string LocalArg = "-local";

        public bool InParty => LocalMode ? _localPartyActive : PartyLobbyId.IsValid();
        public bool IsLeader => LocalMode ? _localPartyActive : (InParty && _leaderId == SteamService.LocalId);
        public bool IsCreating { get; private set; }
        public bool LocalMode { get; private set; }
        public CSteamID PartyLobbyId { get; private set; } = CSteamID.Nil;
        public ulong PartyHash => InParty && !LocalMode ? PartyLobbyId.m_SteamID : 0UL;
        public string PartyCode { get; private set; } = string.Empty;
        public string PartyState { get; private set; } = LobbyMetadataKeys.PartyStateIdle;
        public int MemberCount => _members.Count;
        public IReadOnlyList<PartyMember> Members => _members;
        public string StatusText { get; private set; } = string.Empty;

        /// <summary>Raised whenever party membership, leadership, or metadata changes.</summary>
        public event Action OnPartyChanged;

        /// <summary>Raised when the party status line changes.</summary>
        public event Action<string> OnPartyStatus;

        /// <summary>Raised on non-leader party members when the leader publishes a new target match lobby.</summary>
        public event Action<CSteamID, SessionMode> OnFollowTarget;

        readonly List<PartyMember> _members = new(MaxPartySize);
        SteamLobby _lobby;
        CSteamID _leaderId = CSteamID.Nil;
        ulong _lastSeenTargetNonce;
        bool _localPartyActive;
        bool _joiningParty;
        bool _initialized;

        CallResult<LobbyCreated_t> _createPartyResult;
        CallResult<LobbyEnter_t> _enterPartyResult;
        Callback<LobbyChatUpdate_t> _lobbyChatUpdate;
        Callback<LobbyDataUpdate_t> _lobbyDataUpdate;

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
            _lobby = FindAnyObjectByType<SteamLobby>();
            LocalMode = ResolveLocalMode();
            _initialized = true;

            if (!LocalMode && SteamService.IsReady)
            {
                EnsureCallbacks();
                EnsureCallResults();
            }

            EnterOrCreateParty();
        }

        void OnApplicationQuit()
        {
            LeaveSteamPartyLobby();
        }

        void OnDestroy()
        {
            LeaveSteamPartyLobby();

            _createPartyResult?.Dispose();
            _enterPartyResult?.Dispose();
            _lobbyChatUpdate?.Dispose();
            _lobbyDataUpdate?.Dispose();
            _createPartyResult = null;
            _enterPartyResult = null;
            _lobbyChatUpdate = null;
            _lobbyDataUpdate = null;

            _members.Clear();
            _localPartyActive = false;
            IsCreating = false;
            _joiningParty = false;

            if (Instance == this)
                Instance = null;
        }

        /// <summary>Ensures the local player is in a party, creating a new solo party if needed.</summary>
        public void EnterOrCreateParty()
        {
            if (_initialized)
                LocalMode = ResolveLocalMode();

            if (InParty || IsCreating || _joiningParty)
                return;

            if (LocalMode)
            {
                _localPartyActive = true;
                PartyLobbyId = CSteamID.Nil;
                PartyCode = string.Empty;
                PartyState = LobbyMetadataKeys.PartyStateIdle;
                _leaderId = CSteamID.Nil;
                RebuildMembers();
                SetStatus("Local party ready.");
                OnPartyChanged?.Invoke();
                return;
            }

            if (!SteamService.IsReady)
                return;

            EnsureCallbacks();
            EnsureCallResults();
            IsCreating = true;
            SetStatus("Opening party...");
            OnPartyChanged?.Invoke();
            _createPartyResult.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, MaxPartySize), OnPartyLobbyCreated);
        }

        /// <summary>Joins an existing Steam party lobby by ID.</summary>
        public void JoinPartyLobby(CSteamID lobbyId)
        {
            if (LocalMode || !SteamService.IsReady || !lobbyId.IsValid())
                return;

            if (PartyLobbyId == lobbyId && InParty)
                return;

            LeaveCurrentPartyWithoutRecreate();
            EnsureCallbacks();
            EnsureCallResults();
            _joiningParty = true;
            SetStatus("Joining party...");
            OnPartyChanged?.Invoke();
            _enterPartyResult.Set(SteamMatchmaking.JoinLobby(lobbyId), OnPartyLobbyEntered);
        }

        /// <summary>Adopts a Steam party lobby that was entered through SteamLobby (invite or room code).</summary>
        public void AdoptEnteredPartyLobby(CSteamID lobbyId)
        {
            if (LocalMode || !SteamService.IsReady || !lobbyId.IsValid())
                return;

            if (PartyLobbyId == lobbyId)
            {
                RefreshFromLobbyData();
                RebuildMembers();
                OnPartyChanged?.Invoke();
                return;
            }

            _createPartyResult?.Cancel();
            _enterPartyResult?.Cancel();
            IsCreating = false;
            _joiningParty = false;

            if (PartyLobbyId.IsValid())
                SteamMatchmaking.LeaveLobby(PartyLobbyId);

            EnsureCallbacks();
            PartyLobbyId = lobbyId;
            _lastSeenTargetNonce = ReadTargetNonce();
            RefreshFromLobbyData();
            RebuildMembers();
            SetStatus("Joined party.");
            OnPartyChanged?.Invoke();
        }

        /// <summary>Leaves the current party lobby and clears local party state.</summary>
        public void LeaveParty()
        {
            LeaveCurrentPartyWithoutRecreate();
            SetStatus("Left party.");
            OnPartyChanged?.Invoke();
        }

        /// <summary>Opens the Steam overlay invite dialog for the active party lobby.</summary>
        public void InviteFriends()
        {
            if (InParty && !LocalMode && SteamService.IsReady && SteamUtils.IsOverlayEnabled())
                SteamFriends.ActivateGameOverlayInviteDialog(PartyLobbyId);
        }

        /// <summary>Copies the 6-character party room code to the system clipboard.</summary>
        public bool CopyPartyCode()
        {
            if (string.IsNullOrEmpty(PartyCode))
                return false;

            GUIUtility.systemCopyBuffer = PartyCode;
            return true;
        }

        /// <summary>Updates the party's shared activity state (idle, searching, in_match, in_custom).</summary>
        public void SetPartyState(string state)
        {
            string normalized = string.IsNullOrEmpty(state) ? LobbyMetadataKeys.PartyStateIdle : state;
            PartyState = normalized;

            if (!InParty || LocalMode)
            {
                OnPartyChanged?.Invoke();
                return;
            }

            if (IsLeader)
                SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyStateKey, normalized);

            OnPartyChanged?.Invoke();
        }

        /// <summary>Publishes a target match lobby so non-leader party members follow into it.</summary>
        public void PublishTargetLobby(CSteamID targetLobby, SessionMode mode)
        {
            if (!InParty || !IsLeader)
                return;

            string nextState = mode == SessionMode.Matchmaking
                ? LobbyMetadataKeys.PartyStateInMatch
                : LobbyMetadataKeys.PartyStateInCustom;
            PartyState = nextState;

            if (LocalMode)
            {
                OnPartyChanged?.Invoke();
                return;
            }

            if (!targetLobby.IsValid())
                return;

            _lastSeenTargetNonce++;
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetLobbyKey, targetLobby.m_SteamID.ToString());
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetModeKey, ((byte)mode).ToString());
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetNonceKey, _lastSeenTargetNonce.ToString());
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyStateKey, nextState);
            OnPartyChanged?.Invoke();
        }

        void OnPartyLobbyCreated(LobbyCreated_t cb, bool ioFailure)
        {
            bool wanted = IsCreating;
            IsCreating = false;

            if (ioFailure || cb.m_eResult != EResult.k_EResultOK)
            {
                if (wanted)
                    SetStatus("Could not open party on Steam.");
                OnPartyChanged?.Invoke();
                return;
            }

            CSteamID createdId = new CSteamID(cb.m_ulSteamIDLobby);
            if (!wanted)
            {
                SteamMatchmaking.LeaveLobby(createdId);
                return;
            }

            PartyLobbyId = createdId;
            _leaderId = SteamService.LocalId;
            _lastSeenTargetNonce = 0;
            PartyCode = GeneratePartyCode();
            PartyState = LobbyMetadataKeys.PartyStateIdle;

            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.GameKey, LobbyMetadataKeys.GameValue);
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.KindKey, LobbyMetadataKeys.KindParty);
            SteamMatchmaking.SetLobbyData(PartyLobbyId, SteamLobby.VersionKey, SteamLobby.GameVersion);
            SteamMatchmaking.SetLobbyData(PartyLobbyId, CodeKey, PartyCode);
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyLeaderKey, _leaderId.m_SteamID.ToString());
            SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyStateKey, PartyState);

            RebuildMembers();
            SetStatus("Party ready.");
            OnPartyChanged?.Invoke();
        }

        void OnPartyLobbyEntered(LobbyEnter_t cb, bool ioFailure)
        {
            bool wanted = _joiningParty;
            _joiningParty = false;

            var response = (EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse;
            if (ioFailure || response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                if (wanted)
                    SetStatus("Could not join party.");
                OnPartyChanged?.Invoke();
                return;
            }

            CSteamID enteredId = new CSteamID(cb.m_ulSteamIDLobby);
            if (!wanted)
            {
                SteamMatchmaking.LeaveLobby(enteredId);
                return;
            }

            PartyLobbyId = enteredId;
            _lastSeenTargetNonce = ReadTargetNonce();
            RefreshFromLobbyData();
            RebuildMembers();
            SetStatus("Joined party.");
            OnPartyChanged?.Invoke();
        }

        void OnPartyChatUpdate(LobbyChatUpdate_t cb)
        {
            if (!InParty || LocalMode || cb.m_ulSteamIDLobby != PartyLobbyId.m_SteamID)
                return;

            RefreshLeaderFromSteam();
            RebuildMembers();
            OnPartyChanged?.Invoke();
        }

        void OnPartyDataUpdate(LobbyDataUpdate_t cb)
        {
            if (!InParty || LocalMode || cb.m_bSuccess == 0 || cb.m_ulSteamIDLobby != PartyLobbyId.m_SteamID)
                return;

            // Only lobby-wide metadata updates carry target_lobby / party_state.
            if (cb.m_ulSteamIDMember == PartyLobbyId.m_SteamID)
            {
                RefreshFromLobbyData();
                RebuildMembers();

                ulong nonce = ReadTargetNonce();
                if (!IsLeader && nonce > _lastSeenTargetNonce)
                {
                    _lastSeenTargetNonce = nonce;
                    if (TryReadTargetLobby(out CSteamID targetLobby, out SessionMode mode))
                        OnFollowTarget?.Invoke(targetLobby, mode);
                }

                OnPartyChanged?.Invoke();
                return;
            }

            RebuildMembers();
            OnPartyChanged?.Invoke();
        }

        void LeaveCurrentPartyWithoutRecreate()
        {
            _createPartyResult?.Cancel();
            _enterPartyResult?.Cancel();
            IsCreating = false;
            _joiningParty = false;
            _localPartyActive = false;
            LeaveSteamPartyLobby();
            PartyCode = string.Empty;
            PartyState = LobbyMetadataKeys.PartyStateIdle;
            _leaderId = CSteamID.Nil;
            _lastSeenTargetNonce = 0;
            _members.Clear();
        }

        void LeaveSteamPartyLobby()
        {
            if (SteamService.IsReady && PartyLobbyId.IsValid())
                SteamMatchmaking.LeaveLobby(PartyLobbyId);
            PartyLobbyId = CSteamID.Nil;
        }

        void RefreshFromLobbyData()
        {
            if (!PartyLobbyId.IsValid())
                return;

            RefreshLeaderFromSteam();

            string code = SteamMatchmaking.GetLobbyData(PartyLobbyId, CodeKey);
            if (!string.IsNullOrEmpty(code))
                PartyCode = code;

            string state = SteamMatchmaking.GetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyStateKey);
            PartyState = string.IsNullOrEmpty(state) ? LobbyMetadataKeys.PartyStateIdle : state;
        }

        void RefreshLeaderFromSteam()
        {
            if (!PartyLobbyId.IsValid())
                return;

            CSteamID owner = SteamMatchmaking.GetLobbyOwner(PartyLobbyId);
            if (owner.IsValid())
                _leaderId = owner;

            if (_leaderId == SteamService.LocalId)
                SteamMatchmaking.SetLobbyData(PartyLobbyId, LobbyMetadataKeys.PartyLeaderKey, _leaderId.m_SteamID.ToString());
        }

        void RebuildMembers()
        {
            _members.Clear();

            if (LocalMode)
            {
                if (_localPartyActive)
                    _members.Add(new PartyMember(CSteamID.Nil, SteamService.LocalName, isLeader: true, isLocal: true));
                return;
            }

            if (!PartyLobbyId.IsValid() || !SteamService.IsReady)
                return;

            CSteamID localId = SteamService.LocalId;
            int count = SteamMatchmaking.GetNumLobbyMembers(PartyLobbyId);
            for (int i = 0; i < count; i++)
            {
                CSteamID memberId = SteamMatchmaking.GetLobbyMemberByIndex(PartyLobbyId, i);
                if (!memberId.IsValid())
                    continue;

                bool isLocal = memberId == localId;
                string name = isLocal ? SteamService.LocalName : SteamFriends.GetFriendPersonaName(memberId);
                _members.Add(new PartyMember(memberId, name, memberId == _leaderId, isLocal));
            }
        }

        ulong ReadTargetNonce()
        {
            if (!PartyLobbyId.IsValid())
                return 0UL;

            string raw = SteamMatchmaking.GetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetNonceKey);
            return ulong.TryParse(raw, out ulong nonce) ? nonce : 0UL;
        }

        bool TryReadTargetLobby(out CSteamID targetLobby, out SessionMode mode)
        {
            targetLobby = CSteamID.Nil;
            mode = SessionMode.CustomMatch;

            if (!PartyLobbyId.IsValid())
                return false;

            string rawLobby = SteamMatchmaking.GetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetLobbyKey);
            if (!ulong.TryParse(rawLobby, out ulong id))
                return false;

            targetLobby = new CSteamID(id);
            if (!targetLobby.IsValid())
                return false;

            string rawMode = SteamMatchmaking.GetLobbyData(PartyLobbyId, LobbyMetadataKeys.TargetModeKey);
            if (rawMode == LobbyMetadataKeys.KindMatchmaking || (byte.TryParse(rawMode, out byte modeByte) && modeByte == (byte)SessionMode.Matchmaking))
                mode = SessionMode.Matchmaking;
            else
                mode = SessionMode.CustomMatch;

            return true;
        }

        void EnsureCallbacks()
        {
            if (_lobbyChatUpdate == null)
                _lobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnPartyChatUpdate);
            if (_lobbyDataUpdate == null)
                _lobbyDataUpdate = Callback<LobbyDataUpdate_t>.Create(OnPartyDataUpdate);
        }

        void EnsureCallResults()
        {
            if (_createPartyResult == null)
                _createPartyResult = CallResult<LobbyCreated_t>.Create();
            if (_enterPartyResult == null)
                _enterPartyResult = CallResult<LobbyEnter_t>.Create();
        }

        bool ResolveLocalMode()
        {
            return HasArg(LocalArg) || !SteamService.IsReady || (_lobby != null && _lobby.LocalMode);
        }

        void SetStatus(string text)
        {
            StatusText = text ?? string.Empty;
            OnPartyStatus?.Invoke(StatusText);
        }

        static string GeneratePartyCode()
        {
            byte[] bytes = new byte[PartyCodeLength];
            RandomNumberGenerator.Fill(bytes);
            var chars = new char[PartyCodeLength];
            for (int i = 0; i < PartyCodeLength; i++)
                chars[i] = CodeAlphabet[bytes[i] % CodeAlphabet.Length];
            return new string(chars);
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
    }
}
